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

/// <summary>Counts pipeline runs in <see cref="Calls"/>, so a test sees how often a map passes through.</summary>
internal sealed class CountingMiddleware : IMappingMiddleware
{
    internal static int Calls;

    public object Map(object source, Type destType, MapperContext ctx, Func<object> next)
    {
        Interlocked.Increment(ref Calls);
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

    internal static IMapper CountingMapper(Action<MapsProfile> maps)
        => ConfigurationFor(maps, cfg => cfg.Use<CountingMiddleware>()).CreateMapper();
}
