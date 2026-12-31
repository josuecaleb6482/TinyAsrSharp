using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using TinyAsrSharp;
using TinyAsrSharp.Internal;

namespace Microsoft.Extensions.DependencyInjection;

/// <summary>Registers TinyASR in a service collection.</summary>
public static class TinyAsrServiceCollectionExtensions
{
    /// <summary>
    /// Registers <see cref="ITinyAsrEngine"/> as a singleton that takes its settings from
    /// <c>IOptions&lt;TinyAsrOptions&gt;</c>. Use it when the options are bound to configuration.
    /// </summary>
    /// <remarks>
    /// The models are loaded, on the calling thread, the first time that the engine is resolved. Resolve it at startup to
    /// find configuration errors early and to keep the first request fast.
    /// </remarks>
    /// <param name="services">The service collection.</param>
    /// <returns>The same service collection.</returns>
    public static IServiceCollection AddTinyAsr(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);
        services.AddOptions<TinyAsrOptions>();
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IValidateOptions<TinyAsrOptions>, TinyAsrOptionsValidator>());
        services.TryAddSingleton<ITinyAsrEngine>(static provider =>
            TinyAsrEngine.Load(provider.GetRequiredService<IOptions<TinyAsrOptions>>().Value));
        return services;
    }

    /// <summary>Registers <see cref="ITinyAsrEngine"/> as a singleton with the given settings.</summary>
    /// <remarks><inheritdoc cref="AddTinyAsr(IServiceCollection)" path="/remarks"/></remarks>
    /// <param name="services">The service collection.</param>
    /// <param name="configure">Sets the options.</param>
    /// <returns>The same service collection.</returns>
    public static IServiceCollection AddTinyAsr(this IServiceCollection services, Action<TinyAsrOptions> configure)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configure);
        services.Configure(configure);
        return services.AddTinyAsr();
    }
}
