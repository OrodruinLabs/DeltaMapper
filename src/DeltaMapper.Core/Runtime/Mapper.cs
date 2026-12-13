using System.Collections.Concurrent;
using System.Linq.Expressions;
using DeltaMapper.Diff;
using DeltaMapper.Planning;
using DeltaMapper.Projection;

namespace DeltaMapper.Runtime;

/// <summary>Runtime mapper that executes compiled mapping delegates; created by MapperConfiguration.</summary>
public sealed class Mapper : IMapper
{
    private static readonly object NoRoute = new();
    private readonly MapperConfiguration _config;
    private readonly bool _fastPathEnabled;
    private readonly ConcurrentDictionary<(Type, Type), object> _routes = new();

    internal Mapper(MapperConfiguration config)
    {
        _config = config;
        _fastPathEnabled = !config.HasMiddleware;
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
            return _fastPathEnabled
                ? (TDestination)map.Execute(source, null, SingleRootContext())
                : MapFromSingleRoot<TDestination>(source, srcType);
        }

        if (GeneratedMapRegistry.HasMapping(srcType, dstType))
            return MapFromSingleRoot<TDestination>(source, srcType);

        // Then try smart collection detection
        if (TryMapCollection<TDestination>(source, out var collectionResult))
            return collectionResult;

