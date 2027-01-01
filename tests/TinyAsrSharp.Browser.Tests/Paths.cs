using System.Reflection;

namespace TinyAsrSharp.Browser.Tests;

internal static class Paths
{
    private static readonly string Root = typeof(Paths).Assembly
        .GetCustomAttributes<AssemblyMetadataAttribute>()
        .First(a => a.Key == "RepositoryRoot").Value!;

    public static string App { get; } = Path.Combine(Root, "artifacts", "browser-test-app", "wwwroot");

    public static string Models { get; } = Path.Combine(Root, "models");

    public static string Recordings { get; } = Path.Combine(Root, "tests", "TinyAsrSharp.Tests", "assets");

    /// <summary>Whether the tests can run. TINYASR_REQUIRE_BROWSER makes them fail, instead of being skipped, if they cannot.</summary>
    public static bool Ready { get; } =
        (File.Exists(Path.Combine(App, "index.html")) && File.Exists(Path.Combine(Models, "en-es-it-pt.tzf.gz")))
        || Environment.GetEnvironmentVariable("TINYASR_REQUIRE_BROWSER") == "1";

    public static void Require() =>
        Assert.SkipUnless(Ready, "The test application or the models are not here. See CONTRIBUTING.md.");
}
