using System;
using System.Threading;
using System.Threading.Tasks;

namespace RimTalk.Error;

// Free models often answer HTTP 503 (overloaded) and succeed on a resend, so retry immediately
// before giving up. Bounded because the AI slot is held and nobody else can speak meanwhile.
public static class ServerBusyRetry
{
    public const int MaxAttempts = 20;

    public static bool IsServerBusy(Exception ex) =>
        (ex as AIRequestException)?.Payload?.StatusCode == 503;

    /// <summary>
    /// Runs the operation, repeating it while the server reports it is overloaded.
    /// </summary>
    public static async Task<T> RunAsync<T>(Func<Task<T>> operation, CancellationToken token)
    {
        for (int attempt = 1; ; attempt++)
        {
            token.ThrowIfCancellationRequested();
            try
            {
                return await operation();
            }
            catch (AIRequestException ex) when (IsServerBusy(ex) && attempt < MaxAttempts)
            {
            }
        }
    }
}
