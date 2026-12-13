using DeltaMapper.Runtime;
using FluentAssertions;
using Xunit;

namespace DeltaMapper.UnitTests;

public class ExecuteAllocationTests
{
    [Fact]
    public void Map_WithoutMiddleware_AllocatesOnlyTheDestinationAndTheContext()
    {
        var config = MapperConfiguration.Create(cfg => cfg.AddProfile<FlatProfile>());
        var mapper = config.CreateMapper();
        var source = new FlatSource { First = "a", Second = "b" };

        var mapped = AllocationMeter.BytesPerCall(() => mapper.Map<FlatDestination>(source));
        var destinationAndContext =
            AllocationMeter.BytesPerCall(() => new FlatDestination())
            + AllocationMeter.BytesPerCall(() => ContextWithOneRegistration(config, source));

        mapped.Should().BeLessThanOrEqualTo(destinationAndContext,
            "a no-middleware Execute must not allocate a closure for the pipeline call");
    }

    [Fact]
    public void Map_ToExistingDestinationWithoutMiddleware_AllocatesNoMoreThanItsContext()
    {
        var config = MapperConfiguration.Create(cfg => cfg.AddProfile<FlatProfile>());
        var mapper = config.CreateMapper();
        var source = new FlatSource { First = "a", Second = "b" };
        var destination = new FlatDestination();

        var mapped = AllocationMeter.BytesPerCall(() => mapper.Map(source, destination));
        var context = AllocationMeter.BytesPerCall(() => ContextWithOneRegistration(config, source));

        mapped.Should().BeLessThanOrEqualTo(context,
            "a no-middleware Execute must not allocate a closure for the pipeline call");
    }

    private static MapperContext ContextWithOneRegistration(MapperConfiguration config, FlatSource source)
    {
        var ctx = new MapperContext(config);
        ctx.Register(source, typeof(FlatDestination), source);
        return ctx;
    }

    private sealed class FlatSource
    {
        public string First { get; set; } = "";
        public string Second { get; set; } = "";
    }

    private sealed class FlatDestination
    {
        public string First { get; set; } = "";
        public string Second { get; set; } = "";
    }

    private sealed class FlatProfile : Profile
    {
        public FlatProfile() => CreateMap<FlatSource, FlatDestination>();
    }
}
