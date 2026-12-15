using System.Collections.Concurrent;
using System.Diagnostics.CodeAnalysis;
using DeltaMapper.Planning;

namespace DeltaMapper.Runtime;

/// <summary>Thread-safe registry of source-generated delegates, filled by generated module initializers.</summary>
/// <remarks>Mapper and MapperConfiguration use it only for pairs with no compiled map.</remarks>
public static class GeneratedMapRegistry
{
    private static readonly ConcurrentDictionary<(Type, Type), Delegate> _registry = new();

    // Boxed Action<object,object> wrappers keyed the same way — avoids DynamicInvoke at call time.
    private static readonly ConcurrentDictionary<(Type, Type), RegisteredAction> _boxedRegistry = new();

    // What the registered destination types let a root collection map build without reflection, by element type.
    private static readonly ConcurrentDictionary<Type, DestinationKit> _destinationKits = new();

    // Tells, by registered source type, whether a collection enumerates that type; no reflection.
    private static readonly ConcurrentDictionary<Type, Func<object, bool>> _sourceEnumerations = new();

    // Factories create AND map in one call: Mapper.Map<S, D> uses the typed one, MapperConfiguration the boxed one.
    private static readonly ConcurrentDictionary<(Type, Type), RegisteredFactory> _factoryRegistry = new();

    private static int _writeGeneration;

    /// <summary>Counts the writes to the registry, so a cached lookup of it can tell it went stale.</summary>
    /// <remarks>One counter serves every pair, as any write can change which map an interface member picks.</remarks>
    internal static int WriteGeneration => Volatile.Read(ref _writeGeneration);

    private readonly record struct RegisteredAction(Action<object, object> Map, Func<object> CreateDestination);

    private readonly record struct RegisteredFactory(Delegate Typed, Func<object, object> Boxed, Func<bool> FillsOnlyByInitializer);

    /// <summary>Whether only an initializer fills the destination type, computed once per destination type.</summary>
    private static class InitializerOnly<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties)] TDestination>
    {
        internal static readonly bool Value = TypeInspection.IsFilledOnlyByInitializer(typeof(TDestination));
    }

    /// <summary>Registers a source-generated mapping delegate for the given type pair.</summary>
    /// <remarks>The destination's public parameterless constructor is kept for a map onto a new instance.</remarks>
    public static void Register<TSource, [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicParameterlessConstructor)] TDestination>(
        Action<TSource, TDestination> mapAction)
    {
        ArgumentNullException.ThrowIfNull(mapAction);

        var key = (typeof(TSource), typeof(TDestination));
        _registry[key] = mapAction;
        _boxedRegistry[key] = new RegisteredAction(
            (src, dst) => mapAction((TSource)src, (TDestination)dst),
            static () => (object?)Activator.CreateInstance<TDestination>()
                ?? throw new InvalidOperationException($"Cannot create an instance of '{typeof(TDestination).FullName}'."));
        NoteCollectionElements<TSource, TDestination>();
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
    /// <remarks>The destination's public properties are kept, to tell whether only an initializer fills it.</remarks>
    public static void RegisterFactory<TSource, [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties)] TDestination>(
        Func<TSource, TDestination> factory)
    {
        ArgumentNullException.ThrowIfNull(factory);
        _factoryRegistry[(typeof(TSource), typeof(TDestination))] = new RegisteredFactory(
            factory, src => factory((TSource)src)!, static () => InitializerOnly<TDestination>.Value);
        NoteCollectionElements<TSource, TDestination>();
        Interlocked.Increment(ref _writeGeneration);
    }

    /// <summary>Records the destination as a collection element and the source as an enumerated one.</summary>
    private static void NoteCollectionElements<TSource, TDestination>()
    {
        _destinationKits.TryAdd(typeof(TDestination), new DestinationKit<TDestination>());
        _sourceEnumerations.TryAdd(typeof(TSource), static collection => collection is IEnumerable<TSource>);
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

        if (_boxedRegistry.TryGetValue((sourceType, destType), out var registered))
        {
            mapAction = registered.Map;
            return true;
        }
        mapAction = null;
        return false;
    }

    /// <summary>Looks up the registered action with a way to create its destination, for run-time types.</summary>
    internal static bool TryGetAction(
        Type sourceType, Type destType, [NotNullWhen(true)] out Action<object, object>? mapAction, [NotNullWhen(true)] out Func<object>? createDestination)
    {
        if (_boxedRegistry.TryGetValue((sourceType, destType), out var registered))
        {
            mapAction = registered.Map;
            createDestination = registered.CreateDestination;
            return true;
        }
        mapAction = null;
        createDestination = null;
        return false;
    }

    /// <summary>True when only an object initializer fills the pair's destination.</summary>
    internal static bool FillsOnlyByInitializer(Type sourceType, Type destType)
        => _factoryRegistry.TryGetValue((sourceType, destType), out var registered) && registered.FillsOnlyByInitializer();

    /// <summary>The kit that builds a collection of a registered destination element, if there is one.</summary>
    internal static bool TryGetDestinationKit(Type element, [NotNullWhen(true)] out DestinationKit? kit)
        => _destinationKits.TryGetValue(element, out kit);

    /// <summary>Reads a collection root's declared element types from registered types, with no reflection.</summary>
    /// <remarks>The source must enumerate its element type and the destination must fit a list of its kit.</remarks>
    internal static bool TryReadCollectionRoot(
        object source, Type collectionType, [NotNullWhen(true)] out Type? sourceElement, [NotNullWhen(true)] out DestinationKit? kit)
    {
        kit = null;
        sourceElement = CollectionShape.DeclaredElement(source.GetType());
        return sourceElement is not null
               && _sourceEnumerations.TryGetValue(sourceElement, out var enumerates) && enumerates(source)
               && CollectionShape.DeclaredElement(collectionType) is { } destinationElement
               && _destinationKits.TryGetValue(destinationElement, out kit)
               && CollectionShape.Fits(collectionType, kit.ListType);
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
        _destinationKits.Clear();
        _sourceEnumerations.Clear();
        Interlocked.Increment(ref _writeGeneration);
    }
}
