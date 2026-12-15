using System.Diagnostics.CodeAnalysis;
using System.Linq.Expressions;
using DeltaMapper.Configuration;
using DeltaMapper.Diff;
using DeltaMapper.Planning;
using DeltaMapper.Projection;

namespace DeltaMapper.Runtime;

/// <summary>Runtime mapper that executes compiled mapping delegates; created by MapperConfiguration.</summary>
public sealed class Mapper : IMapper
{
    private readonly MapperConfiguration _config;
    /// <summary>The provider the call's services come from; kept only when a map uses one.</summary>
    private readonly IServiceProvider? _services;
    private readonly PairRoutes _routes;
    private readonly object _slotOwner;

    internal Mapper(MapperConfiguration config, IServiceProvider? services)
    {
        _config = config;
        _services = config.ServiceSlots.Count > 0 ? services : null;
        _routes = config.Routes;
        _slotOwner = _routes.SlotOwner;
    }

    /// <inheritdoc />
    public TDestination Map<TDestination>(object source)
    {
        ArgumentNullException.ThrowIfNull(source);

        // Try exact map first (e.g., a registered List<S> → List<D> map takes priority)
        var srcType = source.GetType();
        var dstType = typeof(TDestination);
        if (_config.TryGetMap(srcType, dstType, out var map))
        {
            return _config.HasMiddleware
                ? MapFromSingleRoot<TDestination>(source, srcType)
                : (TDestination)map.Execute(source, null, MapperContext.ForCompiledMap(_config, map, _services));
        }

        if (GeneratedMapRegistry.HasMapping(srcType, dstType))
            return MapFromSingleRoot<TDestination>(source, srcType);

        // Then try smart collection detection
        if (TryMapCollectionRoot<TDestination>(source, out var collectionResult))
            return collectionResult;

        return MapFromSingleRoot<TDestination>(source, srcType);
    }

    private TDestination MapFromSingleRoot<TDestination>(object source, Type sourceType)
        => (TDestination)_config.Execute(source, sourceType, typeof(TDestination), MapperContext.ForSingleRoot(_config, _services));

    /// <inheritdoc />
    public TDestination Map<TSource, TDestination>(TSource source)
    {
        if (source is null)
            throw new ArgumentNullException(nameof(source));

        // The pair's static slot holds the factory route of the configuration that last mapped the pair.
        var route = FactorySlot<TSource, TDestination>.Route;
        if (route is not null && route.Owner == _slotOwner)
            return route.Factory(source);

        if (_config.HasMiddleware)
            return (TDestination)_config.Execute(source, typeof(TSource), typeof(TDestination), MapperContext.ForSingleRoot(_config, _services));

        return _routes.Execute<TSource, TDestination>(source, _services);
    }

