using System.Reflection;

namespace TinyAsrSharp.Tests.Integration;

/// <summary>The real engine with the official models. Without the models, the tests that need them are skipped.</summary>
public sealed class ModelFixture : IDisposable
{
    private readonly Lazy<TinyAsrEngine> _engine = new(() => TinyAsrEngine.Load(Options()));

    public TinyAsrEngine Engine
    {
        get
        {
            RequireModels();
            return _engine.Value;
        }
    }

    private static string Folder => typeof(ModelFixture).Assembly
        .GetCustomAttributes<AssemblyMetadataAttribute>()
        .First(a => a.Key == "ModelsDirectory").Value!;

    public static string Model(string name) => Path.Combine(Folder, name);

    public static string Asset(string name) => Path.Combine(AppContext.BaseDirectory, "assets", name);

    public static TinyAsrOptions Options() => new()
    {
        ModelPath = Model("en-es-it-pt.tzf.gz"),
        VadModelPath = Model("silero_vad.onnx.gz"),
        LanguageDetectionModelPath = Model("tinylid.bin.gz"),
        ParagraphModelPath = Model("tinypar.tpar.gz"),
        ThreadCount = 2,
    };

    /// <summary>Skips the test if there are no models, except where TINYASR_REQUIRE_MODELS says that there must be.</summary>
    public static void RequireModels() =>
        Assert.SkipUnless(
            File.Exists(Options().ModelPath) || Environment.GetEnvironmentVariable("TINYASR_REQUIRE_MODELS") == "1",
            "The models are not here. Run: dotnet run eng/download-models.cs");

    public void Dispose()
    {
        if (_engine.IsValueCreated)
        {
            _engine.Value.Dispose();
        }
    }
}
