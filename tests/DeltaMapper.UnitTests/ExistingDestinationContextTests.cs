using DeltaMapper.Runtime;
using FluentAssertions;
using Xunit;
using static DeltaMapper.UnitTests.TestMappers;

namespace DeltaMapper.UnitTests;

[Collection(TestCollections.SharedStatics)]
public class ExistingDestinationContextTests
{
    private const string Name = "Ada";
    private const string Renamed = "Grace";

    public static TheoryData<string, MapOntoExisting<Item, ItemDto>> LeafOverloads => new()
    {
        { "Map<TSource, TDestination>(source, destination)", (m, s, d) => m.Map<Item, ItemDto>(s, d) },
        { "Map<TDestination>(object, destination)", (m, s, d) => m.Map<ItemDto>((object)s, d) },
        { "Map(object, object)", (m, s, d) => (ItemDto)m.Map((object)s, (object)d) },
    };

    public static TheoryData<string, MapOntoExisting<Crate, CrateDto>> HolderOverloads => new()
    {
        { "Map<TSource, TDestination>(source, destination)", (m, s, d) => m.Map<Crate, CrateDto>(s, d) },
        { "Map<TDestination>(object, destination)", (m, s, d) => m.Map<CrateDto>((object)s, d) },
        { "Map(object, object)", (m, s, d) => (CrateDto)m.Map((object)s, (object)d) },
    };

    public static TheoryData<string, MapOntoExisting<Link, LinkDto>> LinkOverloads => new()
    {
        { "Map<TSource, TDestination>(source, destination)", (m, s, d) => m.Map<Link, LinkDto>(s, d) },
        { "Map<TDestination>(object, destination)", (m, s, d) => m.Map<LinkDto>((object)s, d) },
        { "Map(object, object)", (m, s, d) => (LinkDto)m.Map((object)s, (object)d) },
    };

    public static TheoryData<string, MapOntoExisting<Ring, RingDto>> RingOverloads => new()
    {
        { "Map<TSource, TDestination>(source, destination)", (m, s, d) => m.Map<Ring, RingDto>(s, d) },
        { "Map<TDestination>(object, destination)", (m, s, d) => m.Map<RingDto>((object)s, d) },
        { "Map(object, object)", (m, s, d) => (RingDto)m.Map((object)s, (object)d) },
    };

    [Theory]
    [MemberData(nameof(LeafOverloads))]
    public void Map_FlatPairOntoExistingDestination_FillsTheDestinationAndReturnsIt(
        string overload, MapOntoExisting<Item, ItemDto> map)
    {
        var existing = new ItemDto { Name = Renamed };

        var result = map(MapperFor(p => p.Add<Item, ItemDto>()), new Item { Name = Name }, existing);

        result.Should().BeSameAs(existing, overload);
        result.Name.Should().Be(Name);
    }

    [Theory]
    [MemberData(nameof(HolderOverloads))]
    public void Map_NestedChildReachedOnceOntoExistingDestination_MapsTheChild(
        string overload, MapOntoExisting<Crate, CrateDto> map)
    {
        var existing = new CrateDto();

        var result = map(
            MapperFor(p => { p.Add<Item, ItemDto>(); p.Add<Crate, CrateDto>(); }),
            new Crate { Only = new Item { Name = Name } },
            existing);

        result.Should().BeSameAs(existing, overload);
        result.Only!.Name.Should().Be(Name);
    }

    [Theory]
    [MemberData(nameof(LinkOverloads))]
    public void Map_ConstructorCycleOntoExistingDestination_ReportsTheCycle(
        string overload, MapOntoExisting<Link, LinkDto> map)
    {
        var first = new Link { Name = Name };
        first.Next = new Link { Name = Renamed, Next = first };
        var mapper = MapperFor(p => p.Add<Link, LinkDto>());

        var act = () => map(mapper, first, new LinkDto(Renamed, null));

        act.Should().Throw<DeltaMapperException>(overload).WithMessage("Circular reference*LinkDto*constructor*");
    }

    [Theory]
    [MemberData(nameof(RingOverloads))]
    public void Map_CycleOntoExistingDestination_ClosesTheCycleOnTheDestination(
        string overload, MapOntoExisting<Ring, RingDto> map)
    {
        var source = new Ring { Name = Name };
        source.Next = source;
        var existing = new RingDto();

        var result = map(MapperFor(p => p.Add<Ring, RingDto>()), source, existing);

        result.Should().BeSameAs(existing, overload);
        result.Next.Should().BeSameAs(existing);
        result.Name.Should().Be(Name);
    }

    [Theory]
    [MemberData(nameof(LeafOverloads))]
    public void Map_OntoExistingDestinationWithMiddleware_RunsTheMiddlewareOnce(
        string overload, MapOntoExisting<Item, ItemDto> map)
    {
        var mapper = CountingMapper(p => p.Add<Item, ItemDto>());
        CountingMiddleware.Reset();

        map(mapper, new Item { Name = Name }, new ItemDto());

        CountingMiddleware.Calls.Should().Be(1, overload);
    }

    [Fact]
    public void ForExistingDestination_MapThatKeepsNoState_GivesTheSharedReadOnlyContext()
    {
        var config = ConfigurationFor(p => p.Add<Item, ItemDto>());

        var context = MapperContext.ForExistingDestination(config, MapOf<Item, ItemDto>(config), services: null, parameters: null);

        context.Should().BeSameAs(config.ReadOnlyContext);
    }

    [Fact]
    public void ForExistingDestination_MapThatKeepsState_GivesEachCallAContextThatTracksEveryMap()
    {
        var config = ConfigurationFor(p => p.Add<Ring, RingDto>());
        var map = MapOf<Ring, RingDto>(config);

        var first = MapperContext.ForExistingDestination(config, map, services: null, parameters: null);
        var second = MapperContext.ForExistingDestination(config, map, services: null, parameters: null);

        first.Should().NotBeSameAs(config.ReadOnlyContext).And.NotBeSameAs(second);
        first.TracksAll.Should().BeTrue();
    }

    public sealed class Item { public string Name { get; set; } = ""; }

    public sealed class ItemDto { public string Name { get; set; } = ""; }

    public sealed class Crate { public Item? Only { get; set; } }

    public sealed class CrateDto { public ItemDto? Only { get; set; } }

    public sealed class Link
    {
        public string Name { get; set; } = "";
        public Link? Next { get; set; }
    }

    public sealed class LinkDto(string name, LinkDto? next)
    {
        public string Name { get; } = name;
        public LinkDto? Next { get; } = next;
    }

    public sealed class Ring
    {
        public string Name { get; set; } = "";
        public Ring? Next { get; set; }
    }

    public sealed class RingDto
    {
        public string Name { get; set; } = "";
        public RingDto? Next { get; set; }
    }
}
