namespace TinyAsrSharp.Tests.Integration;

/// <summary>Errors of the native library that need no real model, except where noted.</summary>
public sealed class ModelLoadTests : IDisposable
{
    private readonly DirectoryInfo _folder = Directory.CreateTempSubdirectory("tinyasr-");

    [Fact]
    public void Missing_file_says_which()
    {
        var error = Assert.Throws<TinyAsrModelLoadException>(() => TinyAsrEngine.Load(
            new TinyAsrOptions { ModelPath = "missing.tzf", VadModelPath = Write("vad", 1) }));
        Assert.Equal("missing.tzf", error.ModelPath);
        Assert.IsType<FileNotFoundException>(error.InnerException);
    }

    [Theory]
    [InlineData(new byte[0])]
    [InlineData(new byte[] { 1, 2, 3 })]
    [InlineData(new byte[] { 0x1F, 0x8B, 3, 4 })]
    public void Damaged_model_is_an_error(byte[] content)
    {
        var path = Write("model.tzf", content);
        var error = Assert.Throws<TinyAsrModelLoadException>(() => TinyAsrEngine.Load(
            new TinyAsrOptions { ModelPath = path, VadModelPath = Write("vad.onnx", 1, 2, 3) }));
        Assert.Equal(path, error.ModelPath);
    }

    [Fact]
    public void Damaged_optional_models_say_which()
    {
        ModelFixture.RequireModels();
        var bad = Write("bad", 1, 2, 3);
        foreach (var set in new Action<TinyAsrOptions>[]
        {
            o => o.VadModelPath = bad,
            o => o.ParagraphModelPath = bad,
            o => o.LanguageDetectionModelPath = bad,
        })
        {
            var options = ModelFixture.Options();
            set(options);
            Assert.Equal(bad, Assert.Throws<TinyAsrModelLoadException>(() => TinyAsrEngine.Load(options)).ModelPath);
        }
    }

    public void Dispose() => _folder.Delete(recursive: true);

    private string Write(string name, params byte[] content)
    {
        var path = Path.Combine(_folder.FullName, name);
        File.WriteAllBytes(path, content);
        return path;
    }
}
