// Checks the content of the package before it is published.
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
var packages = Directory.GetFiles(args[0], "TinyAsrSharp.*.nupkg");
if (packages.Length != 1)
{
    Console.Error.WriteLine($"There must be one package in '{args[0]}', but there are {packages.Length}.");
    return 1;
}

var expected = new List<string> { "TinyAsrSharp.nuspec", "README.md", "LICENSE", "THIRD-PARTY-NOTICES.md", "icon.png" };
expected.AddRange(frameworks.SelectMany(f => new[] { $"lib/{f}/TinyAsrSharp.dll", $"lib/{f}/TinyAsrSharp.xml" }));
expected.AddRange(rids.Select(r => $"runtimes/{r}/native/" + r.Split('-')[0] switch
{
    "win" => "tinyasrsharp_native.dll",
    "osx" => "libtinyasrsharp_native.dylib",
    _ => "libtinyasrsharp_native.so",
}));
using (var package = ZipFile.OpenRead(packages[0]))
{
    CheckFiles(package, expected);
    CheckMetadata(package);
    foreach (var entry in package.Entries.Where(e => e.FullName.StartsWith("runtimes/", StringComparison.Ordinal)))
    {
        CheckArchitecture(entry);
    }
}

var symbols = Path.ChangeExtension(packages[0], ".snupkg");
if (File.Exists(symbols))
{
    using var package = ZipFile.OpenRead(symbols);
    CheckFiles(package, ["TinyAsrSharp.nuspec", .. frameworks.Select(f => $"lib/{f}/TinyAsrSharp.pdb")]);
}
else
{
    errors.Add("There is no symbol package.");
}

errors.ForEach(Console.Error.WriteLine);
Console.WriteLine(errors.Count == 0 ? $"{Path.GetFileName(packages[0])}: valid" : $"{errors.Count} errors");
return errors.Count == 0 ? 0 : 1;

void CheckFiles(ZipArchive package, IEnumerable<string> files)
{
    // the parts that every package has, besides its files
    var found = package.Entries.Select(e => e.FullName)
        .Where(n => n != "[Content_Types].xml" && !n.StartsWith("_rels/", StringComparison.Ordinal) && !n.StartsWith("package/", StringComparison.Ordinal))
        .ToHashSet();
    errors.AddRange(files.Where(f => !found.Remove(f)).Select(f => $"Missing: {f}"));
    errors.AddRange(found.Select(f => $"Unexpected: {f}"));
}

void CheckMetadata(ZipArchive package)
{
    using var stream = package.GetEntry("TinyAsrSharp.nuspec")!.Open();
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
