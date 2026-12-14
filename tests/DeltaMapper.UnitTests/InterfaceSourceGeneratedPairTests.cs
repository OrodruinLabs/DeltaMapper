using DeltaMapper.Runtime;
using FluentAssertions;
using Xunit;

namespace DeltaMapper.UnitTests;

[Collection(TestCollections.SharedStatics)]
public class InterfaceSourceGeneratedPairTests : IDisposable
{
    // Enough maps for the rewriter to register many times between them; more only lengthens the run.
    private const int ConcurrentMaps = 2_000;
    private static readonly TimeSpan RewriterWait = TimeSpan.FromSeconds(30);

    // Each meter reading is an integer quotient, so the sum of two can fall one byte below a reading of both together.
    private const int MeterRoundingBytes = 1;

    public interface IBeacon
    {
        string Label { get; }
    }

    public class Lamp : IBeacon
    {
        public string Label { get; set; } = "";
    }

    public class Buoy : IBeacon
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
        RegisterGeneratedPair();
    }

    private static void RegisterGeneratedPair()
        => GeneratedMapRegistry.Register<IBeacon, BeaconDto>(
            (source, destination) => destination.Label = source.Label + " generated");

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

    private static IMapper InstanceOnlyMapper() => TestMappers.MapperFor(maps =>
    {
        maps.Add<Lamp, BeaconDto>().AfterMap((_, d) => d.Label += " compiled");
        maps.Add<Buoy, BeaconDto>().AfterMap((_, d) => d.Label += " buoy");
        maps.Add<Harbor, HarborDto>();
    });

    private static string MapBeacon(IMapper mapper, IBeacon beacon)
        => mapper.Map<Harbor, HarborDto>(new Harbor { Beacon = beacon }).Beacon.Label;

    [Fact]
    public void Map_InterfaceMemberAlreadyMappedByInstance_ARegisteredGeneratedPairTakesOverOnTheNextCall()
    {
        GeneratedMapRegistry.Clear();
        var mapper = InstanceOnlyMapper();
        var lamp = new Lamp { Label = "north" };
        MapBeacon(mapper, lamp).Should().Be("north compiled");

        RegisterGeneratedPair();

        MapBeacon(mapper, lamp).Should().Be("north generated");
    }

    [Fact]
    public void Map_InterfaceMemberAlreadyMappedByInstance_ARegisteredGeneratedFactoryTakesOverOnTheNextCall()
    {
        GeneratedMapRegistry.Clear();
        var mapper = InstanceOnlyMapper();
        var lamp = new Lamp { Label = "north" };
        MapBeacon(mapper, lamp).Should().Be("north compiled");

        GeneratedMapRegistry.RegisterFactory<IBeacon, BeaconDto>(source => new BeaconDto { Label = source.Label + " factory" });

        MapBeacon(mapper, lamp).Should().Be("north factory");
    }

    [Fact]
    public void Map_InterfaceMemberAlreadyMappedByTheGeneratedPair_ClearingTheRegistryReturnsToTheInstanceMap()
    {
        var mapper = CompiledInstanceMapper();
        var lamp = new Lamp { Label = "north" };
        MapBeacon(mapper, lamp).Should().Be("north generated");

        GeneratedMapRegistry.Clear();

        MapBeacon(mapper, lamp).Should().Be("north compiled");
    }

    [Fact]
    public void Map_SameInterfaceMemberAlternatingBetweenTwoInstanceTypes_EachUsesItsOwnMap()
    {
        GeneratedMapRegistry.Clear();
        var mapper = InstanceOnlyMapper();

        MapBeacon(mapper, new Lamp { Label = "a" }).Should().Be("a compiled");
        MapBeacon(mapper, new Buoy { Label = "b" }).Should().Be("b buoy");
        MapBeacon(mapper, new Lamp { Label = "c" }).Should().Be("c compiled");
        MapBeacon(mapper, new Buoy { Label = "d" }).Should().Be("d buoy");
    }

    [Fact]
    public void Map_InterfaceMemberHoldingAnInstanceWithNoMap_StaysUnsetUntilItsMapIsRegistered()
    {
        GeneratedMapRegistry.Clear();
        var mapper = TestMappers.MapperFor(maps =>
        {
            maps.Add<Lamp, BeaconDto>();
            maps.Add<Harbor, HarborDto>();
        });

        mapper.Map<Harbor, HarborDto>(new Harbor { Beacon = new Buoy { Label = "x" } }).Beacon.Should().BeNull();
        mapper.Map<Harbor, HarborDto>(new Harbor { Beacon = new Buoy { Label = "x" } }).Beacon.Should().BeNull();

        RegisterGeneratedPair();

        MapBeacon(mapper, new Buoy { Label = "x" }).Should().Be("x generated");
    }

    [Fact]
    public void Map_SameInterfaceMemberAlternatingBetweenTwoInstanceTypes_AllocatesNoMoreThanTwoSteadyCalls()
    {
        GeneratedMapRegistry.Clear();
        var mapper = InstanceOnlyMapper();
        var lamp = new Lamp { Label = "north" };
        var buoy = new Buoy { Label = "north" };

        MapBeacon(mapper, lamp);
        MapBeacon(mapper, buoy);
        var lampOnly = AllocationMeter.BytesPerCall(() => MapBeacon(mapper, lamp));
        var buoyOnly = AllocationMeter.BytesPerCall(() => MapBeacon(mapper, buoy));
        var alternating = AllocationMeter.BytesPerCall(() =>
        {
            MapBeacon(mapper, lamp);
            return MapBeacon(mapper, buoy);
        });

        alternating.Should().BeLessThanOrEqualTo(
            lampOnly + buoyOnly + MeterRoundingBytes, "a member that has seen both types keeps both choices");
    }

    [Fact]
    public void Map_InterfaceMemberWhileTheGeneratedPairIsRegisteredAgain_EveryResultIsAValidMapAndTheLastWriteWins()
    {
        GeneratedMapRegistry.Clear();
        var mapper = InstanceOnlyMapper();
        var lamp = new Lamp { Label = "north" };
        var buoy = new Buoy { Label = "north" };
        var results = new string[ConcurrentMaps];
        using var mapping = new CancellationTokenSource();
        var rewriterRunning = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var rewriter = Task.Run(() =>
        {
            rewriterRunning.SetResult();
            do
            {
                RegisterGeneratedPair();
                Thread.Yield();
            }
            while (!mapping.IsCancellationRequested);
        });
        rewriterRunning.Task.Wait(RewriterWait).Should().BeTrue("the rewriter starts before any map runs");

        try
        {
            Parallel.For(0, ConcurrentMaps, i => results[i] = MapBeacon(mapper, i % 2 == 0 ? lamp : buoy));
        }
        finally
        {
            mapping.Cancel();
            rewriter.Wait(RewriterWait).Should().BeTrue("the rewriter stops once mapping ends");
        }

        results.Should().OnlyContain(label => label == "north compiled" || label == "north buoy" || label == "north generated");
        MapBeacon(mapper, lamp).Should().Be("north generated");
        MapBeacon(mapper, buoy).Should().Be("north generated");
    }
}
