using DeltaMapper.Configuration;
using FluentAssertions;
using Xunit;
using static DeltaMapper.UnitTests.TestMappers;

namespace DeltaMapper.UnitTests;

/// <summary>A set member follows the options and inheritance a list member follows.</summary>
public class SetMemberOptionsTests
{
    public class Item { public string Name { get; set; } = ""; }

    public class ItemDto { public string Name { get; set; } = ""; }

    public class Shelf { public List<Item> Items { get; set; } = []; }

    public class ShelfDto { public HashSet<ItemDto> Items { get; set; } = []; }

    public class Cabinet : Shelf { public string Label { get; set; } = ""; }

    public class CabinetDto : ShelfDto { public string Label { get; set; } = ""; }

    private static List<Item> Named(params string[] names) => [.. names.Select(name => new Item { Name = name })];

    private static ItemDto Old() => new() { Name = "old" };

    private static IMapper MapperWith(Action<MapperConfigurationBuilder> options)
        => ConfigurationFor(maps =>
        {
            maps.Add<Item, ItemDto>();
            maps.Add<Shelf, ShelfDto>();
        }, options).CreateMapper();

    [Fact]
    public void SkipNullSourceMembers_keeps_the_existing_set_for_a_null_collection_and_replaces_it_for_an_empty_one()
    {
        var mapper = MapperWith(options => options.SkipNullSourceMembers());
        var kept = new ShelfDto { Items = [Old()] };
        var replaced = new ShelfDto { Items = [Old()] };

        mapper.Map(new Shelf { Items = null! }, kept);
        mapper.Map(new Shelf(), replaced);

        kept.Items.Should().ContainSingle().Which.Name.Should().Be("old");
        replaced.Items.Should().BeEmpty();
    }

    [Fact]
    public void FillExistingDestinationsInPlace_replaces_the_set_as_it_replaces_a_list_and_leaves_the_old_one_alone()
    {
        var mapper = MapperWith(options => options.FillExistingDestinationsInPlace());
        var oldSet = new HashSet<ItemDto> { Old() };
        var destination = new ShelfDto { Items = oldSet };

        mapper.Map(new Shelf { Items = Named("new") }, destination);

        destination.Items.Should().NotBeSameAs(oldSet).And.ContainSingle().Which.Name.Should().Be("new");
        oldSet.Should().ContainSingle().Which.Name.Should().Be("old");
    }

    [Fact]
    public void IncludeBase_gives_a_derived_map_the_set_member_of_its_base_map()
    {
        var mapper = ConfigurationFor(maps =>
        {
            maps.Add<Item, ItemDto>();
            maps.Add<Shelf, ShelfDto>()
                .ForMember(d => d.Items, o => o.MapFrom(s => s.Items.Where(item => item.Name != "skip")));
            maps.Add<Cabinet, CabinetDto>().IncludeBase<Shelf, ShelfDto>();
        }).CreateMapper();

        var result = mapper.Map<CabinetDto>(new Cabinet { Label = "c", Items = Named("a", "skip", "b") });

        result.Items.Select(item => item.Name).Should().BeEquivalentTo("a", "b");
    }
}
