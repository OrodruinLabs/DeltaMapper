using FluentAssertions;
using Xunit;
using static DeltaMapper.UnitTests.TestMappers;

namespace DeltaMapper.UnitTests;

/// <summary>The errors of a map that ProjectTo refuses name types as C# writes them.</summary>
public class ProjectionRefusalNamesTests
{
    public class Order { public int Id { get; set; } }

    public class OrderDto { public int Id { get; set; } }

    public class Page<T> { public List<T> Items { get; set; } = []; }

    public class Shelf { public Page<Order> Orders { get; set; } = new(); }

    public class ShelfDto { public Page<OrderDto> Orders { get; set; } = new(); }

    [Fact]
    public void ProjectTo_names_a_nested_generic_pair_with_no_map_in_full()
    {
        var mapper = MapperFor(maps => maps.Add<Shelf, ShelfDto>());

        var act = () => mapper.ProjectTo<ShelfDto>(Array.Empty<Shelf>().AsQueryable());

        act.Should().Throw<DeltaMapperException>().Which.Message.Should().Be(
            "Cannot project Shelf → ShelfDto: member 'Orders' needs a map from Page<Order> to Page<OrderDto>, which is not registered.");
    }
}
