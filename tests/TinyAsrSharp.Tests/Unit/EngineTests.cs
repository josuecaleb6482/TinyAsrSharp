namespace TinyAsrSharp.Tests.Unit;

public class EngineTests
{
    private static readonly TranscriptionOptions Spanish = new() { Language = "es" };

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Transcribe_long_audio_is_pushed_in_blocks_and_joined()
    {
        var backend = new FakeBackend();
        using var engine = new TinyAsrEngine(backend, null);

        var result = await engine.TranscribeAsync(new float[65 * 16_000], Spanish, Token);

        Assert.Equal([480_000, 480_000, 80_000], backend.Last!.Pushes);
        Assert.Equal(65, result.Segments.Count);
        Assert.StartsWith("w0 w1 w2", result.Text, StringComparison.Ordinal);
        Assert.Equal(TimeSpan.FromSeconds(65), result.Duration);
        Assert.Equal("es", result.Language);
        Assert.True(backend.Last.Finished);
        Assert.True(backend.Last.Disposed);
    }

    [Fact]
    public async Task Transcribe_empty_audio_gives_empty_text()
    {
        using var engine = new TinyAsrEngine(new FakeBackend(), "es");
        var result = await engine.TranscribeAsync(ReadOnlyMemory<float>.Empty, cancellationToken: Token);
        Assert.Equal(string.Empty, result.Text);
        Assert.Empty(result.Segments);
    }

    [Fact]
    public async Task Language_of_the_call_wins_over_the_default()
    {
        using var engine = new TinyAsrEngine(new FakeBackend(), "en");
        Assert.Equal("en", (await engine.TranscribeAsync(new float[10], cancellationToken: Token)).Language);
        Assert.Equal("es", (await engine.TranscribeAsync(new float[10], Spanish, Token)).Language);
    }

    [Fact]
    public async Task Without_language_it_fails()
    {
        using var engine = new TinyAsrEngine(new FakeBackend(), null);
        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => engine.TranscribeAsync(new float[10], cancellationToken: Token));
        Assert.Contains("en, es", error.Message, StringComparison.Ordinal);
        Assert.Throws<InvalidOperationException>(() => engine.CreateStreamingSession());
    }

    [Fact]
    public async Task Unknown_language_says_which_ones_there_are()
    {
        using var engine = new TinyAsrEngine(new FakeBackend(), null);
        var error = await Assert.ThrowsAsync<TinyAsrLanguageNotSupportedException>(
            () => engine.TranscribeAsync(new float[10], new TranscriptionOptions { Language = "xx" }, Token));
        Assert.Equal("xx", error.Language);
        Assert.Equal(["en", "es"], error.SupportedLanguages);
    }

    [Fact]
    public async Task Cancellation_stops_between_blocks_and_releases_the_recognizer()
    {
        using var source = new CancellationTokenSource();
        var backend = new FakeBackend { OnPush = source.Cancel };
        using var engine = new TinyAsrEngine(backend, "es");

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => engine.TranscribeAsync(new float[90 * 16_000], cancellationToken: source.Token));

        Assert.Single(backend.Last!.Pushes);
        Assert.True(backend.Last.Disposed);
    }

    [Fact]
    public async Task Segments_arrive_while_the_audio_is_read()
    {
        var backend = new FakeBackend();
        using var engine = new TinyAsrEngine(backend, "es");
        var texts = new List<string>();
        var finishedAtFirst = true;

        await foreach (var segment in engine.TranscribeSegmentsAsync(Blocks(), cancellationToken: Token))
        {
            if (texts.Count == 0)
            {
                finishedAtFirst = backend.Last!.Finished;
            }

            texts.Add(segment.Text);
        }

        Assert.Equal(["w0", "w1", "w2"], texts);
        Assert.False(finishedAtFirst);
        Assert.True(backend.Last!.Disposed);

        static async IAsyncEnumerable<ReadOnlyMemory<float>> Blocks()
        {
            for (var i = 0; i < 6; i++)
            {
                await Task.Yield();
                yield return new float[8_000];
            }
        }
    }

    [Fact]
    public async Task Detection_uses_the_languages_of_the_model_unless_told()
    {
        var backend = new FakeBackend();
        using var engine = new TinyAsrEngine(backend, null);
        await engine.DetectLanguageAsync(new float[10], cancellationToken: Token);
        Assert.Equal("en,es", backend.Candidates);
        await engine.DetectLanguageAsync(new float[10], ["es", "fr"], Token);
        Assert.Equal("es,fr", backend.Candidates);
        await Assert.ThrowsAsync<ArgumentException>(() => engine.DetectLanguageAsync(new float[10], [], Token));
    }

    [Fact]
    public async Task Detection_without_its_model_fails()
    {
        using var engine = new TinyAsrEngine(new FakeBackend { CanDetectLanguage = false }, null);
        await Assert.ThrowsAsync<InvalidOperationException>(() => engine.DetectLanguageAsync(new float[10], cancellationToken: Token));
    }

    [Fact]
    public async Task After_dispose_it_fails()
    {
        var backend = new FakeBackend();
        var engine = new TinyAsrEngine(backend, "es");
        engine.Dispose();
        engine.Dispose();
        await engine.DisposeAsync();

        Assert.True(backend.Disposed);
        await Assert.ThrowsAsync<ObjectDisposedException>(() => engine.TranscribeAsync(new float[10], cancellationToken: Token));
        await Assert.ThrowsAsync<ObjectDisposedException>(() => engine.DetectLanguageAsync(new float[10], cancellationToken: Token));
        Assert.Throws<ObjectDisposedException>(() => engine.CreateStreamingSession());
    }

    [Theory]
    [InlineData("", "vad", 1)]
    [InlineData("model", " ", 1)]
    [InlineData("model", "vad", 0)]
    public void Load_rejects_incomplete_options(string model, string vad, int threads) =>
        Assert.Throws<ArgumentException>(() => TinyAsrEngine.Load(
            new TinyAsrOptions { ModelPath = model, VadModelPath = vad, ThreadCount = threads }));

    [Fact]
    public void Options_reject_wrong_values()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new TranscriptionOptions { BeamWidth = 0 });
        Assert.Throws<ArgumentOutOfRangeException>(() => new ContextHints { Score = float.NaN });
        Assert.Throws<ArgumentOutOfRangeException>(() => new ContextHints { Score = 0 });
    }
}
