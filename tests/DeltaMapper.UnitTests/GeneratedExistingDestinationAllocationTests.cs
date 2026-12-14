using DeltaMapper.Runtime;
using FluentAssertions;
using Xunit;
using static DeltaMapper.UnitTests.TestMappers;

namespace DeltaMapper.UnitTests;

[Collection(TestCollections.SharedStatics)]
public class GeneratedExistingDestinationAllocationTests
{
    private const string Name = "Ada";

    public GeneratedExistingDestinationAllocationTests()
    {
        GeneratedMapRegistry.Register<GeneratedSource, GeneratedDestination>((s, d) => d.Name = s.Name);
    }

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

    public sealed class GeneratedSource { public string Name { get; set; } = ""; }

    public sealed class GeneratedDestination { public string Name { get; set; } = ""; }

    public sealed class RuntimeSource { public string Name { get; set; } = ""; }

    public sealed class RuntimeDestination { public string Name { get; set; } = ""; }
}
