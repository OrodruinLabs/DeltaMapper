using Microsoft.Extensions.DependencyInjection;

namespace DeltaMapper.Runtime;

/// <summary>The context of a call whose maps use services; it holds the call's provider and instances.</summary>
internal sealed class ResolvingMapperContext(MapperConfiguration config, IServiceProvider services) : MapperContext(config)
{
    private object?[]? _instances;

    /// <summary>The call's instance of the service in <paramref name="slot"/>, taken from the provider once.</summary>
    internal TService Instance<TService>(int slot) where TService : class
    {
        _instances ??= new object?[Config.ServiceSlots.Count];
        return (TService)(_instances[slot] ??= services.GetRequiredService<TService>());
    }
}
