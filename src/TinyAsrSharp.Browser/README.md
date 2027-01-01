# TinyAsrSharp.Browser

Speech recognition inside the browser for Blazor WebAssembly, with [TinyASR](https://github.com/dkaraush/tinyasr). It
transcribes recordings and the microphone in 75 languages. The audio never leaves the computer: there is no server.

It runs the official engine, compiled to WebAssembly, and has the same interface as
[TinyAsrSharp](https://www.nuget.org/packages/TinyAsrSharp), which is for desktop and servers. It is unofficial, and not
affiliated with TinyASR or its author.

## Install

```shell
dotnet add package TinyAsrSharp.Browser --prerelease
```

It works in Blazor WebAssembly applications on .NET 8 and later. It is tested in Microsoft Edge, on Windows and Linux.
Chrome uses the same engine. Firefox, Safari and phones have not been tested yet.

## Add the models

The package does not include models. Download these files from the
[TinyASR repository](https://github.com/dkaraush/tinyasr/tree/c2e03f26442ab2e4b9e14c3919a85eede2f86d84/models) and publish
them with your application, for example in `wwwroot/models`:

- A recognition model of about 30 MiB, such as `en-es-it-pt.tzf.gz`. See the
  [list of models](https://github.com/josuecaleb6482/TinyAsrSharp/blob/main/docs/models.md).
- `silero_vad.onnx.gz`, which finds the speech in the audio.
- Optional: `tinylid.bin.gz` detects the language, and `tinypar.tpar.gz` splits long texts into paragraphs.

The browser keeps them after the first visit.

## Transcribe a file

```razor
@using TinyAsrSharp
@using TinyAsrSharp.Browser
@inject IJSRuntime JS

@code {
    private BrowserTinyAsrEngine? engine;
    private BrowserAudio? audio;

    private async Task LoadAsync()
    {
        audio = await BrowserAudio.CreateAsync(JS);
        engine = await BrowserTinyAsrEngine.LoadAsync(JS, new BrowserTinyAsrOptions
        {
            ModelUrl = "models/en-es-it-pt.tzf.gz",
            VadModelUrl = "models/silero_vad.onnx.gz",
            DefaultLanguage = "en",
        });
    }

    private async Task<string> TranscribeAsync(byte[] file) // WAV, MP3, M4A... what the browser can play
    {
        var result = await engine!.TranscribeAsync(await audio!.DecodeAsync(file));
        return result.Text;
    }
}
```

Dispose both objects when you no longer need them. `DownloadProgress` reports the download, and `IsCachedAsync` says whether
the models are already in the browser.

## Transcribe the microphone

```csharp
session = engine.CreateStreamingSession(new StreamingOptions { LowCpu = true });
recording = await audio.RecordAsync(async samples => Show(await session.PushAsync(samples)));

// to stop
await recording.DisposeAsync();
Show(await session.FinishAsync()); // the last words
await session.DisposeAsync();
```

`Show` receives the same updates as on the desktop: see
[how to handle them](https://github.com/josuecaleb6482/TinyAsrSharp#transcribe-live-audio). The browser only offers the
microphone on HTTPS and on `localhost`. The
[sample](https://github.com/josuecaleb6482/TinyAsrSharp/tree/main/samples/Browser) is a complete application.

## Threads

By default the engine uses up to 4 threads; `ThreadCount` changes it. Browsers only allow threads on pages that are
[cross-origin isolated](https://developer.mozilla.org/en-US/docs/Web/API/Window/crossOriginIsolated). Without that, the engine
runs on one thread. To get it, send these headers with every file of the application:

```text
Cross-Origin-Opener-Policy: same-origin
Cross-Origin-Embedder-Policy: require-corp
```

If your host cannot send headers, as GitHub Pages, copy `sw.js` and `isolate.js` from the sample, and how its `index.html`
starts Blazor.

## Microsoft Edge runs it slowly

The enhanced security of Edge turns off the WebAssembly compiler on some sites. Everything still works, but many times
slower, which is not enough for live audio. A page cannot change that: the user has to turn it off for the site, from the icon
next to the address. `BrowserTinyAsrEngine.IsInterpreted` tells you when to explain it to them, as the sample does.

## Limitations

- In live audio, the engine sometimes repeats a word at the start of a sentence, depending on the speed of the computer.
- Disposing the engine stops the recognitions in progress, which fail with `TinyAsrException`.
- It is not for Blazor Server, where the audio would have to travel to the server and back.

## License

[Apache License 2.0](https://github.com/josuecaleb6482/TinyAsrSharp/blob/main/LICENSE), the same as TinyASR. See also
the [third-party notices](https://github.com/josuecaleb6482/TinyAsrSharp/blob/main/THIRD-PARTY-NOTICES.md).
