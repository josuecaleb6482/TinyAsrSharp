// Builds the native TinyASR library and leaves it in artifacts/native/{rid}/native, where the .NET projects take it from.
//
//   dotnet run eng/build-native.cs                        this computer
//   dotnet run eng/build-native.cs -- --rid linux-arm64   another platform (repeat --rid for several)
//   dotnet run eng/build-native.cs -- --rid browser-wasm  the WebAssembly files of src/TinyAsrSharp.Browser/wwwroot
//   dotnet run eng/build-native.cs -- --zig ...           with cargo-zigbuild: Linux libraries that run on older systems
//
// It needs git and Rust (https://rustup.rs). The sources of TinyASR come from its official repository, at the commit
// below and without its models. To move to another version: change the commit, compare include/*.h with
// src/TinyAsrSharp/Internal/Native/NativeMethods.cs, check LICENSE, and run the integration tests.
#:property PublishAot=false
#:property DeterministicSourcePaths=false
#:property NoWarn=CA1303

using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

const string Repository = "https://github.com/dkaraush/tinyasr";
const string Commit = "c2e03f26442ab2e4b9e14c3919a85eede2f86d84";

// WebAssembly threads need the standard library built again with them, which only a nightly version of Rust can do.
const string Browser = "browser-wasm";
const string BrowserTarget = "wasm32-unknown-unknown";
const string BrowserToolchain = "nightly-2027-01-01";

// rid -> Rust target. On Windows, Rust must use the MSVC toolchain, its default.
var targets = new Dictionary<string, string>
{
    ["win-x64"] = OperatingSystem.IsWindows() ? "x86_64-pc-windows-msvc" : "x86_64-pc-windows-gnu",
    ["win-arm64"] = "aarch64-pc-windows-msvc",
    ["linux-x64"] = "x86_64-unknown-linux-gnu",
    ["linux-arm64"] = "aarch64-unknown-linux-gnu",
    ["osx-x64"] = "x86_64-apple-darwin",
    ["osx-arm64"] = "aarch64-apple-darwin",
    [Browser] = BrowserTarget,
};

var root = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(ScriptPath())!, ".."));
var native = Path.Combine(root, "native");
var rids = new List<string>();
var zig = false;
for (var i = 0; i < args.Length; i++)
{
    switch (args[i])
    {
        case "--rid" when i + 1 < args.Length:
            rids.Add(args[++i]);
            break;
        case "--zig":
            zig = true;
            break;
        default:
            return Fail($"Unknown argument '{args[i]}'. Usage: build-native.cs [--rid <rid>]... [--zig]");
    }
}

if (rids.Count == 0)
{
    rids.Add(HostRid());
}

if (rids.Find(r => !targets.ContainsKey(r)) is { } unknown)
{
    return Fail($"Unknown platform '{unknown}'. It must be one of: {string.Join(", ", targets.Keys)}.");
}

FetchSources();
foreach (var rid in rids)
{
    if (rid == Browser)
    {
        BuildForBrowser();
    }
    else
    {
        Build(rid, targets[rid]);
    }
}

return 0;

void FetchSources()
{
    var upstream = Path.Combine(native, "upstream");
    var marker = Path.Combine(upstream, ".commit");
    if (File.Exists(marker) && File.ReadAllText(marker).Trim() == Commit
        && Directory.Exists(Path.Combine(upstream, "web", "wasm")))
    {
        return;
    }

    if (Directory.Exists(upstream))
    {
        foreach (var file in Directory.EnumerateFiles(upstream, "*", SearchOption.AllDirectories))
        {
            File.SetAttributes(file, FileAttributes.Normal); // git marks its objects as read-only
        }

        Directory.Delete(upstream, recursive: true);
    }

    Directory.CreateDirectory(upstream);
    Run("git", upstream, "init", "--quiet");
    Run("git", upstream, "config", "core.autocrlf", "false");
    Run("git", upstream, "sparse-checkout", "set", "--no-cone", "/src/", "/include/", "/web/wasm/", "/Cargo.toml", "/LICENSE", "/README.md");

    // --filter: the models are over 1 GB, and are not downloaded
    Run("git", upstream, "fetch", "--quiet", "--depth", "1", "--filter=blob:none", Repository, Commit);
    Run("git", upstream, "remote", "add", "origin", Repository);
    Run("git", upstream, "config", "remote.origin.promisor", "true");
    Run("git", upstream, "config", "remote.origin.partialclonefilter", "blob:none");
    Run("git", upstream, "checkout", "--quiet", Commit);
    File.WriteAllText(marker, Commit);
}

