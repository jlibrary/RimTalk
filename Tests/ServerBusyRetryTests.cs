using RimTalk.Client;
using RimTalk.Error;
using Xunit;

namespace RimTalk.Tests;

public class ServerBusyRetryTests
{
    private static AIRequestException Error(int status) =>
        new("error", new Payload("url", "model", "", null, 0) { StatusCode = status });

    [Fact]
    public async Task RetriesBusyServerUntilSuccess()
    {
        int calls = 0;
        var result = await ServerBusyRetry.RunAsync(
            () => ++calls < 4 ? throw Error(503) : Task.FromResult("ok"), default);

        Assert.Equal("ok", result);
        Assert.Equal(4, calls);
    }

    [Theory]
    [InlineData(503, ServerBusyRetry.MaxAttempts)]
    [InlineData(400, 1)]
    [InlineData(429, 1)]
    [InlineData(500, 1)]
    public async Task OnlyBusyErrorsAreRetriedAndBounded(int status, int expectedCalls)
    {
        int calls = 0;
        await Assert.ThrowsAsync<AIRequestException>(() => ServerBusyRetry.RunAsync<string>(
            () => { calls++; throw Error(status); }, default));
        Assert.Equal(expectedCalls, calls);
    }

    [Fact]
    public async Task CancellationStopsRetrying()
    {
        using var cts = new CancellationTokenSource();
        int calls = 0;
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => ServerBusyRetry.RunAsync<string>(
            () => { calls++; cts.Cancel(); throw Error(503); }, cts.Token));
        Assert.Equal(1, calls);
    }
}
