// Writes what you say to the microphone, as you say it. Windows only, because of how it captures the audio (NAudio).
//
//   dotnet run eng/download-models.cs
//   dotnet run --project samples/Microphone -- models [language]
//
// The language is Spanish (es) unless you give another one. Press Enter to finish.
using System.Runtime.Versioning;
using System.Threading.Channels;
using NAudio.Wave;
using TinyAsrSharp;

[assembly: SupportedOSPlatform("windows")]

if (!OperatingSystem.IsWindows())
{
    Console.Error.WriteLine("This sample captures the microphone with a Windows API.");
    return 1;
}

if (args.Length == 0)
{
    Console.Error.WriteLine("Usage: Microphone <models folder> [language]");
    return 1;
}

if (WaveIn.DeviceCount == 0)
{
    Console.Error.WriteLine("There is no microphone.");
    return 1;
}

try
{
    await using var engine = await TinyAsrEngine.LoadAsync(new TinyAsrOptions
    {
        ModelPath = Path.Combine(args[0], "en-es-it-pt.tzf.gz"),
        VadModelPath = Path.Combine(args[0], "silero_vad.onnx.gz"),
        DefaultLanguage = args.ElementAtOrDefault(1) ?? "es",
    });
    await using var session = engine.CreateStreamingSession();

    // the microphone must not wait for the recognition, so the audio goes through a queue
    var audio = Channel.CreateUnbounded<float[]>();
    using var microphone = new WaveIn
    {
        WaveFormat = new WaveFormat(TinyAsrAudio.SampleRate, bits: 16, channels: 1),
        BufferMilliseconds = 100,
    };
    microphone.DataAvailable += (_, e) => audio.Writer.TryWrite(TinyAsrAudio.FromPcm16(e.Buffer.AsSpan(0, e.BytesRecorded)));
    microphone.RecordingStopped += (_, e) => audio.Writer.TryComplete(e.Exception);
    microphone.StartRecording();
    Console.WriteLine($"Speak in '{session.Language}'. Press Enter to finish.");
    _ = Task.Run(() =>
    {
        Console.ReadLine();
        microphone.StopRecording();
    });

    var line = new LiveLine();
    await foreach (var samples in audio.Reader.ReadAllAsync())
    {
        line.Show(await session.PushAsync(samples));
    }

    line.Show(await session.FinishAsync());
    return 0;
}
catch (Exception e) when (e is TinyAsrException or NAudio.MmException)
{
    Console.Error.WriteLine(e.Message);
    return 1;
}

/// <summary>Keeps the words that may still change on the last line, and leaves the final ones above it.</summary>
internal sealed class LiveLine
{
    private int _length;

    public void Show(IReadOnlyList<TranscriptionUpdate> updates)
    {
        foreach (var update in updates)
        {
            switch (update)
            {
                case TranscriptionCommitted { Text.Length: > 0 } committed:
                    Write(committed.Text);
                    Console.WriteLine();
                    _length = 0;
                    break;
                case TranscriptionPartial partial:
                    // the end of the text, if it does not fit: a line that wraps cannot be rewritten
                    var width = Console.IsOutputRedirected ? 80 : Math.Max(20, Console.WindowWidth) - 1;
                    var text = partial.Text;
                    Write(text.Length <= width ? text : text[^width..]);
                    break;
            }
        }
    }

    private void Write(string text)
    {
        Console.Write($"\r{text.PadRight(_length)}");
        _length = text.Length;
    }
}
