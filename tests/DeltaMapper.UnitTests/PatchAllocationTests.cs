using System.Reflection;
using DeltaMapper.Diff;
using DeltaMapper.Planning;
using FluentAssertions;
using Xunit;
using static DeltaMapper.UnitTests.TestMappers;

namespace DeltaMapper.UnitTests;

public class PatchAllocationTests
{
    [Fact]
    public void Patch_NothingChanged_AllocatesNoMoreThanTheMapTheTwoSnapshotsAndTheComparison()
    {
        var mapper = MapperFor(p => p.Add<Order, Order>());
        var source = new Order { Id = 1, Name = "a", Total = 3 };
        var destination = new Order { Id = 1, Name = "a", Total = 3 };
        var properties = TypeInspection.MatchableProperties(typeof(Order));

        var patched = AllocationMeter.BytesPerCall(() => mapper.Patch(source, destination));
        var expected = AllocationMeter.BytesPerCall(() => HandWrittenPatch(mapper, properties, source, destination));

        patched.Should().BeLessThanOrEqualTo(expected, "the destination's properties are looked up once, not on every call");
    }

    [Fact]
    public void Snapshot_OfANestedValue_AllocatesNoMoreThanASnapshotOfPrebuiltProperties()
    {
        var nested = new Order { Id = 1, Name = "a", Total = 3 };
        var properties = TypeInspection.MatchableProperties(typeof(Order));

        var bytesWithLookup = AllocationMeter.BytesPerCall(() => DiffEngine.Snapshot(nested));
        var bytesWithPrebuilt = AllocationMeter.BytesPerCall(() => DiffEngine.Snapshot(properties, nested));

        bytesWithLookup.Should().BeLessThanOrEqualTo(bytesWithPrebuilt, "a nested value's properties come from the per-type cache");
    }

    private static MappingDiff<Order> HandWrittenPatch(IMapper mapper, PropertyInfo[] properties, Order source, Order destination)
    {
        var before = DiffEngine.Snapshot(properties, destination);
        var result = mapper.Map(source, destination);
        var after = DiffEngine.Snapshot(properties, result);
        return new MappingDiff<Order> { Result = result, Changes = DiffEngine.Compare(before, after, destination, result) };
    }

    private sealed class Order { public int Id { get; set; } public string Name { get; set; } = ""; public int Total { get; set; } }
}
