# Contributing

Thank you for helping. You can write in English or Spanish.

## Report an error or ask for a feature

Open an [issue](https://github.com/josuecaleb6482/TinyAsrSharp/issues/new/choose). If the transcription itself is wrong,
try the same audio in the [TinyASR demo](https://dkaraush.github.io/tinyasr/web/) first. If it is also wrong there, the
problem belongs to the [TinyASR project](https://github.com/dkaraush/tinyasr/issues).

Report security problems [in private](SECURITY.md).

## Build and test

You need the [.NET 10 SDK](https://dotnet.microsoft.com/download), the .NET 8 runtime to run every test, git, and
[Rust](https://rustup.rs). On Windows, Rust also needs the C++ tools of Visual Studio, which its installer offers.

```shell
dotnet run eng/build-native.cs       # the native library for your computer
dotnet run eng/download-models.cs    # the models for the integration tests, 37 MiB
dotnet test
```

Without the models, the tests that need them are skipped.

The tests of TinyAsrSharp.Browser open Microsoft Edge. To use another browser, set `TINYASR_BROWSER` to `chrome` or to the
path of one based on Chromium. They need the WebAssembly files and a published application, and are skipped without them:

```shell
dotnet run eng/build-native.cs -- --rid browser-wasm
dotnet publish tests/BrowserTestApp -c Release -o artifacts/browser-test-app
dotnet test --project tests/TinyAsrSharp.Browser.Tests
```

To create the packages for your computer only:

```shell
dotnet pack src/TinyAsrSharp -o artifacts/packages -p:RequiredNativeRids=win-x64
dotnet pack src/TinyAsrSharp.Browser -o artifacts/packages
dotnet run eng/validate-package.cs -- artifacts/packages win-x64
```

## Change the code

- Open an issue first for large changes.
- Add tests. Warnings are errors, and CI checks the format with `dotnet format --verify-no-changes`.
- If you change the public API, update `PublicAPI.Unshipped.txt` (the editor offers a fix for RS0016), the XML documentation
  and the README.
- Describe the change under `Unreleased` in [CHANGELOG.md](CHANGELOG.md).
- Do not add recognition code: the engine is TinyASR. Read [the architecture](docs/architecture.md).

Contributions are accepted under the [Apache License 2.0](LICENSE).

## Update TinyASR

Follow the steps at the top of `eng/build-native.cs`. The commit also appears in `eng/download-models.cs`, the README files,
`docs/models.md` and `THIRD-PARTY-NOTICES.md`.

## Publish a version

1. Set the version in `Directory.Build.props`, and move the changes of `CHANGELOG.md` to a section with that version.
2. For a stable version, move the lines of `PublicAPI.Unshipped.txt` to `PublicAPI.Shipped.txt`.
3. Push a tag such as `v0.1.0`. The `Release` workflow builds, tests and validates everything, and creates the GitHub Release.

It only publishes to NuGet.org if the repository variable `PUBLISH_TO_NUGET` is `true`. Before that:

1. On NuGet.org, create a [trusted publishing](https://learn.microsoft.com/en-us/nuget/nuget-org/trusted-publishing) policy
   for this repository that covers both packages, with the workflow `release.yml` and the environment `nuget`.
2. On GitHub, create the environment `nuget`, and the secret `NUGET_USER` with your NuGet.org user name, not your email.

No API key is stored. A published version cannot be deleted from NuGet.org or replaced, only unlisted.
