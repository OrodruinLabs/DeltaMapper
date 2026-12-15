using System.Diagnostics;
using DeltaMapper.OpenTelemetry;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace DeltaMapper.IntegrationTests;

public class MergedTracingSource { public int Id { get; set; } }

public class MergedTracingDest { public int Id { get; set; } }

public class MergedTracingOtherSource { public int Id { get; set; } }

public class MergedTracingOtherDest { public int Id { get; set; } }

/// <summary>Two modules that each call AddMapperTracing produce one span per map, not two.</summary>
public class TracingMergedRegistrationTests
{
    private sealed class FirstModule : Profile
    {
        public FirstModule() => CreateMap<MergedTracingSource, MergedTracingDest>();
    }

    private sealed class SecondModule : Profile
    {
        public SecondModule() => CreateMap<MergedTracingOtherSource, MergedTracingOtherDest>();
    }

    [Fact]
    public void TwoModulesAddingTracing_EmitOneSpanPerMap()
    {
        var spans = new List<Activity>();
        using var listener = new ActivityListener
        {
            ShouldListenTo = source => source.Name == "DeltaMapper",
            Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllData,
            ActivityStopped = span => { lock (spans) spans.Add(span); }
        };
        ActivitySource.AddActivityListener(listener);
        var services = new ServiceCollection();
        services.AddDeltaMapper(cfg => cfg.AddMapperTracing().AddProfile<FirstModule>());
        services.AddDeltaMapper(cfg => cfg.AddMapperTracing().AddProfile<SecondModule>());
        using var provider = services.BuildServiceProvider();
        var mapper = provider.GetRequiredService<IMapper>();

        mapper.Map<MergedTracingSource, MergedTracingDest>(new MergedTracingSource { Id = 1 });
        mapper.Map<MergedTracingOtherSource, MergedTracingOtherDest>(new MergedTracingOtherSource { Id = 2 });

        lock (spans)
        {
            spans.Where(span => span.OperationName == "Map MergedTracingSource -> MergedTracingDest").Should().ContainSingle();
            spans.Where(span => span.OperationName == "Map MergedTracingOtherSource -> MergedTracingOtherDest").Should().ContainSingle();
        }
    }
}
