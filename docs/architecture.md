# Architecture

## How TinyASR runs

TinyASR is a Rust library with no .NET API. It offers three ways in:

| Option | Result |
| --- | --- |
| **C API as a native library** (chosen) | The official, documented interface (`include/tinyasr.h`, `include/tinylid.h`). .NET calls it directly, with every processor optimization and all the features. It needs one binary per platform. |
| WebAssembly in a runtime such as Wasmtime | One binary for all, but it adds a large native dependency, which also has one binary per platform. It loses the processor-specific code, and the official `.wasm` files expect a browser page that provides their functions. |
| Rust API | There is no direct way to call it from .NET. It would need a C interface like the one that already exists. |

The official build only produces a static library, which .NET cannot load. `native/` is a crate of one line that links
the official code, unchanged, into a dynamic library. `eng/build-native.cs` downloads that code from the official
repository at a fixed commit.

The version on crates.io (0.1.0) is not used: it is older, and it was published under the GPL 3.0.

## In the browser

`TinyAsrSharp.Browser` is another package, because it shares no binaries with this one and depends on JavaScript. It
implements `ITinyAsrEngine` directly and not `ISpeechBackend`, whose calls are synchronous: in the browser everything is a
message to a Web Worker, so that the page does not freeze.

```text
BrowserTinyAsrEngine, BrowserAudio    public API
tinyasr.js, audio.js, recorder.js     the page: messages, decoding, microphone
worker.js, helper.js                  the workers: models, recognitions, threads
tinyasr*.wasm                         TinyASR and its C API, from the official web build
```

There are four `.wasm` files, with and without threads and relaxed SIMD, and the browser only downloads the one that it can
use. The code that runs the threads comes from the demo page of TinyASR. Models are kept in the cache storage of the browser.

## Layers

```text
ITinyAsrEngine, ITinyAsrStreamingSession    public API: options, results, exceptions
TinyAsrEngine, StreamingSession             threads, cancellation, blocks of audio
ISpeechBackend                              internal: what is needed from TinyASR
NativeBackend, NativeMethods, handles       the C API
tinyasrsharp_native (.dll, .so, .dylib)       TinyASR
```

- **Memory.** Each native object has a `SafeHandle`. Recognitions keep the model alive, so disposing the engine in the
  middle of one is safe: the model is freed when the last one ends.
- **Threads.** The work runs on the thread pool. The model is shared between recognitions; each session processes its calls
  in order, because the native objects are not thread-safe.
- **Version.** On load, `tinyasr_version()` is compared with the version that the declarations were written for.
- **AOT and trimming.** P/Invoke code is generated at compile time (`LibraryImport`), and there is no reflection.

## Compatibility between versions

- The package follows SemVer. In 0.x versions, a minor version may break the API. From 1.0, only a major version may.
- The public API is written down in `PublicAPI.*.txt`. A change that is not there does not compile.
- After the first stable version, `PackageValidationBaselineVersion` will compare each package with the previous one.
- Interfaces may gain members in minor versions: they are there to consume and mock. `TranscriptionUpdate` may gain types,
  so ignore the ones you do not know.
- A new version of the TinyASR models that the library cannot read, or one that old models do not work with, is a breaking
  change.