    /// <inheritdoc />
    public TDestination Map<TSource, TDestination>(TSource source, TDestination destination)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(destination);
        return (TDestination)_config.ExecuteOntoExisting(source, typeof(TSource), typeof(TDestination), destination, _services);
    }

    /// <inheritdoc />
    public List<TDestination> Map<TSource, TDestination>(IEnumerable<TSource> source)
    {
        ArgumentNullException.ThrowIfNull(source);
        var sourceList = source as ICollection<TSource> ?? source.ToList();
        var result = new List<TDestination>(sourceList.Count);
        MapElementsInto(sourceList, _config.SelectMapSource(typeof(TSource), typeof(TDestination)), typeof(TDestination), result);
        return result;
    }

    /// <inheritdoc />
    public object Map(object source, Type sourceType, Type destinationType)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(sourceType);
        ArgumentNullException.ThrowIfNull(destinationType);

        if (!sourceType.IsInstanceOfType(source))
            throw new ArgumentException(
                $"Source object of type '{source.GetType().Name}' is not assignable to sourceType '{sourceType.Name}'.",
                nameof(source));

        return _config.Execute(source, sourceType, destinationType, MapperContext.ForSingleRoot(_config, _services));
    }

    /// <inheritdoc />
    public object Map(object source, object destination)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(destination);
        return _config.ExecuteOntoExisting(source, source.GetType(), destination.GetType(), destination, _services);
    }

    /// <inheritdoc />
    public TDestination Map<TDestination>(object source, TDestination destination)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(destination);
        return (TDestination)_config.ExecuteOntoExisting(source, source.GetType(), typeof(TDestination), destination, _services);
    }

    /// <inheritdoc />
    [RequiresUnreferencedCode(RuntimeMapMessages.Patch)]
    [RequiresDynamicCode(RuntimeMapMessages.Patch)]
    public MappingDiff<TDestination> Patch<TSource, TDestination>(TSource source, TDestination destination)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(destination);

        // A linked pair may fill a derived destination with its derived map, so each side is read as its own type.
        object held = destination;
        var asHeldType = held.GetType() != typeof(TDestination)
                         && _config.DispatchesToDerivedMaps(typeof(TSource), typeof(TDestination));
        var beforeType = ReadAs<TDestination>(held, asHeldType);
        var layout = SnapshotLayout.For(beforeType);
        var before = layout.Read(held);

        // Constructor-built types come back as a new instance unless FillExistingDestinationsInPlace applies.
        var result = Map<TSource, TDestination>(source, destination);
        ArgumentNullException.ThrowIfNull(result);

        var afterType = ReadAs<TDestination>(result, asHeldType);
        var after = (afterType == beforeType ? layout : SnapshotLayout.For(afterType)).Read(result);

        var changes = DiffEngine.Compare(before, after, held, result);
        return new MappingDiff<TDestination> { Result = result, Changes = changes };
    }

    /// <summary>The type a root is read as: its own, or the declared <typeparamref name="TDestination"/>.</summary>
    private static Type ReadAs<TDestination>(object root, bool asHeldType)
        => asHeldType ? root.GetType() : typeof(TDestination);

    /// <summary>Maps a collection root by its declared element pair, with or without runtime maps.</summary>
    /// <remarks>Registered generated types are read with no reflection; reflecting waits for a runtime map.</remarks>
    private bool TryMapCollectionRoot<TDestination>(object source, out TDestination result)
    {
        result = default!;
        if (GeneratedMapRegistry.TryReadCollectionRoot(source, typeof(TDestination), out var sourceElement, out var kit))
        {
            if (!TryChooseElementMap(sourceElement, kit.ElementType, out var selector))
                return false;

            result = MapIntoKit<TDestination>(source, selector, kit);
            return true;
        }

        return _config.HasCompiledMaps && TryMapReflectedCollection(source, out result);
    }

    [UnconditionalSuppressMessage("Trimming", "IL2026", Justification = RuntimeMapMessages.ReachedOnlyForCreateMap)]
    [UnconditionalSuppressMessage("AOT", "IL3050", Justification = RuntimeMapMessages.ReachedOnlyForCreateMap)]
    private bool TryMapReflectedCollection<TDestination>(object source, out TDestination result)
    {
        result = default!;
        var destinationType = typeof(TDestination);
        if (!TypeInspection.IsCollectionMapping(source.GetType(), destinationType, out var sourceElement, out var destinationElement)
            || !TryChooseElementMap(sourceElement, destinationElement, out var selector))
            return false;

        if (GeneratedMapRegistry.TryGetDestinationKit(destinationElement, out var kit))
        {
            result = MapIntoKit<TDestination>(source, selector, kit);
            return true;
        }

        var items = new List<object?>();
        MapElementsInto(source, selector, destinationElement, items);
        result = (TDestination)BuildCollection(destinationType, destinationElement, items);
        return true;
    }

    /// <summary>The declared element pair maps when its types differ and the configuration has a map for it.</summary>
    private bool TryChooseElementMap(Type sourceElement, Type destinationElement, out MapSourceSelector selector)
    {
        selector = default;
        if (sourceElement == destinationElement || !_config.CanMapElements(sourceElement, destinationElement))
            return false;

        selector = _config.SelectMapSource(sourceElement, destinationElement);
        return true;
    }

    private TDestination MapIntoKit<TDestination>(object source, in MapSourceSelector selector, DestinationKit kit)
    {
        var list = kit.NewList(source is System.Collections.ICollection collection ? collection.Count : 0);
        MapElementsInto(source, selector, kit.ElementType, list);
        return (TDestination)(object)(typeof(TDestination).IsArray ? kit.ToArray(list) : list);
    }

    /// <summary>Maps each element with the selected map; a null element needs a Nullable destination element.</summary>
    private void MapElementsInto(object source, in MapSourceSelector selector, Type destinationElement, System.Collections.IList target)
    {
        var context = MapperContext.TrackingAll(_config, _services);
        foreach (var element in (System.Collections.IEnumerable)source)
        {
            target.Add(element is null
                ? EnsureNullElementAllowed(destinationElement, nameof(source))
                : _config.ExecuteElement(element, selector, context));
        }
    }

    /// <summary>A null source element stays null for a Nullable struct element; any other rejects it.</summary>
    private static object? EnsureNullElementAllowed(Type destinationElement, string sourceName)
    {
        if (Nullable.GetUnderlyingType(destinationElement) == null)
            throw new ArgumentNullException(sourceName, "Source enumerable contains a null element.");
        return null;
    }

    [RequiresUnreferencedCode(RuntimeMapMessages.Reflects)]
    [RequiresDynamicCode(RuntimeMapMessages.Reflects)]
    private static object BuildCollection(Type dstType, Type elementType, List<object?> items)
    {
        var listType = typeof(List<>).MakeGenericType(elementType);
        var list = (System.Collections.IList)Activator.CreateInstance(listType, items.Count)!;
        foreach (var item in items)
            list.Add(item);

        if (dstType.IsArray)
        {
            var array = Array.CreateInstance(elementType, items.Count);
            list.CopyTo(array, 0);
            return array;
        }

        return list;
    }

    /// <inheritdoc />
    public IQueryable<TDestination> ProjectTo<TSource, TDestination>(IQueryable<TSource> source)
    {
        ArgumentNullException.ThrowIfNull(source);
        return source.Select(_config.GetProjection<TSource, TDestination>());
    }

    /// <inheritdoc />
    public IQueryable<TDestination> ProjectTo<TSource, TDestination>(
        IQueryable<TSource> source, IReadOnlyDictionary<string, object?> parameters)
    {
        ArgumentNullException.ThrowIfNull(source);
        return source.Select(_config.GetProjection<TSource, TDestination>(parameters));
    }

    /// <inheritdoc />
    public IQueryable<TDestination> ProjectTo<TDestination>(IQueryable source)
    {
        ArgumentNullException.ThrowIfNull(source);
        return (IQueryable<TDestination>)ProjectTo(source, typeof(TDestination));
    }

    /// <inheritdoc />
    public IQueryable<TDestination> ProjectTo<TDestination>(IQueryable source, IReadOnlyDictionary<string, object?> parameters)
    {
        ArgumentNullException.ThrowIfNull(source);
        return (IQueryable<TDestination>)ProjectTo(source, typeof(TDestination), parameters);
    }

    /// <inheritdoc />
    [UnconditionalSuppressMessage("Trimming", "IL2026", Justification = RuntimeMapMessages.ReachedOnlyForCreateMap)]
    [UnconditionalSuppressMessage("AOT", "IL3050", Justification = RuntimeMapMessages.ReachedOnlyForCreateMap)]
    public IQueryable ProjectTo(IQueryable source, Type destinationType)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(destinationType);
        return QueryableProjection.Select(source, _config.GetProjection(source.ElementType, destinationType));
    }

    /// <inheritdoc />
    [UnconditionalSuppressMessage("Trimming", "IL2026", Justification = RuntimeMapMessages.ReachedOnlyForCreateMap)]
    [UnconditionalSuppressMessage("AOT", "IL3050", Justification = RuntimeMapMessages.ReachedOnlyForCreateMap)]
    public IQueryable ProjectTo(IQueryable source, Type destinationType, IReadOnlyDictionary<string, object?> parameters)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(destinationType);
        return QueryableProjection.Select(source, _config.GetProjection(source.ElementType, destinationType, parameters));
    }

    /// <inheritdoc />
    public Expression<Func<TSource, TDestination>> GetProjection<TSource, TDestination>()
        => _config.GetProjection<TSource, TDestination>();

    /// <inheritdoc />
    public Expression<Func<TSource, TDestination>> GetProjection<TSource, TDestination>(IReadOnlyDictionary<string, object?> parameters)
        => _config.GetProjection<TSource, TDestination>(parameters);

    /// <inheritdoc />
    public LambdaExpression GetProjection(Type sourceType, Type destinationType)
        => _config.GetProjection(sourceType, destinationType);

    /// <inheritdoc />
    public LambdaExpression GetProjection(Type sourceType, Type destinationType, IReadOnlyDictionary<string, object?> parameters)
        => _config.GetProjection(sourceType, destinationType, parameters);
}
