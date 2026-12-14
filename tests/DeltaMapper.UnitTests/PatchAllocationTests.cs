using DeltaMapper.Diff;
using FluentAssertions;
using Xunit;
using static DeltaMapper.UnitTests.TestMappers;

namespace DeltaMapper.UnitTests;

public class PatchAllocationTests
{
    // Measured at 440 B for the Order patch on net8.0, net9.0 and net10.0; a tracking context would add about 288 B.
    private const long MeasuredOrderPatchBytes = 440;
    private const long AllocationAllowanceBytes = 16;
    private const long OrderPatchBytesBound = MeasuredOrderPatchBytes + AllocationAllowanceBytes;

    [Fact]
    public void Patch_NothingChanged_AllocatesNoMoreThanTheMapTheTwoSnapshotsAndTheComparison()
    {
        var mapper = MapperFor(p => p.Add<Order, Order>());
        var source = new Order { Id = 1, Name = "a", Total = 3 };
        var destination = new Order { Id = 1, Name = "a", Total = 3 };
        var layout = SnapshotLayout.For(typeof(Order));

        var patched = AllocationMeter.BytesPerCall(() => mapper.Patch(source, destination));
        var expected = AllocationMeter.BytesPerCall(() => HandWrittenPatch(mapper, layout, source, destination));

        patched.Should().BeLessThanOrEqualTo(expected, "the properties are read by compiled getters, not looked up");
        patched.Should().BeLessThanOrEqualTo(OrderPatchBytesBound, "the snapshots are two arrays, not dictionaries");
    }

    [Fact]
    public void Layout_OfAType_IsBuiltOnceAndFoundWithoutAllocating()
    {
        var first = SnapshotLayout.For(typeof(Order));

        var bytes = AllocationMeter.BytesPerCall(() => SnapshotLayout.For(typeof(Order)));

        SnapshotLayout.For(typeof(Order)).Should().BeSameAs(first);
        bytes.Should().Be(0, "a nested value's layout comes from the per-type cache");
    }

    private static MappingDiff<Order> HandWrittenPatch(
        IMapper mapper,
        SnapshotLayout layout,
        Order source,
        Order destination)
    {
        var before = new Snapshot(layout, [destination.Id, destination.Name, destination.Total]);
        var result = mapper.Map(source, destination);
        var after = new Snapshot(layout, [result.Id, result.Name, result.Total]);
        var changes = DiffEngine.Compare(before, after, destination, result);
        return new MappingDiff<Order> { Result = result, Changes = changes };
    }

    private sealed class Order
    {
        public int Id { get; set; }
        public string Name { get; set; } = "";
        public int Total { get; set; }
    }
}
