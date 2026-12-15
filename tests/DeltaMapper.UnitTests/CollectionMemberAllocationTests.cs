using FluentAssertions;
using Xunit;
using static DeltaMapper.UnitTests.TestMappers;

namespace DeltaMapper.UnitTests;

/// <summary>A list member the runtime builds item by item allocates what it did before sets joined it.</summary>
public class CollectionMemberAllocationTests
{
    /// <summary>What the call allocated before sets were added: three lines, the item buffer and the list.</summary>
    private const long BytesBeforeSets = 1088;

    private sealed class Line { public int Id { get; set; } }

    private sealed class LineDto { public int Id { get; set; } }

    private sealed class Order { public IReadOnlyList<Line> Lines { get; set; } = []; }

    private sealed class OrderDto { public List<LineDto>? Lines { get; set; } }

    [Fact]
    public void Map_an_interface_list_member_into_a_list_allocates_no_more_than_before()
    {
        var mapper = MapperFor(p => { p.Add<Line, LineDto>(); p.Add<Order, OrderDto>(); });
        var order = new Order { Lines = [new Line { Id = 1 }, new Line { Id = 2 }, new Line { Id = 3 }] };

        var bytes = AllocationMeter.BytesPerCall(() => mapper.Map<Order, OrderDto>(order));

        bytes.Should().BeLessThanOrEqualTo(BytesBeforeSets);
    }
}
