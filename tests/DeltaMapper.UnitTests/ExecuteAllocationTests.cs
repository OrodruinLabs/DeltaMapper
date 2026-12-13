using DeltaMapper.Runtime;
using FluentAssertions;
using Xunit;

namespace DeltaMapper.UnitTests;

public class ExecuteAllocationTests
{
    private const int WarmupCalls = 1_000;
    private const int MeasuredCalls = 10_000;

    [Fact]
    public void Map_WithoutMiddleware_AllocatesOnlyTheDestinationAndTheContext()
    {
        var config = MapperConfiguration.Create(cfg => cfg.AddProfile<FlatProfile>());
        var mapper = config.CreateMapper();
        var source = new FlatSource { First = "a", Second = "b" };

        var mapped = BytesPerCall(() => mapper.Map<FlatDestination>(source));
        var destinationAndContext =
            BytesPerCall(() => new FlatDestination())
            + BytesPerCall(() => ContextWithOneRegistration(config, source));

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

        var mapped = BytesPerCall(() => mapper.Map(source, destination));
        var context = BytesPerCall(() => ContextWithOneRegistration(config, source));

        mapped.Should().BeLessThanOrEqualTo(context,
            "a no-middleware Execute must not allocate a closure for the pipeline call");
    }

    private static MapperContext ContextWithOneRegistration(MapperConfiguration config, FlatSource source)
    {
        var ctx = new MapperContext(config);
        ctx.Register(source, typeof(FlatDestination), source);
        return ctx;
    }

    private static long BytesPerCall(Func<object> call)
    {
        for (var i = 0; i < WarmupCalls; i++)
            call();

        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var i = 0; i < MeasuredCalls; i++)
            call();
        var after = GC.GetAllocatedBytesForCurrentThread();

        return (after - before) / MeasuredCalls;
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
