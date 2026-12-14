using System.Collections.Concurrent;
using System.Diagnostics.CodeAnalysis;

namespace DeltaMapper.Runtime;

/// <summary>Thread-safe registry of source-generated delegates, filled by generated module initializers.</summary>
/// <remarks>Mapper and MapperConfiguration use it only for pairs with no compiled map.</remarks>
public static class GeneratedMapRegistry
{
    private static readonly ConcurrentDictionary<(Type, Type), Delegate> _registry = new();

    // Boxed Action<object,object> wrappers keyed the same way — avoids DynamicInvoke at call time.
    private static readonly ConcurrentDictionary<(Type, Type), Action<object, object>> _boxedRegistry = new();

    // Factories create AND map in one call: Mapper.Map<S, D> uses the typed one, MapperConfiguration the boxed one.
    private static readonly ConcurrentDictionary<(Type, Type), RegisteredFactory> _factoryRegistry = new();

    private static int _writeGeneration;

    /// <summary>Counts the writes to the registry, so a cached lookup of it can tell it went stale.</summary>
    /// <remarks>One counter serves every pair, as any write can change which map an interface member picks.</remarks>
    internal static int WriteGeneration => Volatile.Read(ref _writeGeneration);

    private readonly record struct RegisteredFactory(Delegate Typed, Func<object, object> Boxed);

    /// <summary>Registers a source-generated mapping delegate for the given type pair.</summary>
    public static void Register<TSource, TDestination>(Action<TSource, TDestination> mapAction)
    {
        ArgumentNullException.ThrowIfNull(mapAction);

        var key = (typeof(TSource), typeof(TDestination));
        _registry[key] = mapAction;
        _boxedRegistry[key] = (src, dst) => mapAction((TSource)src, (TDestination)dst);
        Interlocked.Increment(ref _writeGeneration);
    }

    /// <summary>Attempts to retrieve a registered mapping delegate for the given type pair.</summary>
    public static bool TryGet<TSource, TDestination>(out Action<TSource, TDestination>? mapAction)
    {
        if (_registry.TryGetValue((typeof(TSource), typeof(TDestination)), out var del))
        {
            mapAction = (Action<TSource, TDestination>)del;
            return true;
        }
        mapAction = null;
        return false;
    }

    /// <summary>Registers a source-generated factory that creates the destination and maps its properties.</summary>
    public static void RegisterFactory<TSource, TDestination>(Func<TSource, TDestination> factory)
    {
        ArgumentNullException.ThrowIfNull(factory);
        _factoryRegistry[(typeof(TSource), typeof(TDestination))] =
            new RegisteredFactory(factory, src => factory((TSource)src)!);
        Interlocked.Increment(ref _writeGeneration);
    }

    /// <summary>Attempts to retrieve a registered factory delegate for the given type pair.</summary>
    public static bool TryGetFactory<TSource, TDestination>(out Func<TSource, TDestination>? factory)
    {
        if (_factoryRegistry.TryGetValue((typeof(TSource), typeof(TDestination)), out var registered))
        {
            factory = (Func<TSource, TDestination>)registered.Typed;
            return true;
        }
        factory = null;
        return false;
    }

    /// <summary>Non-generic overload for runtime lookups; returns a boxed wrapper to avoid DynamicInvoke.</summary>
    public static bool TryGet(Type sourceType, Type destType, out Action<object, object>? mapAction)
    {
        ArgumentNullException.ThrowIfNull(sourceType);
        ArgumentNullException.ThrowIfNull(destType);

        return _boxedRegistry.TryGetValue((sourceType, destType), out mapAction);
    }

    /// <summary>Looks up the registered factory as a boxed wrapper, for run-time types.</summary>
    internal static bool TryGetFactory(
        Type sourceType, Type destType, [NotNullWhen(true)] out Func<object, object>? factory)
    {
        ArgumentNullException.ThrowIfNull(sourceType);
        ArgumentNullException.ThrowIfNull(destType);

        if (_factoryRegistry.TryGetValue((sourceType, destType), out var registered))
        {
            factory = registered.Boxed;
            return true;
        }
        factory = null;
        return false;
    }

    /// <summary>Checks whether a factory delegate is registered for the given type pair.</summary>
    public static bool HasFactory(Type srcType, Type dstType)
    {
        ArgumentNullException.ThrowIfNull(srcType);
        ArgumentNullException.ThrowIfNull(dstType);
        return _factoryRegistry.ContainsKey((srcType, dstType));
    }

    /// <summary>Checks whether any mapping (action or factory) is registered for the given type pair.</summary>
    public static bool HasMapping(Type srcType, Type dstType)
    {
        ArgumentNullException.ThrowIfNull(srcType);
        ArgumentNullException.ThrowIfNull(dstType);
        var key = (srcType, dstType);
        return _factoryRegistry.ContainsKey(key) || _boxedRegistry.ContainsKey(key);
    }

    /// <summary>Removes all registered delegates. Intended for test isolation only.</summary>
    internal static void Clear()
    {
        _registry.Clear();
        _boxedRegistry.Clear();
        _factoryRegistry.Clear();
        Interlocked.Increment(ref _writeGeneration);
    }
}
