# Changelog

This project follows [Keep a Changelog](https://keepachangelog.com/en/1.1.0/) and
[Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

## [0.1.0-preview.3]

### Added

- TinyAsrSharp.Browser, a new package for Blazor WebAssembly. It transcribes files and the microphone inside the browser, with
  the same interface, `ITinyAsrEngine`.
- The constructors of `TinyAsrModelLoadException`, `TinyAsrLanguageNotSupportedException` and `TinyAsrAudioFormatException` are
  public, for other implementations of `ITinyAsrEngine`.

## [0.1.0-preview.2]

The code is the same as in 0.1.0-preview.1.

### Changed

- The README explains every update of the live audio, and its example also shows the last words.

## [0.1.0-preview.1]

First version, based on TinyASR `c2e03f2` (API version 10).

### Added

- `TinyAsrEngine` loads the official TinyASR models, compressed with gzip or not.
- Transcription of whole recordings, by segments, and of live audio, with the times of each word.
- Language detection, paragraphs, and context hints for names and rare words.
- `TinyAsrAudio` reads WAV files and changes sample rates.
- `AddTinyAsr` registers the engine in `IServiceCollection`, with its settings in `IOptions<TinyAsrOptions>`.
- Native libraries for Windows, Linux (glibc) and macOS, on x64 and Arm64.
