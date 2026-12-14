using DeltaMapper.Configuration;
using DeltaMapper.Middleware;
using DeltaMapper.Runtime;

namespace DeltaMapper.UnitTests;

/// <summary>A profile whose maps are declared by a callback, so a test states its maps beside its models.</summary>
internal sealed class MapsProfile : Profile
{
    internal MapsProfile(Action<MapsProfile> configure) => configure(this);

    internal IMappingExpression<TSrc, TDst> Add<TSrc, TDst>(MemberList list = MemberList.Destination) => CreateMap<TSrc, TDst>(list);
}

/// <summary>Maps one existing destination from a source through one of the mapper's overloads.</summary>
public delegate TDestination MapOntoExisting<in TSource, TDestination>(IMapper mapper, TSource source, TDestination destination);

/// <summary>Records each pipeline run in static state, so every user must be in the SharedStatics collection.</summary>
internal sealed class CountingMiddleware : IMappingMiddleware
{
    private static readonly List<Type> Runs = [];

    internal static int Calls
    {
        get { lock (Runs) return Runs.Count; }
    }

    internal static IReadOnlyList<Type> Destinations
    {
        get { lock (Runs) return [.. Runs]; }
    }

    internal static void Reset()
    {
        lock (Runs) Runs.Clear();
    }

    public object Map(object source, Type destType, MapperContext ctx, Func<object> next)
    {
        lock (Runs) Runs.Add(destType);
        return next();
    }
}

/// <summary>Builds a configuration or a mapper from the maps a test declares.</summary>
internal static class TestMappers
{
    internal static MapperConfiguration ConfigurationFor(
        Action<MapsProfile> maps, Action<MapperConfigurationBuilder>? builder = null)
        => MapperConfiguration.Create(cfg =>
        {
            builder?.Invoke(cfg);
            cfg.AddProfile(new MapsProfile(maps));
        });

    internal static IMapper MapperFor(Action<MapsProfile> maps) => ConfigurationFor(maps).CreateMapper();

    /// <summary>The compiled map the configuration holds for the pair.</summary>
    internal static CompiledMap MapOf<TSource, TDestination>(MapperConfiguration config)
    {
        config.TryGetMap(typeof(TSource), typeof(TDestination), out var map);
        return map ?? throw new InvalidOperationException($"No map for {typeof(TSource).Name} to {typeof(TDestination).Name}.");
    }

    internal static IMapper CountingMapper(Action<MapsProfile> maps)
        => ConfigurationFor(maps, cfg => cfg.Use<CountingMiddleware>()).CreateMapper();
}
