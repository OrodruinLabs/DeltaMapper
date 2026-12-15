namespace DeltaMapper.Runtime;

/// <summary>One configuration's routes for the pairs its mappers map, each resolved on the pair's first call.</summary>
/// <remarks>A runtime map beats a generated factory; the array length follows the process-wide pair index.</remarks>
internal sealed class PairRoutes(MapperConfiguration config)
{
    private const int GrowthFactor = 2;

    private readonly object _growLock = new();
    private PairRoute?[] _routes = [];

    /// <summary>The token a factory route leaves in its pair's static slot for the configuration's mappers.</summary>
    public object SlotOwner { get; } = new();

    public TDestination Execute<TSource, TDestination>(object source, IServiceProvider? services)
    {
        var routes = Volatile.Read(ref _routes);
        var index = PairIndex<TSource, TDestination>.Value;
        var route = (uint)index < (uint)routes.Length ? routes[index] : null;
        route ??= Publish<TSource, TDestination>();

        // A checked cast: an unchecked one gained no measured time, and a mismatched slot now throws.
        return ((PairRoute<TSource, TDestination>)route).Execute(source, services);
    }

    private PairRoute Publish<TSource, TDestination>()
    {
        // Only this method writes a slot, at its own pair's index, and a published array is never written again.
        var index = PairIndex<TSource, TDestination>.Value;
        lock (_growLock)
        {
            var routes = _routes;
            if ((uint)index < (uint)routes.Length && routes[index] is { } published)
                return published;

            var route = Resolve<TSource, TDestination>();
            var length = index < routes.Length ? routes.Length : Math.Max(index + 1, routes.Length * GrowthFactor);
            var grown = new PairRoute?[length];
            routes.CopyTo(grown, 0);
            grown[index] = route;
            Volatile.Write(ref _routes, grown);
            return route;
        }
    }

    private PairRoute<TSource, TDestination> Resolve<TSource, TDestination>()
    {
        if (config.TryGetMap(typeof(TSource), typeof(TDestination), out var map))
            return new CompiledMapRoute<TSource, TDestination>(config, map);
        if (GeneratedMapRegistry.TryGetFactory<TSource, TDestination>(out var factory) && factory is not null)
            return new FactoryRoute<TSource, TDestination>(SlotOwner, factory);
        return new ConfigurationRoute<TSource, TDestination>(config);
    }
}
