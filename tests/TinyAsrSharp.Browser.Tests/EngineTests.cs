namespace TinyAsrSharp.Browser.Tests;

/// <summary>One page with the engine loaded, for the tests that leave it as it was.</summary>
public sealed class EnginePage : IAsyncLifetime
{
    private TestSite? _site;

    internal TestBrowser Browser { get; private set; } = null!;

    internal string Loaded { get; private set; } = "";

    public async ValueTask InitializeAsync()
    {
        // A fixture cannot skip: the constructor of the tests does.
        if (!Paths.Ready)
        {
            return;
        }

        _site = await TestSite.StartAsync();
        Browser = await TestBrowser.OpenAsync(_site);
        Loaded = await Browser.RunAsync("Load", 4);
    }

    public async ValueTask DisposeAsync()
    {
        if (Browser is not null)
        {
            await Browser.DisposeAsync();
        }

        if (_site is not null)
        {
            await _site.DisposeAsync();
        }
    }
}

/// <summary>The real engine and models in a real browser.</summary>
public class EngineTests : IClassFixture<EnginePage>
{
    private const string Spanish = "Hola, buenos días. Esta es una prueba de reconocimiento de voz en español.";

    private readonly EnginePage _page;

    public EngineTests(EnginePage page)
    {
        Paths.Require();
        _page = page;
    }

    private TestBrowser Browser => _page.Browser;

    [Fact]
    public void Engine_describes_itself() =>
        Assert.Equal("en,es,it,pt threads=4 interpreted=False chunk=320 detects=True progress=1", _page.Loaded);

    [Fact]
    public async Task Recording_is_transcribed() =>
        Assert.Equal($"es|{Spanish}|True", await Browser.RunAsync("Transcribe", "es.wav", null, null, 4));

    [Fact]
    public async Task Options_are_used()
    {
        var text = await Browser.RunAsync("Transcribe", "en.wav", "en", "John F. Kennedy", 1);

        Assert.StartsWith("en|", text, StringComparison.Ordinal);
        Assert.Contains("what your country can do for you", text, StringComparison.OrdinalIgnoreCase);
        Assert.EndsWith("|True", text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Recordings_can_be_transcribed_at_the_same_time()
    {
        var texts = (await Browser.RunAsync("TranscribeTogether")).Split('|');

        Assert.Equal(Spanish, texts[0]);
        Assert.Contains("what your country can do for you", texts[1], StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Segments_give_the_same_text_as_the_whole() =>
        Assert.Equal(Spanish, await Browser.RunAsync("TranscribeSegments"));

    [Fact]
    public async Task Silence_gives_no_text() => Assert.Empty(await Browser.RunAsync("TranscribeSilence"));

    [Fact]
    public async Task Cancelled_transcription_leaves_the_engine_usable()
    {
        Assert.StartsWith("TaskCanceledException", await Browser.RunAsync("Cancel"), StringComparison.Ordinal);
        Assert.Contains(Spanish, await Browser.RunAsync("Transcribe", "es.wav", null, null, 4), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Language_that_the_model_lacks_is_an_error() =>
        Assert.StartsWith("TinyAsrLanguageNotSupportedException", await Browser.RunAsync("UnknownLanguage"), StringComparison.Ordinal);

    [Theory]
    [InlineData("es.wav", "es 0.09")] // a synthetic voice; the same numbers as on the desktop
    [InlineData("en.wav", "en 0.88")]
    public async Task Language_is_detected(string file, string expected) =>
        Assert.Equal(expected, await Browser.RunAsync("DetectLanguage", file));

    [Fact]
    public async Task Silence_has_no_language() => Assert.Equal("none", await Browser.RunAsync("DetectNoSpeech"));

    [Fact]
    public async Task Audio_is_decoded_like_the_library_does() =>
        Assert.Equal("True", await Browser.RunAsync("DecodeLikeTheLibrary"));

    [Fact]
    public async Task File_that_is_not_audio_is_an_error() =>
        Assert.StartsWith("TinyAsrAudioFormatException", await Browser.RunAsync("DecodeFails"), StringComparison.Ordinal);

    [Fact]
    public async Task Models_that_cannot_be_loaded_are_named()
    {
        const string Model = "models/en-es-it-pt.tzf.gz", Vad = "models/silero_vad.onnx.gz";

        var missing = await Browser.RunAsync("LoadFails", "models/missing.gz", Vad, null);
        var wrong = await Browser.RunAsync("LoadFails", "assets/es.wav", Vad, null);
        var wrongVad = await Browser.RunAsync("LoadFails", Model, "assets/es.wav", null);
        var language = await Browser.RunAsync("LoadFails", Model, Vad, "fr");

        Assert.Matches("^TinyAsrModelLoadException: .*404.* http.*/models/missing.gz$", missing);
        Assert.Matches("^TinyAsrModelLoadException: .* http.*/assets/es.wav$", wrong);
        Assert.Matches("^TinyAsrModelLoadException: .* http.*/assets/es.wav$", wrongVad);
        Assert.StartsWith("TinyAsrLanguageNotSupportedException", language, StringComparison.Ordinal);
    }
}
