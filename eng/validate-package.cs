// Checks the content of the packages before it is published.
//
//   dotnet run eng/validate-package.cs -- artifacts/packages            all the platforms
//   dotnet run eng/validate-package.cs -- artifacts/packages win-x64    only those listed
#:property PublishAot=false

using System.IO.Compression;
using System.Xml.Linq;

string[] all = ["win-x64", "win-arm64", "linux-x64", "linux-arm64", "osx-x64", "osx-arm64"];
string[] frameworks = ["net8.0", "net10.0"];
if (args.Length == 0)
{
    Console.Error.WriteLine("Usage: validate-package.cs <folder> [rid]...");
    return 1;
}

var rids = args.Length > 1 ? args[1..] : all;
var errors = new List<string>();
string[] native = [.. rids.Select(r => $"runtimes/{r}/native/" + r.Split('-')[0] switch
{
    "win" => "tinyasrsharp_native.dll",
    "osx" => "libtinyasrsharp_native.dylib",
    _ => "libtinyasrsharp_native.so",
})];
string[] browser =
[
    .. new[] { "audio.js", "helper.js", "recorder.js", "tinyasr.js", "worker.js" }.Select(f => "staticwebassets/" + f),
    .. new[] { "tinyasr", "tinyasr-relaxed", "tinyasr-mt", "tinyasr-mt-relaxed" }.Select(f => $"staticwebassets/{f}.wasm"),
];
Check("TinyAsrSharp", native);
Check("TinyAsrSharp.Browser", browser);
errors.ForEach(Console.Error.WriteLine);
Console.WriteLine(errors.Count == 0 ? "The packages are valid." : $"{errors.Count} errors");
return errors.Count == 0 ? 0 : 1;

void Check(string id, string[] content)
{
    // the version starts with a number, and the name of another package does not
    var packages = Directory.GetFiles(args[0], id + ".*.nupkg").Where(p => char.IsDigit(Path.GetFileName(p)[id.Length + 1])).ToArray();
    if (packages.Length != 1)
    {
        errors.Add($"There must be one package {id} in '{args[0]}', but there are {packages.Length}.");
        return;
    }

    string[] common = [id + ".nuspec", "README.md", "LICENSE", "THIRD-PARTY-NOTICES.md", "icon.png"];
    using (var package = ZipFile.OpenRead(packages[0]))
    {
        CheckFiles(package, [.. common, .. content, .. frameworks.SelectMany(f => new[] { $"lib/{f}/{id}.dll", $"lib/{f}/{id}.xml" })]);
        CheckMetadata(package, id);
        foreach (var entry in package.Entries.Where(e => e.FullName.StartsWith("runtimes/", StringComparison.Ordinal)))
        {
            CheckArchitecture(entry);
        }
    }

    var symbols = Path.ChangeExtension(packages[0], ".snupkg");
    if (File.Exists(symbols))
    {
        using var package = ZipFile.OpenRead(symbols);
        CheckFiles(package, [id + ".nuspec", .. frameworks.Select(f => $"lib/{f}/{id}.pdb")]);
    }
    else
    {
        errors.Add($"There is no symbol package of {id}.");
    }
}

void CheckFiles(ZipArchive package, IEnumerable<string> files)
{
    // the parts that every package has, besides its files
    var found = package.Entries.Select(e => e.FullName)
        .Where(n => !n.StartsWith("build", StringComparison.Ordinal)) // how the browser files reach the application
        .Where(n => n != "[Content_Types].xml" && !n.StartsWith("_rels/", StringComparison.Ordinal) && !n.StartsWith("package/", StringComparison.Ordinal))
        .ToHashSet();
    errors.AddRange(files.Where(f => !found.Remove(f)).Select(f => $"Missing: {f}"));
    errors.AddRange(found.Select(f => $"Unexpected: {f}"));
}

void CheckMetadata(ZipArchive package, string id)
{
    using var stream = package.GetEntry(id + ".nuspec")!.Open();
    var metadata = XDocument.Load(stream).Root!.Elements().First();
    XElement? Get(string name) => metadata.Elements().FirstOrDefault(e => e.Name.LocalName == name);
    string[] required = ["id", "version", "authors", "description", "tags", "projectUrl", "readme", "icon", "releaseNotes", "copyright"];
    errors.AddRange(required.Where(n => string.IsNullOrWhiteSpace(Get(n)?.Value)).Select(n => $"Missing metadata: {n}"));
    if (Get("license") is not { Value: "Apache-2.0" } license || license.Attribute("type")?.Value != "expression")
    {
        errors.Add("The license must be the expression Apache-2.0.");
    }

    if (Get("repository")?.Attribute("url") is null)
    {
        errors.Add("Missing metadata: repository");
    }
    else if (Environment.GetEnvironmentVariable("GITHUB_ACTIONS") == "true" && Get("repository")!.Attribute("commit") is null)
    {
        errors.Add("Missing metadata: commit of the repository");
    }
}

void CheckArchitecture(ZipArchiveEntry entry)
{
    using var stream = entry.Open();
    using var memory = new MemoryStream();
    stream.CopyTo(memory);
    var bytes = memory.ToArray();
    var rid = entry.FullName.Split('/')[1];
    var arm = rid.EndsWith("arm64", StringComparison.Ordinal);
    var right = rid.Split('-')[0] switch
    {
        "win" => bytes is [(byte)'M', (byte)'Z', ..] && Read16(bytes, BitConverter.ToInt32(bytes, 0x3C) + 4) == (arm ? 0xAA64 : 0x8664),
        "osx" => BitConverter.ToUInt32(bytes) == 0xFEEDFACF && BitConverter.ToInt32(bytes, 4) == (arm ? 0x0100000C : 0x01000007),
        _ => bytes is [0x7F, (byte)'E', (byte)'L', (byte)'F', ..] && Read16(bytes, 18) == (arm ? 183 : 62),
    };
    if (!right)
    {
        errors.Add($"Wrong format or architecture: {entry.FullName}");
    }
}

static int Read16(byte[] bytes, int offset) => BitConverter.ToUInt16(bytes, offset);
