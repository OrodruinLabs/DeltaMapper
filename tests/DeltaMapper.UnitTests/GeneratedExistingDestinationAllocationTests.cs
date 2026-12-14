using DeltaMapper.Middleware;
using DeltaMapper.Runtime;
using FluentAssertions;
using Xunit;
using static DeltaMapper.UnitTests.TestMappers;

namespace DeltaMapper.UnitTests;

[Collection(TestCollections.SharedStatics)]
public class GeneratedExistingDestinationAllocationTests : IDisposable
{
    private const string Name = "Ada";
    private const int GivenRank = 7;

    // Two snapshots, the MappingDiff and its empty changes list measure 176 B on net8, net9 and net10; 16 B headroom.
    private const long PatchAllocationCeilingBytes = 192;

    public GeneratedExistingDestinationAllocationTests()
    {
        GeneratedMapRegistry.Register<GeneratedSource, GeneratedDestination>((s, d) => d.Name = s.Name);
    }

    public void Dispose() => GeneratedMapRegistry.Clear();

    [Fact]
    public void Map_GeneratedOnlyPairOntoExistingDestination_AllocatesNothing()
    {
        var mapper = MapperFor(p => p.Add<RuntimeSource, RuntimeDestination>());
        var source = new GeneratedSource { Name = Name };
        var destination = new GeneratedDestination();

        var bytes = AllocationMeter.BytesPerCall(() => mapper.Map(source, destination));

        bytes.Should().Be(0, "a generated delegate fills the destination with no context to build or record into");
        destination.Name.Should().Be(Name);
    }

    [Fact]
    public void Patch_GeneratedOnlyPair_AllocatesNoMoreThanTheSameShapeAsARuntimeMap()
    {
        var mapper = MapperFor(p => p.Add<RuntimeSource, RuntimeDestination>());
        var generatedSource = new GeneratedSource { Name = Name };
        var generatedDestination = new GeneratedDestination();
        var runtimeSource = new RuntimeSource { Name = Name };
        var runtimeDestination = new RuntimeDestination();

        var generated = AllocationMeter.BytesPerCall(() => mapper.Patch(generatedSource, generatedDestination));
        var runtime = AllocationMeter.BytesPerCall(() => mapper.Patch(runtimeSource, runtimeDestination));

        generated.Should().BeLessThanOrEqualTo(runtime, "a pair served by the registry adds nothing to the patch");
    }

    [Fact]
    public void Patch_GeneratedOnlyPair_BuildsNoContextForTheMap()
    {
        var mapper = MapperFor(p => p.Add<RuntimeSource, RuntimeDestination>());
        var source = new GeneratedSource { Name = Name };
        var destination = new GeneratedDestination();

        var bytes = AllocationMeter.BytesPerCall(() => mapper.Patch(source, destination));

        bytes.Should().BeLessThanOrEqualTo(PatchAllocationCeilingBytes, "a generated-only pair builds no context for the patch");
    }

    /// <summary>Characterization pin: an init-only destination comes back as the factory's instance.</summary>
    [Fact]
    public void Map_FactoryPairOntoInitOnlyDestination_ReturnsTheFactoryBuiltInstance()
    {
        GeneratedMapRegistry.RegisterFactory<GeneratedSource, InitOnlyDestination>(s => new InitOnlyDestination { Name = s.Name });
        var mapper = MapperFor(p => p.Add<RuntimeSource, RuntimeDestination>());
        var existing = new InitOnlyDestination { Name = "old" };

        var result = mapper.Map(new GeneratedSource { Name = Name }, existing);

        result.Name.Should().Be(Name);
        result.Should().NotBeSameAs(existing, "an init-only destination cannot be filled in place");
    }

    /// <summary>Characterization pin: a registry-served pair still tracks its destination under middleware.</summary>
    [Fact]
    public void Map_GeneratedOnlyPairWithMiddleware_TracksTheDestination()
    {
        TrackingMiddleware.Reset();
        var mapper = ConfigurationFor(
            p => p.Add<RuntimeSource, RuntimeDestination>(), cfg => cfg.Use<TrackingMiddleware>()).CreateMapper();
        var source = new GeneratedSource { Name = Name };
        var destination = new GeneratedDestination();

        mapper.Map(source, destination);

        TrackingMiddleware.Tracked.Should().BeSameAs(destination, "the pipeline's context records the mapped destination");
    }

    /// <summary>Characterization pin: a generated delegate receives the struct it was given.</summary>
    [Fact]
    public void Map_GeneratedDelegateOntoExistingStruct_RunsOnTheStructItWasGiven()
    {
        var rankSeen = 0;
        GeneratedMapRegistry.Register<GeneratedSource, GeneratedStruct>((_, d) => rankSeen = d.Rank);
        var mapper = MapperFor(p => p.Add<RuntimeSource, RuntimeDestination>());
        var existing = new GeneratedStruct { Rank = GivenRank };

        var result = mapper.Map(new GeneratedSource { Name = Name }, existing);

        rankSeen.Should().Be(GivenRank, "a default struct would have a rank of zero");
        result.Rank.Should().Be(GivenRank, "the result is the struct the delegate ran on, not a rebuilt one");
    }

    public sealed class GeneratedSource { public string Name { get; set; } = ""; }

    public sealed class GeneratedDestination { public string Name { get; set; } = ""; }

    public sealed class RuntimeSource { public string Name { get; set; } = ""; }

    public sealed class RuntimeDestination { public string Name { get; set; } = ""; }

    public sealed class InitOnlyDestination { public string Name { get; init; } = ""; }

    public struct GeneratedStruct
    {
        public int Rank { get; set; }
    }

    /// <summary>Records the destination its context tracked, in static state, so tests run in turn.</summary>
    public sealed class TrackingMiddleware : IMappingMiddleware
    {
        internal static object? Tracked { get; private set; }

        internal static void Reset() => Tracked = null;

        public object Map(object source, Type destType, MapperContext ctx, Func<object> next)
        {
            var result = next();
            ctx.TryGetMapped(source, destType, out var mapped);
            Tracked = mapped;
            return result;
        }
    }
}
