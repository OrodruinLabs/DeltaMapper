using System.Diagnostics.CodeAnalysis;
using DeltaMapper.Projection;
using Microsoft.Extensions.DependencyInjection;

namespace DeltaMapper.Runtime;

/// <summary>The context of a call whose maps use services or per-call values; it holds what the call brought.</summary>
/// <remarks>A call with only values has no provider; a call with only a provider has no values.</remarks>
internal sealed class ResolvingMapperContext(
    MapperConfiguration config, IServiceProvider? services, IReadOnlyDictionary<string, object?>? parameters)
    : MapperContext(config)
{
    private const string Owner = "The call";

    private object?[]? _instances;

    /// <summary>The call's instance of the service in <paramref name="slot"/>, taken from the provider once.</summary>
    internal TService Instance<TService>(int slot) where TService : class
    {
        if (services is null)
            throw NoServiceProvider(typeof(TService));

        _instances ??= new object?[Config.ServiceSlots.Count];
        return (TService)(_instances[slot] ??= services.GetRequiredService<TService>());
    }

    /// <summary>The call's value for the parameter, checked against the type the lambda reads it as.</summary>
    /// <remarks>A missing or mistyped value throws an error that names the parameter and never the value.</remarks>
    [return: MaybeNull]
    internal T ValueOf<T>(string name)
    {
        if (parameters is null)
            throw ProjectionParameter.WithoutValue(name);
        if (!parameters.TryGetValue(name, out var value))
            throw ProjectionParameterValue.Missing(Owner, name, typeof(T));
        if (!ProjectionParameterValue.Fits<T>(value))
            throw ProjectionParameterValue.Mistyped(Owner, name, typeof(T), value);
        return value is T typed ? typed : default;
    }
}
