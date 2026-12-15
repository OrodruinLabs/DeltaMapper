using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;
using DeltaMapper.Planning;

namespace DeltaMapper.Runtime;

/// <summary>Per-call mapping state, including circular reference detection; created for each top-level Map.</summary>
public class MapperContext
{
    internal MapperConfiguration Config { get; }
    private Dictionary<(object, Type), object>? _visited;
    private HashSet<(object, Type)>? _constructing;
    private bool _isProxyMapping;

    internal MapperContext(MapperConfiguration config) => Config = config;

    /// <summary>A context for one root map; a middleware may call <c>next</c> twice, so it records every map.</summary>
    /// <remarks>The provider is null when the mapper keeps none; only a context with one builds resolvers.</remarks>
    internal static MapperContext ForSingleRoot(MapperConfiguration config, IServiceProvider? services)
        => Fresh(config, services, config.HasMiddleware);

    /// <summary>The context a configuration shares between calls of maps that keep no state in it.</summary>
    internal static MapperContext ReadOnly(MapperConfiguration config) => new(config) { IsReadOnly = true };

    /// <summary>The context for one root map: the shared one when <paramref name="map"/> keeps no state.</summary>
    internal static MapperContext ForCompiledMap(MapperConfiguration config, CompiledMap map, IServiceProvider? services)
        => SharedUnlessStateful(config, map, services, ForSingleRoot);

    /// <summary>A context that records every map, for many roots or an existing destination.</summary>
    internal static MapperContext TrackingAll(MapperConfiguration config, IServiceProvider? services)
        => Fresh(config, services, tracksAll: true);

    /// <summary>The context for a map onto an existing destination: the shared one for a stateless map.</summary>
    /// <remarks>A stateful map keeps recording every map, as mapping onto an existing destination always has.</remarks>
    internal static MapperContext ForExistingDestination(MapperConfiguration config, CompiledMap map, IServiceProvider? services)
        => SharedUnlessStateful(config, map, services, TrackingAll);

    /// <summary>A context of its own: one that holds the provider only when the mapper keeps one.</summary>
    private static MapperContext Fresh(MapperConfiguration config, IServiceProvider? services, bool tracksAll)
        => services is null
            ? new MapperContext(config) { TracksAll = tracksAll }
            : new ResolvingMapperContext(config, services) { TracksAll = tracksAll };

    /// <summary>The shared context for a stateless map, else a fresh one; valid only with no middleware.</summary>
    private static MapperContext SharedUnlessStateful(
        MapperConfiguration config,
        CompiledMap map,
        IServiceProvider? services,
        Func<MapperConfiguration, IServiceProvider?, MapperContext> fresh)
        => map.UsesContextState ? fresh(config, services) : config.ReadOnlyContext;

    /// <summary>True for the shared context, which never records a map or marks a construction.</summary>
    private bool IsReadOnly { get; init; }

    /// <summary>True when every map records its destination, as when many roots share the context.</summary>
    internal bool TracksAll { get; init; }

    /// <summary>True when a map with <paramref name="registration"/> records only if the context tracks all.</summary>
    internal static bool RecordsOnlyWhenTrackingAll(IdentityRegistration registration)
        => registration == IdentityRegistration.WhenTrackingAll;

    /// <summary>True when the mapping source is an EF Core proxy, so collection navigations are skipped.</summary>
    internal bool IsProxyMapping
    {
        get => _isProxyMapping;
        set
        {
            if (IsReadOnly)
                throw SharedContextWritten("while marking the source as an EF Core proxy");
            _isProxyMapping = value;
        }
    }

    /// <summary>Retrieves a previously mapped destination, keyed by source identity and destination type.</summary>
    /// <remarks>The destination type is in the key so one source can map to several destination types.</remarks>
    internal bool TryGetMapped(object source, Type destType, [NotNullWhen(true)] out object? mapped)
    {
        if (_visited is null) { mapped = null; return false; }
        return _visited.TryGetValue((source, destType), out mapped);
    }

    /// <summary>The destination already mapped for the source, else what <paramref name="map"/> returns.</summary>
    internal object MapOrReuse(object source, Type destType, object? existingDest, CompiledMap map)
        => TryGetMapped(source, destType, out var mapped) ? mapped : map.Execute(source, existingDest, this);

    /// <summary>Registers a source-to-destination mapping for circular reference detection.</summary>
    internal void Register(object source, Type destType, object dest)
    {
        EnsureWritable(source, destType);
        _visited ??= new Dictionary<(object, Type), object>(SourceTypeKeyComparer.Instance);
        _visited[(source, destType)] = dest;
    }

    /// <summary>The call's instance of the resolver type, built from the provider on first use.</summary>
    /// <remarks>The slot comes from <see cref="ResolverSlots"/>; the instance serves every map of the call.</remarks>
    internal TResolver Resolver<TResolver>(int slot) where TResolver : class
    {
        if (this is ResolvingMapperContext resolving)
            return resolving.Instance<TResolver>(slot);
        throw IsReadOnly
            ? SharedContextWritten($"while resolving {typeof(TResolver).Name}")
            : new DeltaMapperException(
                $"{typeof(TResolver).Name} needs a service provider, and this mapper has none. " +
                "Create the mapper with MapperConfiguration.CreateMapper(IServiceProvider).");
    }

    /// <summary>Marks a source as being built into a constructor type, so a cycle back to it is reported.</summary>
    internal void BeginConstruction(object source, Type destType)
    {
        EnsureWritable(source, destType);
        _constructing ??= new HashSet<(object, Type)>(SourceTypeKeyComparer.Instance);
        if (!_constructing.Add((source, destType)))
            throw new DeltaMapperException(
                $"Circular reference while mapping {source.GetType().Name} to {destType.Name}: " +
                $"{destType.Name} is built through its constructor, and the same source object was reached " +
                $"again while its constructor arguments were being mapped. A constructor cannot receive an " +
                $"object that does not exist yet. Ignore the member that closes the cycle, or map into a type " +
                $"with settable properties, which keeps shared references.");
    }

    private void EnsureWritable(object source, Type destType)
    {
        if (IsReadOnly)
            throw SharedContextWritten($"while mapping {source.GetType().Name} to {destType.Name}");
    }

    private static DeltaMapperException SharedContextWritten(string whileDoing)
        => new($"A map wrote to the context shared by maps that keep no state, {whileDoing}. " +
               "Its plan should have asked for a context of its own; please report this with the two types.");

    /// <summary>Ends <see cref="BeginConstruction"/> for the source object.</summary>
    internal void EndConstruction(object source, Type destType) => _constructing?.Remove((source, destType));

    /// <summary>Equality comparer for (object, Type) keys that uses reference equality for the source object.</summary>
    private sealed class SourceTypeKeyComparer : IEqualityComparer<(object, Type)>
    {
        internal static readonly SourceTypeKeyComparer Instance = new();
        public bool Equals((object, Type) x, (object, Type) y)
            => ReferenceEquals(x.Item1, y.Item1) && x.Item2 == y.Item2;
        public int GetHashCode((object, Type) obj)
            => HashCode.Combine(RuntimeHelpers.GetHashCode(obj.Item1), obj.Item2);
    }
}
