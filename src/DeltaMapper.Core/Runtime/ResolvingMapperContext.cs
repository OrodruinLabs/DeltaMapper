using Microsoft.Extensions.DependencyInjection;

namespace DeltaMapper.Runtime;

/// <summary>The context of a call whose maps use resolvers; it holds the call's provider and instances.</summary>
internal sealed class ResolvingMapperContext(MapperConfiguration config, IServiceProvider services) : MapperContext(config)
{
    private object?[]? _instances;

    /// <summary>The call's instance of the resolver in <paramref name="slot"/>, taken from the provider once.</summary>
    internal TResolver Instance<TResolver>(int slot) where TResolver : class
    {
        _instances ??= new object?[Config.Resolvers.Count];
        return (TResolver)(_instances[slot] ??= services.GetRequiredService<TResolver>());
    }
}
