# TinyAsrSharp

Speech recognition for .NET that runs on your own computer, with [TinyASR](https://github.com/dkaraush/tinyasr). It
transcribes recordings and live audio in 75 languages, with the times of each word. The audio never leaves the device.

This is an unofficial wrapper of the original library, which does all the recognition. It is not affiliated with TinyASR
or its author.

[Español](https://github.com/josuecaleb6482/TinyAsrSharp/blob/main/README.es.md)

## Install

```shell
dotnet add package TinyAsrSharp --prerelease
```

| System | Architectures | Notes |
| --- | --- | --- |
| Windows | x64, Arm64 | |
| Linux | x64, Arm64 | glibc 2.17 or later. Alpine (musl) is not supported yet. |
| macOS | x64, Arm64 | |

It works on .NET 8 and later. Microsoft [ended the support](https://devblogs.microsoft.com/dotnet/dotnet-8-9-end-of-support/)
of .NET 8 and 9 in November 2026, so .NET 10 or later is recommended.

For Blazor WebAssembly, where the recognition runs in the browser, use
[TinyAsrSharp.Browser](https://github.com/josuecaleb6482/TinyAsrSharp/blob/main/src/TinyAsrSharp.Browser/README.md).

## Download the models

The package does not include models, because each one is about 30 MiB and you only need those of your languages. You need
two files from the [TinyASR repository](https://github.com/dkaraush/tinyasr/tree/c2e03f26442ab2e4b9e14c3919a85eede2f86d84/models):

- A recognition model, such as [`en-es-it-pt.tzf.gz`](https://raw.githubusercontent.com/dkaraush/tinyasr/c2e03f26442ab2e4b9e14c3919a85eede2f86d84/models/en-es-it-pt.tzf.gz) for English, Spanish, Italian and Portuguese. See the
  [list of models](https://github.com/josuecaleb6482/TinyAsrSharp/blob/main/docs/models.md).
- [`silero_vad.onnx.gz`](https://raw.githubusercontent.com/dkaraush/tinyasr/c2e03f26442ab2e4b9e14c3919a85eede2f86d84/models/silero_vad.onnx.gz), which finds the speech in the audio.

And two more are optional: [`tinylid.bin.gz`](https://raw.githubusercontent.com/dkaraush/tinyasr/c2e03f26442ab2e4b9e14c3919a85eede2f86d84/models/tinylid.bin.gz) detects the language, and [`tinypar.tpar.gz`](https://raw.githubusercontent.com/dkaraush/tinyasr/c2e03f26442ab2e4b9e14c3919a85eede2f86d84/models/tinypar.tpar.gz) splits long texts into paragraphs.

Save them in a folder of your application, such as `models`. There is no need to unzip them.

## Transcribe a recording

```csharp
using TinyAsrSharp;

await using var engine = await TinyAsrEngine.LoadAsync(new TinyAsrOptions
{
    ModelPath = "models/en-es-it-pt.tzf.gz",
    VadModelPath = "models/silero_vad.onnx.gz",
    DefaultLanguage = "en",
});

var result = await engine.TranscribeWavFileAsync("meeting.wav");
Console.WriteLine(result.Text);

foreach (var word in result.Words)
{
    Console.WriteLine($"{word.Start} {word.Text}");
}
```

Load the engine once and share it: it is safe to use from several threads.

The engine takes mono audio at 16 kHz, as `float` samples from -1 to 1. `TinyAsrAudio` converts WAV files of any sample
rate, and 16-bit PCM. For other formats, such as MP3, decode the audio first with a library like NAudio or FFmpeg.

For long recordings, `TranscribeSegmentsAsync` reads the audio in blocks and returns each segment as soon as it is ready.

## Transcribe live audio

```csharp
await using var session = engine.CreateStreamingSession(new StreamingOptions { Language = "en" });

await foreach (var samples in microphone) // your blocks of mono 16 kHz samples
{
    Show(await session.PushAsync(samples));
}

Show(await session.FinishAsync()); // the last words

static void Show(IReadOnlyList<TranscriptionUpdate> updates)
{
    foreach (var update in updates)
    {
        switch (update)
        {
            case TranscriptionCommitted final:
                Console.WriteLine($"\r{final.Text}"); // final words
                break;
            case TranscriptionPartial partial:
                Console.Write($"\r{partial.Text}"); // replaces the previous partial
                break;
        }
    }
}
```

| Update | What it means |
| --- | --- |
| `TranscriptionPartial` | Words that may still change. They replace the previous partial. |
| `TranscriptionCommitted` | Final words, to append to the text. |
| `EndOfTurnEstimated` | At a pause, the probability that the speaker has finished. |
| `TranscriptionReplaced` | The whole text again, with paragraphs. It replaces all the committed words. It only comes from `FinishAsync`, and only if you set `ParagraphModelPath`. |

Ignore the types that you do not know: later versions may add more.

To try it with your own voice on Windows, run the [microphone sample](https://github.com/josuecaleb6482/TinyAsrSharp/tree/main/samples/Microphone).

## Detect the language

TinyASR recognizes one language at a time and never guesses it. If you do not know the language, set
`LanguageDetectionModelPath` and ask first:

```csharp
var detected = await engine.DetectLanguageAsync(samples);
var result = await engine.TranscribeAsync(samples, new TranscriptionOptions { Language = detected?.Language ?? "en" });
```

## Use dependency injection

```csharp
builder.Services.Configure<TinyAsrOptions>(builder.Configuration.GetSection("TinyAsr"));
builder.Services.AddTinyAsr();
```

```json
{
  "TinyAsr": {
    "ModelPath": "models/en-es-it-pt.tzf.gz",
    "VadModelPath": "models/silero_vad.onnx.gz",
    "DefaultLanguage": "en"
  }
}
```

Then ask for `ITinyAsrEngine` in your constructors. The models load the first time that the engine is resolved. To find
errors at startup, resolve it there: `app.Services.GetRequiredService<ITinyAsrEngine>();`.

## Settings

| `TinyAsrOptions` | |
| --- | --- |
| `ModelPath`, `VadModelPath` | The two required models. |
| `ParagraphModelPath`, `LanguageDetectionModelPath` | The two optional models. |
| `DefaultLanguage` | The language when a transcription does not name one. |
| `ThreadCount` | Threads for one recognition. The default is 1. |

| `TranscriptionOptions` | |
| --- | --- |
| `Language` | The language of this audio. |
| `BeamWidth` | 4 by default. 1 is faster and less precise. |
| `Context` | Titles or descriptions, which help with names and rare words. |

`StreamingOptions` adds `LowCpu`, which saves processor time in exchange for less precise partial results.

## Errors

The errors of the library derive from `TinyAsrException`:

- `TinyAsrModelLoadException`: a model is missing, damaged, or of another version.
- `TinyAsrLanguageNotSupportedException`: the model does not have that language.
- `TinyAsrAudioFormatException`: the WAV file is not supported.
- `TinyAsrNativeLibraryException`: the native library does not work on this system.

## Limitations

- A call that already started cannot be cancelled inside the native code. Cancellation takes effect between pieces of audio,
  which have at most 20 seconds.
- If the native code hits an internal error (a Rust panic), the process ends. .NET cannot catch it. If you process
  audio from strangers on a server, consider a separate process.
- The tests of this package recognize short recordings in English and Spanish. They do not measure precision: for that, see
  the [benchmark of TinyASR](https://dkaraush.github.io/tinyasr/benchmark.html).

## More

- Samples: [browser](https://github.com/josuecaleb6482/TinyAsrSharp/tree/main/samples/Browser), [microphone](https://github.com/josuecaleb6482/TinyAsrSharp/tree/main/samples/Microphone) and [WAV files](https://github.com/josuecaleb6482/TinyAsrSharp/tree/main/samples/Transcribe)
- [Architecture and decisions](https://github.com/josuecaleb6482/TinyAsrSharp/blob/main/docs/architecture.md)
- [Contribute, report an error or ask for a feature](https://github.com/josuecaleb6482/TinyAsrSharp/blob/main/CONTRIBUTING.md)

## License

[Apache License 2.0](https://github.com/josuecaleb6482/TinyAsrSharp/blob/main/LICENSE), the same as TinyASR. See also
the [third-party notices](https://github.com/josuecaleb6482/TinyAsrSharp/blob/main/THIRD-PARTY-NOTICES.md).
