using System.Collections.Concurrent;

namespace DeltaMapper.Runtime;

/// <summary>One mapper's routes for the pairs it maps, each resolved on the pair's first call.</summary>
/// <remarks>A runtime map beats a generated factory; a mapper with middleware never calls these routes.</remarks>
internal sealed class PairRoutes(MapperConfiguration config, object slotOwner)
{
    private readonly ConcurrentDictionary<(Type, Type), PairRoute> _routes = new();

    public TDestination Execute<TSource, TDestination>(object source)
    {
        var key = (typeof(TSource), typeof(TDestination));
        if (!_routes.TryGetValue(key, out var route))
        {
            route = Resolve<TSource, TDestination>();
            _routes[key] = route;
        }

        if (route is FactoryRoute<TSource, TDestination> factoryRoute)
            FactorySlot<TSource, TDestination>.Route = factoryRoute;

        return ((PairRoute<TSource, TDestination>)route).Execute(source);
    }

    private PairRoute<TSource, TDestination> Resolve<TSource, TDestination>()
    {
        if (config.TryGetMap(typeof(TSource), typeof(TDestination), out var map))
            return new CompiledMapRoute<TSource, TDestination>(config, map);
        if (GeneratedMapRegistry.TryGetFactory<TSource, TDestination>(out var factory) && factory is not null)
            return new FactoryRoute<TSource, TDestination>(slotOwner, factory);
        return new ConfigurationRoute<TSource, TDestination>(config);
    }
}
