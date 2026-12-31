// Downloads the official TinyASR models that the integration tests and the sample use to models/, and checks their hashes.
//
//   dotnet run eng/download-models.cs
#:property PublishAot=false
#:property DeterministicSourcePaths=false

using System.Runtime.CompilerServices;
using System.Security.Cryptography;

const string Source = "https://raw.githubusercontent.com/dkaraush/tinyasr/c2e03f26442ab2e4b9e14c3919a85eede2f86d84/models/";
var models = new Dictionary<string, string>
{
    ["en-es-it-pt.tzf.gz"] = "7f2dcfcf16abd076769291aff538afa48ae08697c1ec69b90c7b9896f28b2e20",
    ["silero_vad.onnx.gz"] = "4f4fd094f7d05a852d037c5c190c91fd2c0b87047f4f788da63ad7322e7fbc13",
    ["tinylid.bin.gz"] = "3c5a84e8ef21c8245f07a9fe1f3ea2c0bf1366b2a2db7ecc26668d491ecf8e79",
    ["tinypar.tpar.gz"] = "e8b35212b43fd673de7fd86ced813fe44a2b126132a52b1c394d227e04917f4c",
};

var folder = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(ScriptPath())!, "..", "models"));
Directory.CreateDirectory(folder);
using var http = new HttpClient();
foreach (var (name, hash) in models)
{
    var path = Path.Combine(folder, name);
    if (File.Exists(path) && Hash(await File.ReadAllBytesAsync(path)) == hash)
    {
        Console.WriteLine($"{name}: already there");
        continue;
    }

    var bytes = await http.GetByteArrayAsync(new Uri(Source + name));
    if (Hash(bytes) != hash)
    {
        Console.Error.WriteLine($"{name}: the downloaded file is not the expected one");
        return 1;
    }

    await File.WriteAllBytesAsync(path, bytes);
    Console.WriteLine($"{name}: {bytes.Length / 1024.0 / 1024.0:F1} MiB");
}

return 0;

static string Hash(byte[] bytes) => Convert.ToHexStringLower(SHA256.HashData(bytes));

static string ScriptPath([CallerFilePath] string path = "") => path;
