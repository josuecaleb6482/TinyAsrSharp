using System.IO.Compression;

namespace TinyAsrSharp.Tests.Integration;

public class RecognitionTests(ModelFixture fixture) : IClassFixture<ModelFixture>
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public void Model_describes_itself()
    {
        Assert.Equal(["en", "es", "it", "pt"], fixture.Engine.Languages.Order());
        Assert.True(fixture.Engine.StreamingChunkDuration > TimeSpan.Zero);
        Assert.True(fixture.Engine.CanDetectLanguage);
    }

    [Theory]
    [InlineData("es", "reconocimiento de voz")]
    [InlineData("en", "what your country can do for you")]
    public async Task Recording_is_transcribed(string language, string expected)
    {
        var result = await fixture.Engine.TranscribeWavFileAsync(
            ModelFixture.Asset(language + ".wav"), new TranscriptionOptions { Language = language }, Token);

        TestContext.Current.TestOutputHelper?.WriteLine(result.Text);
        Assert.Contains(expected, result.Text, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(language, result.Language);
        var words = result.Words.Where(w => !w.IsLineBreak).ToList();
        Assert.All(words, w => Assert.InRange(w.End, w.Start, result.Duration + TimeSpan.FromSeconds(0.5)));
        Assert.Equal(words.OrderBy(w => w.Start), words);
    }

    [Fact]
    public async Task Segments_give_the_same_text_as_the_whole()
    {
        var samples = await TinyAsrAudio.ReadWavFileAsync(ModelFixture.Asset("es.wav"), Token);
        var options = new TranscriptionOptions { Language = "es" };
        var whole = await fixture.Engine.TranscribeAsync(samples, options, Token);

        var texts = new List<string>();
        await foreach (var segment in fixture.Engine.TranscribeSegmentsAsync(Blocks(samples), options, Token))
        {
            texts.Add(segment.Text);
        }

        Assert.Equal(whole.Text, string.Join(' ', texts));
    }

    [Fact]
    public async Task Live_audio_gives_partial_and_final_words()
    {
        var samples = await TinyAsrAudio.ReadWavFileAsync(ModelFixture.Asset("es.wav"), Token);
        await using var session = fixture.Engine.CreateStreamingSession(new StreamingOptions { Language = "es" });
        var updates = new List<TranscriptionUpdate>();
        await foreach (var block in Blocks(samples))
        {
            updates.AddRange(await session.PushAsync(block, Token));
        }

        updates.AddRange(await session.FinishAsync(Token));

        Assert.Equal("es", session.Language);
        Assert.Contains(updates, u => u is TranscriptionPartial { Text.Length: > 0 });
        var text = string.Join(' ', updates.OfType<TranscriptionCommitted>().Select(c => c.Text));
        TestContext.Current.TestOutputHelper?.WriteLine(text);
        Assert.Contains("reconocimiento de voz", text, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData("es")]
    [InlineData("en")]
    public async Task Language_is_detected(string language)
    {
        var samples = await TinyAsrAudio.ReadWavFileAsync(ModelFixture.Asset(language + ".wav"), Token);
        var result = await fixture.Engine.DetectLanguageAsync(samples, cancellationToken: Token);
        Assert.Equal(language, result?.Language);
        Assert.InRange(result!.Probability, float.Epsilon, 1f);
    }

    [Fact]
    public async Task Silence_has_neither_text_nor_language()
    {
        var silence = new float[3 * TinyAsrAudio.SampleRate];
        var result = await fixture.Engine.TranscribeAsync(silence, new TranscriptionOptions { Language = "en" }, Token);
        Assert.Equal(string.Empty, result.Text);
        Assert.Null(await fixture.Engine.DetectLanguageAsync(silence, cancellationToken: Token));
    }

    [Fact]
    public async Task Samples_that_are_not_numbers_do_not_crash()
    {
        var samples = new float[2 * TinyAsrAudio.SampleRate];
        samples.AsSpan(0, 8_000).Fill(float.NaN);
        samples.AsSpan(8_000, 8_000).Fill(float.PositiveInfinity);
        samples.AsSpan(16_000, 8_000).Fill(1e30f);
        var result = await fixture.Engine.TranscribeAsync(samples, new TranscriptionOptions { Language = "en" }, Token);
        Assert.NotNull(result);
        await using var session = fixture.Engine.CreateStreamingSession(new StreamingOptions { Language = "en" });
        await session.PushAsync(samples, Token);
        await session.FinishAsync(Token);
    }

    [Fact]
    public async Task One_engine_serves_several_callers()
    {
        var samples = await TinyAsrAudio.ReadWavFileAsync(ModelFixture.Asset("es.wav"), Token);
        var options = new TranscriptionOptions { Language = "es", BeamWidth = 1, Context = new ContextHints { Title = "TinyAsrSharp" } };
        var results = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => fixture.Engine.TranscribeAsync(samples, options, Token)));
        Assert.Single(results.Select(r => r.Text).Distinct());
    }

    [Fact]
    public void Language_that_the_model_lacks_is_an_error()
    {
        var engine = fixture.Engine;
        Assert.Throws<TinyAsrLanguageNotSupportedException>(() => engine.CreateStreamingSession(new StreamingOptions { Language = "ja" }));
        Assert.Throws<TinyAsrLanguageNotSupportedException>(() => engine.CreateStreamingSession(new StreamingOptions { Language = "en,es" }));
    }

    [Fact]
    public async Task Session_outlives_its_engine()
    {
        ModelFixture.RequireModels();
        var options = ModelFixture.Options();
        options.DefaultLanguage = "es";
        var engine = await TinyAsrEngine.LoadAsync(options, Token);
        await using var session = engine.CreateStreamingSession();
        await engine.DisposeAsync();
        await session.PushAsync(await TinyAsrAudio.ReadWavFileAsync(ModelFixture.Asset("es.wav"), Token), Token);
        Assert.NotEmpty(await session.FinishAsync(Token));
    }

    [Fact]
    public async Task Uncompressed_models_with_any_path_load_too()
    {
        ModelFixture.RequireModels();
        var folder = Directory.CreateTempSubdirectory("tinyasr-ñ-日本-");
        try
        {
            var options = new TinyAsrOptions
            {
                ModelPath = await UnzipAsync("en-es-it-pt.tzf", folder),
                VadModelPath = await UnzipAsync("silero_vad.onnx", folder),
                DefaultLanguage = "es",
            };
            using var engine = TinyAsrEngine.Load(options);
            var result = await engine.TranscribeWavFileAsync(ModelFixture.Asset("es.wav"), cancellationToken: Token);
            Assert.Contains("voz", result.Text, StringComparison.OrdinalIgnoreCase);
            Assert.False(engine.CanDetectLanguage);
        }
        finally
        {
            folder.Delete(recursive: true);
        }
    }

    [Fact]
    public void Wrong_default_language_fails_when_loading()
    {
        ModelFixture.RequireModels();
        var options = ModelFixture.Options();
        options.DefaultLanguage = "ja";
        Assert.Throws<TinyAsrLanguageNotSupportedException>(() => TinyAsrEngine.Load(options));
    }

    private static async Task<string> UnzipAsync(string name, DirectoryInfo folder)
    {
        var path = Path.Combine(folder.FullName, name);
        await using var input = new GZipStream(File.OpenRead(ModelFixture.Model(name + ".gz")), CompressionMode.Decompress);
        await using var output = File.Create(path);
        await input.CopyToAsync(output, Token);
        return path;
    }

    private static async IAsyncEnumerable<ReadOnlyMemory<float>> Blocks(float[] samples)
    {
        for (var i = 0; i < samples.Length; i += 1_600)
        {
            await Task.Yield();
            yield return samples.AsMemory(i, Math.Min(1_600, samples.Length - i));
        }
    }
}
