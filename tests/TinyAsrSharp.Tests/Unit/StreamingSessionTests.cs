namespace TinyAsrSharp.Tests.Unit;

public class StreamingSessionTests
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Calls_never_overlap()
    {
        var backend = new FakeBackend { OnPush = static () => Thread.Sleep(2) };
        using var engine = new TinyAsrEngine(backend, "es");
        await using var session = engine.CreateStreamingSession();

        await Task.WhenAll(Enumerable.Range(0, 20).Select(_ => session.PushAsync(new float[160], Token)));

        Assert.Equal(20, backend.Last!.Pushes.Count);
        Assert.False(backend.Last.Overlapped);
    }

    [Fact]
    public async Task After_finish_it_takes_no_more_audio()
    {
        using var engine = new TinyAsrEngine(new FakeBackend(), "es");
        await using var session = engine.CreateStreamingSession();
        await session.FinishAsync(Token);
        await Assert.ThrowsAsync<InvalidOperationException>(() => session.PushAsync(new float[160], Token));
        await Assert.ThrowsAsync<InvalidOperationException>(() => session.FinishAsync(Token));
    }

    [Fact]
    public async Task Dispose_waits_for_the_running_call()
    {
        using var started = new ManualResetEventSlim();
        using var release = new ManualResetEventSlim();
        var backend = new FakeBackend
        {
            OnPush = () =>
            {
                started.Set();
                release.Wait(TimeSpan.FromSeconds(10));
            },
        };
        using var engine = new TinyAsrEngine(backend, "es");
        var session = engine.CreateStreamingSession();
        var push = session.PushAsync(new float[160], Token);
        started.Wait(Token);

        var dispose = session.DisposeAsync().AsTask();
        Assert.False(backend.Last!.Disposed);
        release.Set();
        await push;
        await dispose;

        Assert.True(backend.Last.Disposed);
        await Assert.ThrowsAsync<ObjectDisposedException>(() => session.PushAsync(new float[160], Token));
    }

    [Fact]
    public async Task Cancelled_call_does_not_consume_the_audio()
    {
        var backend = new FakeBackend();
        using var engine = new TinyAsrEngine(backend, "es");
        await using var session = engine.CreateStreamingSession();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => session.PushAsync(new float[160], new CancellationToken(true)));
        await session.PushAsync(new float[80], Token);
        Assert.Equal([80], backend.Last!.Pushes);
    }
}
