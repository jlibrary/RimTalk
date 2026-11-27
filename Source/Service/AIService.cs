using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using RimTalk.Client;
using RimTalk.Data;
using RimTalk.Error;
using RimTalk.Source.Data;
using RimTalk.Util;
using Verse;

namespace RimTalk.Service;

// WARNING:
// This class defines core logic and has a significant impact on system behavior.
// In most cases, you should NOT modify this file.
public static class AIService
{
    // volatile: written in an async finally on a threadpool thread, read on the main thread every
    // tick. Without it the main thread can cache a stale `true` and dialogue stops silently for good.
    private static volatile bool _busy;
    private static DateTime? _busySince;
    private static bool _firstInstruction = true;
    private static System.Threading.CancellationTokenSource _currentCts;
    private static TalkRequest _currentRequest;
    private static long _executionCounter;
    private static long _activeExecutionId;
    public static TalkRequest CurrentRequest => _currentRequest;

    /// <summary>
    /// Streaming chat that invokes callback as each player's dialogue is parsed
    /// </summary>
    public static async Task ChatStreaming(TalkRequest request, Action<TalkResponse> onPlayerResponseReceived)
    {
        _currentRequest = request;
        var prefixMessages = request.PromptMessages ?? [];
        var apiLog = ApiHistory.AddRequest(request, Channel.Stream);
        var lastApiLog = apiLog;
        bool delivered = false;
        string unmatchedName = null;

        Action<TalkResponse> onResponse = response =>
        {
            if (IsCancellationRequested()) return;
            var pawnState = request.ResolvePawnState(response.Name);
            if (pawnState == null)
            {
                unmatchedName ??= response.Name ?? "";
                return;
            }

            response.TalkType = request.TalkType;

            // Calculate timing relative to the correct previous log
            int elapsedMs = (int)(DateTime.Now - lastApiLog.Timestamp).TotalMilliseconds;
            if (lastApiLog == apiLog) elapsedMs -= lastApiLog.ElapsedMs;

            var newLog = ApiHistory.AddResponse(apiLog.Id, response.Text, response.Name,
                response.InteractionRaw, payload: null, elapsedMs: elapsedMs,
                targetName: response.TargetName);

            response.Id = newLog.Id;
            lastApiLog = newLog;

            delivered = true;
            onPlayerResponseReceived?.Invoke(response);
        };

        var payload = await ExecuteWithRetry(apiLog, async client =>
        {
            unmatchedName = null;
            // All prompt messages are already in prefixMessages, pass empty list for messages
            Payload result;
            try
            {
                result = await client.GetStreamingChatCompletionAsync<TalkResponse>(prefixMessages, [],
                    request.ImageBase64, onResponse,
                    prep => ApiHistory.UpdatePayload(apiLog.Id, prep));
            }
            catch (Exception ex) when (delivered && ex is not OperationCanceledException)
            {
                // Lines are already queued for display; a retry would start a different conversation on top of them
                Logger.Warning($"Stream failed after partial response, not retrying: {ex.Message}");
                if (ex is AIRequestException { Payload: not null } rex) return rex.Payload;
                var partial = apiLog.Payload ?? new Payload("Unknown", "Unknown", "", null, 0);
                partial.ErrorMessage = ex.Message;
                return partial;
            }

            // Only adjust graph points when API returns real token counts (e.g. OpenAI)
            if (result?.TokenCount > 0)
            {
                Stats.IncrementTokens(result.TokenCount);
                Stats.AdjustActiveRequestPoints(result.TokenCount);
            }

            return result;
        }, skipTokenIncrement: true);

        if (!delivered && unmatchedName != null && string.IsNullOrEmpty(apiLog.Response) && !apiLog.IsError && string.IsNullOrEmpty(payload?.ErrorMessage))
            ReportError(apiLog, payload, $"Unknown Speaker '{unmatchedName}' (JSON parsed, but no matching pawn found)");

        HandleFinalStatus(apiLog, payload);
        _firstInstruction = false;
    }

    // One time query - used for generating persona, etc
    public static async Task<T> Query<T>(TalkRequest request) where T : class, IJsonData
    {
        _currentRequest = request;
        var messages = new List<(Role role, string message)> { (Role.User, request.Prompt) };
        var prefixMessages = new List<(Role role, string message)> { (Role.System, request.Context) };
        var apiLog = ApiHistory.AddRequest(request, Channel.Query);

        var payload = await ExecuteWithRetry(apiLog, async client =>
            await client.GetChatCompletionAsync(prefixMessages, messages, prep => ApiHistory.UpdatePayload(apiLog.Id, prep)));

        if (string.IsNullOrEmpty(payload.Response) || !string.IsNullOrEmpty(payload.ErrorMessage))
        {
            ApiHistory.UpdatePayload(apiLog.Id, payload);
            return null;
        }

        try
        {
            var data = JsonUtil.DeserializeFromJson<T>(payload.Response);
            ApiHistory.AddResponse(apiLog.Id, data.GetText(), null, null, payload: payload);
            return data;
        }
        catch (Exception)
        {
            ReportDeserializationError(apiLog, payload);
            return null;
        }
    }