        return MapFromSingleRoot<TDestination>(source, srcType);
    }

    private TDestination MapFromSingleRoot<TDestination>(object source, Type sourceType)
        => (TDestination)_config.Execute(source, sourceType, typeof(TDestination), SingleRootContext());

    /// <inheritdoc />
    public TDestination Map<TSource, TDestination>(TSource source)
    {
        ArgumentNullException.ThrowIfNull(source);

        // Fast path: one lookup returns the route cached on the first call.
        if (_fastPathEnabled)
        {
            var key = (typeof(TSource), typeof(TDestination));
            if (!_routes.TryGetValue(key, out var cached))
            {
                cached = ResolveRoute<TSource, TDestination>();
                _routes[key] = cached;
            }

            if (cached is CompiledMap map)
                return (TDestination)map.Execute(source, null, SingleRootContext());
            if (cached is Func<TSource, TDestination> factory)
                return factory(source);
        }

        return (TDestination)_config.Execute(source, typeof(TSource), typeof(TDestination), SingleRootContext());
    }

    /// <summary>The pair's compiled map, else its generated factory, else <see cref="NoRoute"/>.</summary>
    /// <remarks>A runtime map beats a generated factory, so <c>BeforeMap</c> and <c>AfterMap</c> apply.</remarks>
    private object ResolveRoute<TSource, TDestination>()
    {
        if (_config.TryGetMap(typeof(TSource), typeof(TDestination), out var map))
            return map;
        if (GeneratedMapRegistry.TryGetFactory<TSource, TDestination>(out var factory) && factory is not null)
            return factory;
        return NoRoute;
    }

    /// <inheritdoc />
    public TDestination Map<TSource, TDestination>(TSource source, TDestination destination)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(destination);
        return (TDestination)_config.Execute(source, typeof(TSource), typeof(TDestination), TrackingAllContext(), destination);
    }

    /// <inheritdoc />
    public List<TDestination> Map<TSource, TDestination>(IEnumerable<TSource> source)
    {
        ArgumentNullException.ThrowIfNull(source);
        var ctx = TrackingAllContext();
        var sourceList = source as ICollection<TSource> ?? source.ToList();
        var result = new List<TDestination>(sourceList.Count);
        foreach (var item in sourceList)
        {
            if (item is null)
                throw new ArgumentNullException(nameof(source), "Source enumerable contains a null element.");
            result.Add((TDestination)_config.Execute(item, typeof(TSource), typeof(TDestination), ctx));
        }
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

        return _config.Execute(source, sourceType, destinationType, SingleRootContext());
    }

    /// <inheritdoc />
    public object Map(object source, object destination)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(destination);
        return _config.Execute(source, source.GetType(), destination.GetType(), TrackingAllContext(), destination);
    }

    /// <inheritdoc />
    public TDestination Map<TDestination>(object source, TDestination destination)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(destination);
        return (TDestination)_config.Execute(source, source.GetType(), typeof(TDestination), TrackingAllContext(), destination);
    }

    /// <inheritdoc />
    public MappingDiff<TDestination> Patch<TSource, TDestination>(TSource source, TDestination destination)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(destination);

        var props = TypeInspection.MatchableProperties(typeof(TDestination));

        var before = new Dictionary<string, object?>(props.Length);
        foreach (var prop in props)
            before[prop.Name] = prop.GetValue(destination);

        // Constructor-built types come back as a new instance; the diff compares the destination with it.
        var result = Map<TSource, TDestination>(source, destination);
        ArgumentNullException.ThrowIfNull(result);

        var after = new Dictionary<string, object?>(props.Length);
        foreach (var prop in props)
            after[prop.Name] = prop.GetValue(result);

        var changes = DiffEngine.Compare(before, after, destination, result);
        return new MappingDiff<TDestination> { Result = result, Changes = changes };
    }

    /// <summary>A context for one root map; a middleware may call <c>next</c> twice, so it records every map.</summary>
    private MapperContext SingleRootContext() => new(_config) { TracksAll = _config.HasMiddleware };

    /// <summary>A context that records every map, for many roots or an existing destination.</summary>
    private MapperContext TrackingAllContext() => new(_config) { TracksAll = true };

    private bool TryMapCollection<TDestination>(object source, out TDestination result)
    {
        result = default!;
        var dstType = typeof(TDestination);

        // Skip string (implements IEnumerable<char>) — both source and destination
        if (dstType == typeof(string) || source is string)
            return false;

        var dstElementType = GetEnumerableElementType(dstType);
        if (dstElementType == null)
            return false;

        var srcElementType = GetEnumerableElementType(source.GetType());
        if (srcElementType == null)
            return false;

        if (srcElementType == dstElementType)
            return false;

        if (!_config.HasMap(srcElementType, dstElementType)
            && !GeneratedMapRegistry.HasMapping(srcElementType, dstElementType))
            return false;

        // Only support collection types we can actually build
        if (!CanBuildCollectionType(dstType, dstElementType))
            return false;

        var ctx = TrackingAllContext();
        var items = new List<object>();
        foreach (var item in (System.Collections.IEnumerable)source)
        {
            if (item is null)
                throw new ArgumentNullException(nameof(source), "Source enumerable contains a null element.");
            items.Add(_config.Execute(item, srcElementType, dstElementType, ctx));
        }

        result = (TDestination)BuildCollection(dstType, dstElementType, items);
        return true;
    }

    private static bool CanBuildCollectionType(Type dstType, Type elementType)
    {
        // Single-dimensional arrays only
        if (dstType.IsArray && dstType.GetArrayRank() == 1)
            return true;

        // Check List<T> is assignable to the destination: List<T>, IEnumerable<T>, IList<T> and so on.
        var listType = typeof(List<>).MakeGenericType(elementType);
        if (dstType.IsAssignableFrom(listType))
            return true;

        return false;
    }

    private static Type? GetEnumerableElementType(Type type)
    {
        if (type.IsArray)
            return type.GetElementType();

        if (type.IsGenericType && type.GetGenericTypeDefinition() == typeof(IEnumerable<>))
            return type.GetGenericArguments()[0];

        var enumerableInterface = type.GetInterfaces()
            .FirstOrDefault(i => i.IsGenericType && i.GetGenericTypeDefinition() == typeof(IEnumerable<>));
        return enumerableInterface?.GetGenericArguments()[0];
    }

    private static object BuildCollection(Type dstType, Type elementType, List<object> items)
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
    public IQueryable<TDestination> ProjectTo<TDestination>(IQueryable source)
    {
        ArgumentNullException.ThrowIfNull(source);
        return (IQueryable<TDestination>)ProjectTo(source, typeof(TDestination));
    }

    /// <inheritdoc />
    public IQueryable ProjectTo(IQueryable source, Type destinationType)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(destinationType);
        return QueryableProjection.Select(source, _config.GetProjection(source.ElementType, destinationType));
    }

    /// <inheritdoc />
    public Expression<Func<TSource, TDestination>> GetProjection<TSource, TDestination>()
        => _config.GetProjection<TSource, TDestination>();

    /// <inheritdoc />
    public LambdaExpression GetProjection(Type sourceType, Type destinationType)
        => _config.GetProjection(sourceType, destinationType);
}
