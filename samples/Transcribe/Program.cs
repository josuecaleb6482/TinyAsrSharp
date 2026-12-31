// Transcribes a WAV file, whole or as if it were live audio:
//
//   dotnet run eng/download-models.cs
//   dotnet run --project samples/Transcribe -- models audio.wav [language] [--live]
//
// Without a language, it is detected first. For real live audio, see the Microphone sample.
using TinyAsrSharp;

var live = args.Contains("--live");
var positional = args.Where(a => a != "--live").ToArray();
if (positional.Length < 2)
{
    Console.Error.WriteLine("Usage: Transcribe <models folder> <file.wav> [language] [--live]");
    return 1;
}

var (models, file) = (positional[0], positional[1]);
try
{
    await using var engine = await TinyAsrEngine.LoadAsync(new TinyAsrOptions
    {
        ModelPath = Path.Combine(models, "en-es-it-pt.tzf.gz"),
        VadModelPath = Path.Combine(models, "silero_vad.onnx.gz"),
        LanguageDetectionModelPath = Path.Combine(models, "tinylid.bin.gz"),
        ParagraphModelPath = Path.Combine(models, "tinypar.tpar.gz"),
    });

    var samples = await TinyAsrAudio.ReadWavFileAsync(file);
    var language = positional.ElementAtOrDefault(2);
    if (language is null)
    {
        var minute = samples.AsMemory(0, Math.Min(samples.Length, 60 * TinyAsrAudio.SampleRate));
        if (await engine.DetectLanguageAsync(minute) is not { } detected)
        {
            Console.Error.WriteLine("No speech was heard.");
            return 1;
        }

        language = detected.Language;
        Console.WriteLine($"Language: {language} ({detected.Probability:P0})");
    }

    if (live)
    {
        await TranscribeLiveAsync(engine, samples, language);
        return 0;
    }

    var result = await engine.TranscribeAsync(samples, new TranscriptionOptions { Language = language });
    foreach (var segment in result.Segments)
    {
        Console.WriteLine($"[{segment.Start:mm\\:ss\\.ff} - {segment.End:mm\\:ss\\.ff}] {segment.Text}");
    }

    return 0;
}
catch (TinyAsrException e)
{
    Console.Error.WriteLine(e.Message);
    return 1;
}

static async Task TranscribeLiveAsync(TinyAsrEngine engine, ReadOnlyMemory<float> samples, string language)
{
    await using var session = engine.CreateStreamingSession(new StreamingOptions { Language = language });

    // blocks of 100 ms, as a microphone would give them
    for (var rest = samples; !rest.IsEmpty; rest = rest[Math.Min(1_600, rest.Length)..])
    {
        Show(await session.PushAsync(rest[..Math.Min(1_600, rest.Length)]));
    }

    Show(await session.FinishAsync());
}

static void Show(IReadOnlyList<TranscriptionUpdate> updates)
{
    foreach (var update in updates)
    {
        switch (update)
        {
            case TranscriptionCommitted committed:
                Console.WriteLine($"final:   {committed.Text}");
                break;
            case TranscriptionPartial { Text.Length: > 0 } partial:
                Console.WriteLine($"partial: {partial.Text}");
                break;
        }
    }
}
