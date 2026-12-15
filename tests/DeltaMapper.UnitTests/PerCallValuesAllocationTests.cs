using FluentAssertions;
using Xunit;
using static DeltaMapper.UnitTests.TestMappers;

namespace DeltaMapper.UnitTests;

/// <summary>A call without parameters allocates what it did before maps could read per-call values.</summary>
public class PerCallValuesAllocationTests
{
    // Measured on origin/main before per-call values existed: the same bytes on net8.0, net9.0 and net10.0.
    private const long MeasuredPlainPairBytes = 32;
    private const long MeasuredRuntimeSourceTypeBytes = 32;
    private const long MeasuredTrackedPairBytes = 248;
    private const long MeasuredListRootBytes = 504;
    private const long MeasuredNodePairBytes = 352;
    private const long AllocationAllowanceBytes = 16;
    private const int PartsInCrate = 3;

    private static readonly IMapper Control = MapperFor(DeclareMaps);

    private static readonly IMapper WithPerCallMap = MapperFor(profile =>
    {
        DeclareMaps(profile);
        profile.Add<Gadget, GadgetDto>().ForMember(d => d.Scaled, o => o.MapFrom(s => s.Size * ProjectionParameter.Of<int>("factor")));
    });

    [Fact]
    public void Map_PlainPairInAConfigurationWithAPerCallMap_AllocatesAsBefore()
    {
        var part = new Part { Id = 1, Label = "a" };

        var withPerCallMap = AllocationMeter.BytesPerCall(() => WithPerCallMap.Map<Part, PartDto>(part));
        var without = AllocationMeter.BytesPerCall(() => Control.Map<Part, PartDto>(part));

        withPerCallMap.Should().Be(without).And.BeLessThanOrEqualTo(MeasuredPlainPairBytes + AllocationAllowanceBytes);
    }

    [Fact]
    public void Map_PlainPairByRuntimeSourceType_AllocatesAsBefore()
    {
        var part = new Part { Id = 1, Label = "a" };

        var withPerCallMap = AllocationMeter.BytesPerCall(() => WithPerCallMap.Map<PartDto>(part));
        var without = AllocationMeter.BytesPerCall(() => Control.Map<PartDto>(part));

        withPerCallMap.Should().Be(without).And.BeLessThanOrEqualTo(MeasuredRuntimeSourceTypeBytes + AllocationAllowanceBytes);
    }

    [Fact]
    public void Map_TrackedPairInAConfigurationWithAPerCallMap_AllocatesAsBefore()
    {
        var crate = new Crate { Parts = [.. Enumerable.Range(1, PartsInCrate).Select(i => new Part { Id = i, Label = "p" })] };

        var withPerCallMap = AllocationMeter.BytesPerCall(() => WithPerCallMap.Map<Crate, CrateDto>(crate));
        var without = AllocationMeter.BytesPerCall(() => Control.Map<Crate, CrateDto>(crate));

        withPerCallMap.Should().Be(without).And.BeLessThanOrEqualTo(MeasuredTrackedPairBytes + AllocationAllowanceBytes);
    }

    [Fact]
    public void Map_ListRootInAConfigurationWithAPerCallMap_AllocatesAsBefore()
    {
        List<Part> parts = [.. Enumerable.Range(1, PartsInCrate).Select(i => new Part { Id = i, Label = "p" })];

        var withPerCallMap = AllocationMeter.BytesPerCall(() => WithPerCallMap.Map<Part, PartDto>(parts));
        var without = AllocationMeter.BytesPerCall(() => Control.Map<Part, PartDto>(parts));

        withPerCallMap.Should().Be(without).And.BeLessThanOrEqualTo(MeasuredListRootBytes + AllocationAllowanceBytes);
    }

    [Fact]
    public void Map_SelfReferencingPairInAConfigurationWithAPerCallMap_AllocatesAsBefore()
    {
        var first = new Node { Id = 1 };
        first.Other = new Node { Id = 2, Other = first };

        var withPerCallMap = AllocationMeter.BytesPerCall(() => WithPerCallMap.Map<Node, NodeDto>(first));
        var without = AllocationMeter.BytesPerCall(() => Control.Map<Node, NodeDto>(first));

        withPerCallMap.Should().Be(without).And.BeLessThanOrEqualTo(MeasuredNodePairBytes + AllocationAllowanceBytes);
    }

    private static void DeclareMaps(MapsProfile profile)
    {
        profile.Add<Part, PartDto>();
        profile.Add<Crate, CrateDto>();
        profile.Add<Node, NodeDto>();
    }

    private sealed class Part { public int Id { get; set; } public string Label { get; set; } = ""; }

    private sealed class PartDto { public int Id { get; set; } public string Label { get; set; } = ""; }

    private sealed class Crate { public List<Part> Parts { get; set; } = []; }

    private sealed class CrateDto { public List<PartDto>? Parts { get; set; } }

    private sealed class Node { public int Id { get; set; } public Node? Other { get; set; } }

    private sealed class NodeDto { public int Id { get; set; } public NodeDto? Other { get; set; } }

    private sealed class Gadget { public int Size { get; set; } }

    private sealed class GadgetDto { public int Scaled { get; set; } }
}
