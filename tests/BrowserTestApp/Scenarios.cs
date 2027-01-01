using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Text;
using Microsoft.JSInterop;
using TinyAsrSharp;
using TinyAsrSharp.Browser;

namespace BrowserTestApp;

/// <summary>What the tests ask for, by name, from outside the browser. Results go back as text.</summary>
public static class Scenarios
{
    private static IJSRuntime _js = null!;
    private static HttpClient _http = null!;
    private static BrowserTinyAsrEngine? _engine;
    private static BrowserAudio _audio = null!;
    private static IAsyncDisposable? _recording;
    private static ITinyAsrStreamingSession? _session;
    private static readonly StringBuilder Committed = new();
    private static readonly List<string> Partials = [];

    internal static void Start(IJSRuntime js, Uri address) => (_js, _http) = (js, new HttpClient { BaseAddress = address });

    [JSInvokable]
    public static Task<bool> IsCached() => BrowserTinyAsrEngine.IsCachedAsync(_js, Options(null));

    [JSInvokable]
    public static async Task<string> Load(int? threads)
    {
        var progress = new LastValue();
        _audio = await BrowserAudio.CreateAsync(_js);
        _engine = await BrowserTinyAsrEngine.LoadAsync(_js, Options(threads, progress: progress));
        return $"{string.Join(",", _engine.Languages.Order())} threads={_engine.ThreadCount} interpreted={_engine.IsInterpreted} "
            + $"chunk={_engine.StreamingChunkDuration.TotalMilliseconds} detects={_engine.CanDetectLanguage} progress={progress.Value}";
    }

    [JSInvokable]
    public static Task<string> LoadFails(string model, string vad, string? language) => ErrorOf(async () =>
    {
        await using var engine = await BrowserTinyAsrEngine.LoadAsync(
            _js, new BrowserTinyAsrOptions { ModelUrl = model, VadModelUrl = vad, DefaultLanguage = language });
    });

    [JSInvokable]
    public static async Task<string> Transcribe(string file, string? language, string? context, int beamWidth)
    {
        var result = await _engine!.TranscribeAsync(await ReadAsync(file), new TranscriptionOptions
        {
            Language = language,
            BeamWidth = beamWidth,
            Context = context is null ? null : new ContextHints { Title = context, Score = 2 },
        });
        var words = result.Words.Where(w => !w.IsLineBreak).ToList();
        var ordered = words.Zip(words.Skip(1)).All(p => p.First.Start <= p.Second.Start)
            && words.All(w => w.Start <= w.End && w.End <= result.Duration + TimeSpan.FromSeconds(0.5));
        return $"{result.Language}|{result.Text}|{ordered}";
    }

    [JSInvokable]
    public static async Task<string> TranscribeTogether()
    {
        float[] es = await ReadAsync("es.wav"), en = await ReadAsync("en.wav");
        var results = await Task.WhenAll(
            _engine!.TranscribeAsync(es), _engine.TranscribeAsync(en, new TranscriptionOptions { Language = "EN" }));
        return string.Join('|', results.Select(r => r.Text));
    }

    [JSInvokable]
    public static async Task<string> TranscribeSegments()
    {
        var texts = new List<string>();
        await foreach (var segment in _engine!.TranscribeSegmentsAsync(Blocks(await ReadAsync("es.wav"), 1234)))
        {
            texts.Add(segment.Text);
        }

        return string.Join(' ', texts);
    }

    [JSInvokable]
    public static async Task<string> TranscribeSilence() =>
        (await _engine!.TranscribeAsync(new float[32000])).Text + (await _engine.TranscribeAsync(ReadOnlyMemory<float>.Empty)).Text;

    [JSInvokable]
    public static async Task<string> Cancel()
    {
        var samples = Enumerable.Repeat(await ReadAsync("es.wav"), 40).SelectMany(s => s).ToArray();
        using var source = new CancellationTokenSource(300);
        return await ErrorOf(() => _engine!.TranscribeAsync(samples, cancellationToken: source.Token));
    }

    [JSInvokable]
    public static async Task<string> UnknownLanguage() =>
        await ErrorOf(() => _engine!.TranscribeAsync(new float[16000], new TranscriptionOptions { Language = "de" }));

    [JSInvokable]
    public static async Task<string> DetectLanguage(string file)
    {
        var detected = await _engine!.DetectLanguageAsync(await ReadAsync(file));
        return detected is null ? "none" : $"{detected.Language} {detected.Probability.ToString("F2", CultureInfo.InvariantCulture)}";
    }