void Build(string rid, string target)
{
    Run("rustup", native, "target", "add", target);

    // a directory per target: the flags differ
    var output = Path.Combine(native, "target", rid);
    var glibc = zig && rid.StartsWith("linux-", StringComparison.Ordinal) ? ".2.17" : "";
    var flags = new List<string> { $"--remap-path-prefix={native}=native" };
    if (target.EndsWith("-msvc", StringComparison.Ordinal))
    {
        flags.Add("-Ctarget-feature=+crt-static"); // no need for the Visual C++ redistributable
    }

    Environment.SetEnvironmentVariable("CARGO_ENCODED_RUSTFLAGS", string.Join('\x1f', flags));
    Run("cargo", native, zig ? "zigbuild" : "build", "--release", "--locked", "--target", target + glibc, "--target-dir", output);

    var name = rid.Split('-')[0] switch
    {
        "win" => "tinyasrsharp_native.dll",
        "osx" => "libtinyasrsharp_native.dylib",
        _ => "libtinyasrsharp_native.so",
    };
    var destination = Path.Combine(root, "artifacts", "native", rid, "native", name);
    Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
    File.Copy(Path.Combine(output, target, "release", name), destination, overwrite: true);
    Console.WriteLine(destination);
}

// The official web build (web/build.sh of TinyASR), with its same flags: with and without threads, and with and without
// relaxed SIMD, which not every browser has.
void BuildForBrowser()
{
    Run("rustup", native, "toolchain", "install", BrowserToolchain, "--profile", "minimal", "--component", "rust-src", "--no-self-update");
    string[] threads =
    [
        "-Clink-arg=--shared-memory", "-Clink-arg=--import-memory",
        "-Clink-arg=--initial-memory=67108864", "-Clink-arg=--max-memory=1073741824",
        .. new[] { "__wasm_init_tls", "__tls_size", "__tls_align", "__stack_pointer" }.Select(e => $"-Clink-arg=--export={e}"),
    ];
    const string Atomics = ",+atomics,+bulk-memory,+mutable-globals";
    BuildVariant("tinyasr", "+simd128");
    BuildVariant("tinyasr-relaxed", "+simd128,+relaxed-simd");
    BuildVariant("tinyasr-mt", "+simd128" + Atomics, threads);
    BuildVariant("tinyasr-mt-relaxed", "+simd128,+relaxed-simd" + Atomics, threads);
}

void BuildVariant(string name, string features, params string[] flags)
{
    var output = Path.Combine(native, "target", Browser, name);
    Environment.SetEnvironmentVariable("RUSTUP_TOOLCHAIN", BrowserToolchain);
    Environment.SetEnvironmentVariable("CARGO_PROFILE_RELEASE_TRIM_PATHS", "all"); // no local paths in the files
    Environment.SetEnvironmentVariable("CARGO_ENCODED_RUSTFLAGS", string.Join('\x1f', [$"-Ctarget-feature={features}", .. flags]));
    Run("cargo", Path.Combine(native, "upstream", "web", "wasm"), "build", "-Zbuild-std=std,panic_abort", "--release", "--target", BrowserTarget, "--target-dir", output);
    Environment.SetEnvironmentVariable("RUSTUP_TOOLCHAIN", null);
    Environment.SetEnvironmentVariable("CARGO_PROFILE_RELEASE_TRIM_PATHS", null);

    var destination = Path.Combine(root, "src", "TinyAsrSharp.Browser", "wwwroot", name + ".wasm");
    File.Copy(Path.Combine(output, BrowserTarget, "release", "tinyasr_web.wasm"), destination, overwrite: true);
    Console.WriteLine(destination);
}

static string HostRid()
{
    var system = OperatingSystem.IsWindows() ? "win" : OperatingSystem.IsMacOS() ? "osx" : "linux";
    return $"{system}-{RuntimeInformation.OSArchitecture.ToString().ToLowerInvariant()}";
}

static void Run(string program, string directory, params string[] arguments)
{
    using var process = Process.Start(new ProcessStartInfo(program, arguments) { WorkingDirectory = directory })!;
    process.WaitForExit();
    if (process.ExitCode != 0)
    {
        throw new InvalidOperationException($"'{program} {string.Join(' ', arguments)}' failed with code {process.ExitCode}.");
    }
}

static int Fail(string message)
{
    Console.Error.WriteLine(message);
    return 1;
}

static string ScriptPath([CallerFilePath] string path = "") => path;
