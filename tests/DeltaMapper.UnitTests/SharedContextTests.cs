using DeltaMapper.Runtime;
using FluentAssertions;
using Xunit;
using static DeltaMapper.UnitTests.TestMappers;

namespace DeltaMapper.UnitTests;

[Collection(TestCollections.SharedStatics)]
public class SharedContextTests
{
    private const string Name = "Ada";
    private const string Renamed = "Grace";
    private const int ParallelMaps = 2_000;

    [Fact]
    public void Map_SameChildReachedByTwoSeparateCalls_GivesEachCallItsOwnInstance()
    {
        var mapper = MapperFor(p => { p.Add<Leaf, LeafDto>(); p.Add<Holder, HolderDto>(); });
        var leaf = new Leaf { Name = Name };

        var first = mapper.Map<Holder, HolderDto>(new Holder { Only = leaf });
        leaf.Name = Renamed;
        var second = mapper.Map<Holder, HolderDto>(new Holder { Only = leaf });

        first.Only!.Name.Should().Be(Name);
        second.Only!.Name.Should().Be(Renamed);
        second.Only.Should().NotBeSameAs(first.Only);
    }

    [Fact]
    public void Map_SameChildReachedTwiceInOneCall_GivesOneInstance()
    {
        var mapper = MapperFor(p => { p.Add<Leaf, LeafDto>(); p.Add<TwoMemberHolder, TwoMemberHolderDto>(); });
        var leaf = new Leaf { Name = Name };

        var result = mapper.Map<TwoMemberHolder, TwoMemberHolderDto>(new TwoMemberHolder { First = leaf, Second = leaf });

        result.Second.Should().BeSameAs(result.First);
    }

    [Fact]
    public void Map_ChildPairServedOnlyByGeneratedRegistry_MapsOnAContextThatRecordsIt()
    {
        GeneratedMapRegistry.Register<Served, ServedDto>((s, d) => d.Name = s.Name);
        var mapper = MapperFor(p => p.Add<ServedOwner, ServedOwnerDto>());

        var result = mapper.Map<ServedOwner, ServedOwnerDto>(new ServedOwner { Served = new Served { Name = Name } });

        result.Served.Name.Should().Be(Name);
    }

    [Fact]
    public void Map_FlatPairFromManyThreads_GivesEveryCallItsOwnCorrectResult()
    {
        var mapper = MapperFor(p => p.Add<Leaf, LeafDto>());

        var results = new LeafDto[ParallelMaps];
        Parallel.For(0, ParallelMaps, i => results[i] = mapper.Map<Leaf, LeafDto>(new Leaf { Name = Name + i }));

        results.Select((result, i) => result.Name == Name + i).Should().AllSatisfy(correct => correct.Should().BeTrue());
        results.Should().OnlyHaveUniqueItems();
    }

    [Fact]
    public void Map_NestedPairFromManyThreadsOverOneChild_GivesEveryCallItsOwnChildInstance()
    {
        var mapper = MapperFor(p => { p.Add<Leaf, LeafDto>(); p.Add<Holder, HolderDto>(); });
        var leaf = new Leaf { Name = Name };

        var results = new HolderDto[ParallelMaps];
        Parallel.For(0, ParallelMaps, i => results[i] = mapper.Map<Holder, HolderDto>(new Holder { Only = leaf }));

        results.Select(result => result.Only!.Name).Should().AllBeEquivalentTo(Name);
        results.Select(result => result.Only).Should().OnlyHaveUniqueItems();
    }

    [Fact]
    public void ForCompiledMap_MapThatKeepsNoState_GivesTheSharedReadOnlyContext()
    {
        var config = ConfigurationFor(p => p.Add<Leaf, LeafDto>());

        var context = MapperContext.ForCompiledMap(config, MapOf<Leaf, LeafDto>(config));

        context.Should().BeSameAs(config.ReadOnlyContext);
    }

    [Fact]
    public void ForCompiledMap_MapThatKeepsState_GivesEachCallItsOwnContext()
    {
        var config = ConfigurationFor(p => { p.Add<Leaf, LeafDto>(); p.Add<TwoMemberHolder, TwoMemberHolderDto>(); });
        var map = MapOf<TwoMemberHolder, TwoMemberHolderDto>(config);

        var first = MapperContext.ForCompiledMap(config, map);
        var second = MapperContext.ForCompiledMap(config, map);

        first.Should().NotBeSameAs(config.ReadOnlyContext).And.NotBeSameAs(second);
    }

    [Fact]
    public void Register_OnTheSharedReadOnlyContext_ThrowsNamingTheSourceAndDestinationTypes()
    {
        var shared = MapperContext.ReadOnly(new MapperConfiguration());

        var register = () => shared.Register(new Leaf(), typeof(LeafDto), new LeafDto());

        register.Should().Throw<DeltaMapperException>().WithMessage($"*{nameof(Leaf)}*{nameof(LeafDto)}*");
    }

    [Fact]
    public void BeginConstruction_OnTheSharedReadOnlyContext_ThrowsNamingTheSourceAndDestinationTypes()
    {
        var shared = MapperContext.ReadOnly(new MapperConfiguration());

        var begin = () => shared.BeginConstruction(new Leaf(), typeof(LeafDto));

        begin.Should().Throw<DeltaMapperException>().WithMessage($"*{nameof(Leaf)}*{nameof(LeafDto)}*");
    }

    [Fact]
    public void IsProxyMapping_SetOnTheSharedReadOnlyContext_Throws()
    {
        var shared = MapperContext.ReadOnly(new MapperConfiguration());

        var markProxy = () => shared.IsProxyMapping = true;

        markProxy.Should().Throw<DeltaMapperException>();
    }

    private static CompiledMap MapOf<TSource, TDestination>(MapperConfiguration config)
    {
        config.TryGetMap(typeof(TSource), typeof(TDestination), out var map);
        return map ?? throw new InvalidOperationException($"No map for {typeof(TSource).Name} to {typeof(TDestination).Name}.");
    }

    private sealed class Leaf { public string Name { get; set; } = ""; }

    private sealed class LeafDto { public string Name { get; set; } = ""; }

    private sealed class Holder { public Leaf? Only { get; set; } }

    private sealed class HolderDto { public LeafDto? Only { get; set; } }

    private sealed class TwoMemberHolder { public Leaf? First { get; set; } public Leaf? Second { get; set; } }

    private sealed class TwoMemberHolderDto { public LeafDto? First { get; set; } public LeafDto? Second { get; set; } }

    private sealed class Served { public string Name { get; set; } = ""; }

    private sealed class ServedDto { public string Name { get; set; } = ""; }

    private sealed class ServedOwner { public Served Served { get; set; } = new(); }

    private sealed class ServedOwnerDto { public ServedDto Served { get; set; } = new(); }
}
