using FluentAssertions;
using Xunit;
using static DeltaMapper.UnitTests.TestMappers;

namespace DeltaMapper.UnitTests;

/// <summary>A null element in a root collection is rejected when the destination element cannot hold null.</summary>
public class RootCollectionNullElementTests
{
    public class Item { public int Id { get; set; } }

    public class ItemDto { public int Id { get; set; } }

    private static IMapper ItemMapper() => MapperFor(p => p.Add<Item, ItemDto>());

    [Fact]
    public void Map_of_a_collection_detected_from_the_destination_type_rejects_a_null_element()
    {
        var act = () => ItemMapper().Map<List<ItemDto>>(new List<Item?> { new() { Id = 1 }, null });

        act.Should().Throw<ArgumentNullException>().Which.ParamName.Should().Be("source");
    }

    [Fact]
    public void Map_of_an_enumerable_rejects_a_null_element()
    {
        var act = () => ItemMapper().Map<Item, ItemDto>(new List<Item?> { new() { Id = 1 }, null }!);

        act.Should().Throw<ArgumentNullException>().Which.ParamName.Should().Be("source");
    }
}