    [JSInvokable]
    public static async Task<string> DetectNoSpeech() =>
        (await _engine!.DetectLanguageAsync(new float[32000]))?.Language ?? "none";

    [JSInvokable]
    public static async Task<string> Live()
    {
        StartSession();
        await foreach (var block in Blocks(await ReadAsync("es.wav"), 1600))
        {
            Add(await _session!.PushAsync(block));
        }

        return await EndSessionAsync() + "|" + await ErrorOf(() => _session!.PushAsync(new float[1600]));
    }

    [JSInvokable]
    public static async Task StartMicrophone()
    {
        StartSession();
        _recording = await _audio.RecordAsync(async samples => Add(await _session!.PushAsync(samples)));
    }

    [JSInvokable]
    public static string LiveText() => Partials.LastOrDefault() ?? "";

    [JSInvokable]
    public static async Task<string> StopMicrophone()
    {
        await _recording!.DisposeAsync();
        return await EndSessionAsync();
    }

    [JSInvokable]
    public static Task<string> DecodeFails() => ErrorOf(() => _audio.DecodeAsync(new byte[1000]));

    [JSInvokable]
    public static async Task<string> DecodeLikeTheLibrary()
    {
        var file = await _http.GetByteArrayAsync(new Uri("assets/es.wav", UriKind.Relative));
        var browser = await _audio.DecodeAsync(file);
        var library = await TinyAsrAudio.ReadWavAsync(new MemoryStream(file));
        return (browser.Length == library.Length && browser.Zip(library).All(p => Math.Abs(p.First - p.Second) < 1e-4f)).ToString();
    }

    [JSInvokable]
    public static async Task<string> DisposeWhileBusy()
    {
        var samples = Enumerable.Repeat(await ReadAsync("es.wav"), 40).SelectMany(s => s).ToArray();
        var busy = ErrorOf(() => _engine!.TranscribeAsync(samples));
        await Task.Delay(200);
        await _engine!.DisposeAsync();
        return await busy + "|" + await ErrorOf(() => _engine.TranscribeAsync(samples));
    }

    private static BrowserTinyAsrOptions Options(int? threads, IProgress<double>? progress = null) => new()
    {
        ModelUrl = "models/en-es-it-pt.tzf.gz",
        VadModelUrl = "models/silero_vad.onnx.gz",
        ParagraphModelUrl = "models/tinypar.tpar.gz",
        LanguageDetectionModelUrl = "models/tinylid.bin.gz",
        DefaultLanguage = "es",
        ThreadCount = threads,
        DownloadProgress = progress,
    };

    private static void StartSession()
    {
        Committed.Clear();
        Partials.Clear();
        _session = _engine!.CreateStreamingSession();
    }

    private static void Add(IReadOnlyList<TranscriptionUpdate> updates)
    {
        Committed.AppendJoin(' ', updates.OfType<TranscriptionCommitted>().Select(c => c.Text + " "));
        Partials.AddRange(updates.OfType<TranscriptionPartial>().Select(p => p.Text).Where(t => t.Length > 0));
    }

    private static async Task<string> EndSessionAsync()
    {
        Add(await _session!.FinishAsync());
        return $"{_session.Language}|{Committed.ToString().Trim()}|{Partials.Count}";
    }

    private static async Task<float[]> ReadAsync(string file) =>
        await _audio.DecodeAsync(await _http.GetByteArrayAsync(new Uri("assets/" + file, UriKind.Relative)));

    private static async IAsyncEnumerable<ReadOnlyMemory<float>> Blocks(float[] samples, int length)
    {
        for (var i = 0; i < samples.Length; i += length)
        {
            await Task.Yield();
            yield return samples.AsMemory(i, Math.Min(length, samples.Length - i));
        }
    }

    [SuppressMessage("Design", "CA1031", Justification = "The test checks the type.")]
    private static async Task<string> ErrorOf(Func<Task> work)
    {
        try
        {
            await work();
            return "no error";
        }
        catch (Exception e)
        {
            var model = e is TinyAsrModelLoadException load ? load.ModelPath : null;
            return $"{e.GetType().Name}: {e.Message} {model}";
        }
    }

    private sealed class LastValue : IProgress<double>
    {
        public double Value { get; private set; }

        public void Report(double value) => Value = value;
    }
}
