using DeltaMapper.Runtime;
using FluentAssertions;
using Xunit;

namespace DeltaMapper.UnitTests;

[Collection(TestCollections.SharedStatics)]
public class InterfaceSourceGeneratedPairTests : IDisposable
{
    public interface IBeacon
    {
        string Label { get; }
    }

    public class Lamp : IBeacon
    {
        public string Label { get; set; } = "";
    }

    public class BeaconDto
    {
        public string Label { get; set; } = "";
    }

    public class Harbor
    {
        public IBeacon Beacon { get; set; } = null!;
        public List<IBeacon> Beacons { get; set; } = [];
    }

    public class HarborDto
    {
        public BeaconDto Beacon { get; set; } = null!;
        public List<BeaconDto> Beacons { get; set; } = [];
    }

    public InterfaceSourceGeneratedPairTests()
    {
        GeneratedMapRegistry.Clear();
        GeneratedMapRegistry.Register<IBeacon, BeaconDto>((source, destination) => destination.Label = source.Label + " generated");
    }

    public void Dispose() => GeneratedMapRegistry.Clear();

    private static IMapper CompiledInstanceMapper() => TestMappers.MapperFor(maps =>
    {
        maps.Add<Lamp, BeaconDto>().AfterMap((_, d) => d.Label += " compiled");
        maps.Add<Harbor, HarborDto>();
    });

    [Fact]
    public void Map_InterfaceElementWithAGeneratedPairForTheInterface_TheGeneratedPairRuns()
    {
        var harbor = new Harbor { Beacons = [new Lamp { Label = "north" }] };

        var result = CompiledInstanceMapper().Map<Harbor, HarborDto>(harbor);

        result.Beacons.Single().Label.Should().Be("north generated");
    }

    [Fact]
    public void Map_InterfaceMemberWithAGeneratedPairForTheInterface_TheGeneratedPairRuns()
    {
        var harbor = new Harbor { Beacon = new Lamp { Label = "north" } };

        var result = CompiledInstanceMapper().Map<Harbor, HarborDto>(harbor);

        result.Beacon.Label.Should().Be("north generated");
    }

    [Fact]
    public void Map_InterfaceMemberWhoseOnlyPairIsGenerated_StaysUnset()
    {
        var mapper = TestMappers.MapperFor(maps => maps.Add<Harbor, HarborDto>());
        var harbor = new Harbor { Beacon = new Lamp { Label = "north" } };

        var result = mapper.Map<Harbor, HarborDto>(harbor);

        result.Beacon.Should().BeNull();
    }
}
