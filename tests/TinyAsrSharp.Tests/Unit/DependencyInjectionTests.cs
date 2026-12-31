using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace TinyAsrSharp.Tests.Unit;

public class DependencyInjectionTests
{
    [Fact]
    public void Engine_is_one_singleton_even_if_registered_twice()
    {
        var services = new ServiceCollection().AddTinyAsr(o => o.ModelPath = "a").AddTinyAsr(o => o.VadModelPath = "b");
        var engine = Assert.Single(services, d => d.ServiceType == typeof(ITinyAsrEngine));
        Assert.Equal(ServiceLifetime.Singleton, engine.Lifetime);
        using var provider = services.BuildServiceProvider();
        var options = provider.GetRequiredService<IOptions<TinyAsrOptions>>().Value;
        Assert.Equal(("a", "b"), (options.ModelPath, options.VadModelPath));
    }

    [Fact]
    public void Engine_of_the_application_is_respected()
    {
        using var mine = new TinyAsrEngine(new FakeBackend(), null);
        using var provider = new ServiceCollection().AddSingleton<ITinyAsrEngine>(mine).AddTinyAsr().BuildServiceProvider();
        Assert.Same(mine, provider.GetRequiredService<ITinyAsrEngine>());
    }

    [Fact]
    public void Missing_paths_are_reported_together()
    {
        using var provider = new ServiceCollection().AddTinyAsr().BuildServiceProvider();
        var error = Assert.Throws<OptionsValidationException>(() => provider.GetRequiredService<ITinyAsrEngine>());
        Assert.Equal(2, error.Failures.Count());
    }
}
