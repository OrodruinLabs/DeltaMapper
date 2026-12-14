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

    public static TheoryData<string, MapOntoExisting<FlatSource, FlatDestination>> Overloads => new()
    {
        { "Map<TSource, TDestination>(source, destination)", (m, s, d) => m.Map<FlatSource, FlatDestination>(s, d) },
        { "Map<TDestination>(object, destination)", (m, s, d) => m.Map<FlatDestination>((object)s, d) },
        { "Map(object, object)", (m, s, d) => (FlatDestination)m.Map((object)s, (object)d) },
    };

    [Theory]
    [MemberData(nameof(Overloads))]
    public void Map_ToExistingDestinationWithoutMiddleware_AllocatesNothing(
        string overload, MapOntoExisting<FlatSource, FlatDestination> map)
    {
        var mapper = MapperConfiguration.Create(cfg => cfg.AddProfile<FlatProfile>()).CreateMapper();
        var source = new FlatSource { First = "a", Second = "b" };
        var destination = new FlatDestination();

        var bytes = AllocationMeter.BytesPerCall(() => map(mapper, source, destination));

        bytes.Should().Be(0, $"a pair that keeps no state runs on the shared read-only context, no closure and no pipeline: {overload}");
    }

    private static MapperContext ContextWithOneRegistration(MapperConfiguration config, FlatSource source)
    {
        var ctx = new MapperContext(config);
        ctx.Register(source, typeof(FlatDestination), source);
        return ctx;
    }

    public sealed class FlatSource
    {
        public string First { get; set; } = "";
        public string Second { get; set; } = "";
    }

    public sealed class FlatDestination
    {
        public string First { get; set; } = "";
        public string Second { get; set; } = "";
    }

    private sealed class FlatProfile : Profile
    {
        public FlatProfile() => CreateMap<FlatSource, FlatDestination>();
    }
}