    private static async Task<Payload> ExecuteWithRetry(ApiLog apiLog, Func<IAIClient, Task<Payload>> action, bool skipTokenIncrement = false)
    {
        long myId = System.Threading.Interlocked.Increment(ref _executionCounter);
        _activeExecutionId = myId;
        _busy = true;
        _busySince = DateTime.Now;
        _currentCts = new System.Threading.CancellationTokenSource();
        try
        {
            Exception capturedEx = null;
            
            var payload = await AIErrorHandler.HandleWithRetry(async () =>
            {
                var client = await AIClientFactory.GetAIClientAsync();
                return await action(client);
            }, ex =>
            {
                capturedEx = ex;
                apiLog.Response = ex.Message;
                apiLog.IsError = true;
            });

            // Handle failure case where we need to reconstruct a payload from the exception
            if (payload == null)
            {
                payload = capturedEx is AIRequestException { Payload: not null } rex 
                    ? rex.Payload 
                    : new Payload("Unknown", "Unknown", "", null, 0, capturedEx?.Message ?? "Unknown Error");
            }
            else
            {
                Stats.IncrementCalls();
                if (!skipTokenIncrement && payload.TokenCount > 0)
                    Stats.IncrementTokens(payload.TokenCount);
            }

            return payload;
        }
        catch (OperationCanceledException)
        {
            if (apiLog.SpokenTick == 0 && string.IsNullOrEmpty(apiLog.Response))
            {
                apiLog.Response = "RimTalk.DebugWindow.Canceled".Translate();
                apiLog.SpokenTick = -1;
            }
            return new Payload("Canceled", null, "", null, 0, null);
        }
        finally
        {
            if (_activeExecutionId == myId)
            {
                _busy = false;
                _busySince = null;
                _currentRequest = null;
                _currentCts?.Dispose();
                _currentCts = null;
            }
        }
    }

    private static void HandleFinalStatus(ApiLog apiLog, Payload payload)
    {
        // If response is empty but no explicit error yet, mark as empty response or deserialization failure
        if (string.IsNullOrEmpty(apiLog.Response) && !apiLog.IsError && string.IsNullOrEmpty(payload.ErrorMessage))
        {
            if (string.IsNullOrWhiteSpace(payload?.Response))
                ReportError(apiLog, payload, "Empty Response (AI returned no content)");
            else
                ReportDeserializationError(apiLog, payload);
            return;
        }
        
        ApiHistory.UpdatePayload(apiLog.Id, payload);
    }

    private static void ReportDeserializationError(ApiLog apiLog, Payload payload)
    {
        var tip = "RimTalk.DebugWindow.JsonDeserializationFailedTip".Translate();
        ReportError(apiLog, payload, $"Json Deserialization Failed {tip}");
    }

    private static void ReportError(ApiLog apiLog, Payload payload, string errorMsg)
    {
        apiLog.Response = $"{errorMsg}\n\nRaw Response:\n{payload.Response}";
        apiLog.IsError = true;
        payload.ErrorMessage = errorMsg;
        ApiHistory.UpdatePayload(apiLog.Id, payload);
    }

    public static bool IsCancellationRequested() => _currentCts != null && _currentCts.IsCancellationRequested;

    // _currentCts is disposed on the request thread, so reading its token can race.
    public static System.Threading.CancellationToken CurrentCancellationToken
    {
        get
        {
            try
            {
                return _currentCts?.Token ?? System.Threading.CancellationToken.None;
            }
            catch (ObjectDisposedException)
            {
                return System.Threading.CancellationToken.None;
            }
        }
    }

    public static bool CanCancelCurrent() => _busy && _currentRequest != null && !_currentRequest.TalkType.IsFromUser();

    public static bool CanCancelFor(TalkRequest incomingRequest)
    {
        if (!_busy || _currentRequest == null || incomingRequest == null) return false;
        return incomingRequest.TalkType.CanPreempt(_currentRequest.TalkType);
    }

    public static void CancelCurrent()
    {
        if (_currentCts != null && !_currentCts.IsCancellationRequested)
        {
            _currentCts.Cancel();
        }
    }

    public static bool IsFirstInstruction() => _firstInstruction;
    public static bool IsBusy()
    {
        // Called every frame. StuckAfter never drops below the 300s floor, so skip the
        // config lookup (which allocates in simple mode) until that floor has passed.
        if (!BusyGate.IsStuck(_busy, _busySince, DateTime.Now)) return _busy;
        int timeout = Settings.Get()?.GetActiveConfig()?.EffectiveRequestTimeout ?? ApiConfig.DefaultRequestTimeout;
        int stuckAfter = BusyGate.StuckAfter(timeout);
        if (!BusyGate.IsStuck(_busy, _busySince, DateTime.Now, stuckAfter)) return _busy;

        Logger.Warning($"The AI slot has been held for over {stuckAfter}s. " +
                       "Releasing it - no request can legitimately take that long, and while it " +
                       "is held nobody in the colony can speak.");
        CancelCurrent();
        _busy = false;
        _busySince = null;
        _currentRequest = null;
        return false;
    }
    public static void Clear()
    {
        CancelCurrent();
        _firstInstruction = true;
    }
}
