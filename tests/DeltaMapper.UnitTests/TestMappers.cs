namespace DeltaMapper.UnitTests;

/// <summary>A profile whose maps are declared by a callback, so a test states its maps beside its models.</summary>
internal sealed class MapsProfile : Profile
{
    internal MapsProfile(Action<MapsProfile> configure) => configure(this);

    internal IMappingExpression<TSrc, TDst> Add<TSrc, TDst>() => CreateMap<TSrc, TDst>();
}

/// <summary>Builds a configuration or a mapper from the maps a test declares.</summary>
internal static class TestMappers
{
    internal static MapperConfiguration ConfigurationFor(Action<MapsProfile> maps)
        => MapperConfiguration.Create(cfg => cfg.AddProfile(new MapsProfile(maps)));

    internal static IMapper MapperFor(Action<MapsProfile> maps) => ConfigurationFor(maps).CreateMapper();
}
