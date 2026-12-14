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
    private const string KeptName = "Grace";
    private const long PatchAllocationCeilingBytes = 256;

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
    public void Patch_GeneratedOnlyPair_StaysUnderTheAllocationCeiling()
    {
        var mapper = MapperFor(p => p.Add<RuntimeSource, RuntimeDestination>());
        var source = new GeneratedSource { Name = Name };
        var destination = new GeneratedDestination();

        var bytes = AllocationMeter.BytesPerCall(() => mapper.Patch(source, destination));

        bytes.Should().BeLessThanOrEqualTo(PatchAllocationCeilingBytes, "the patch builds no context for the generated map");
    }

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

    [Fact]
    public void Map_GeneratedDelegateOntoExistingStruct_RunsOnTheStructItWasGiven()
    {
        GeneratedMapRegistry.Register<GeneratedSource, GeneratedStruct>((s, d) => d.Names.Add(s.Name));
        var mapper = MapperFor(p => p.Add<RuntimeSource, RuntimeDestination>());
        var existing = new GeneratedStruct { Names = [KeptName] };

        var result = mapper.Map(new GeneratedSource { Name = Name }, existing);

        result.Names.Should().Equal(KeptName, Name);
    }

    public sealed class GeneratedSource { public string Name { get; set; } = ""; }

    public sealed class GeneratedDestination { public string Name { get; set; } = ""; }

    public sealed class RuntimeSource { public string Name { get; set; } = ""; }

    public sealed class RuntimeDestination { public string Name { get; set; } = ""; }

    public sealed class InitOnlyDestination { public string Name { get; init; } = ""; }

    public struct GeneratedStruct
    {
        public List<string> Names { get; set; }
    }

    /// <summary>Records the destination its context tracked for the source, in static state.</summary>
    public sealed class TrackingMiddleware : IMappingMiddleware
    {
        private static object? _tracked;

        internal static object? Tracked => Volatile.Read(ref _tracked);

        internal static void Reset() => Volatile.Write(ref _tracked, null);

        public object Map(object source, Type destType, MapperContext ctx, Func<object> next)
        {
            var result = next();
            ctx.TryGetMapped(source, destType, out var mapped);
            Volatile.Write(ref _tracked, mapped);
            return result;
        }
    }
}
