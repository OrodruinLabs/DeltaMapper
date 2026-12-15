using DeltaMapper.Runtime;
using FluentAssertions;
using Xunit;

namespace DeltaMapper.IntegrationTests;

/// <summary>A source-generated pair beside a compiled map that reads a per-call value ignores the values.</summary>
public class PerCallValuesGeneratedPairTests
{
    private const int Price = 10;
    private const int Rate = 3;

    public class Stamp { public string Text { get; set; } = ""; }

    public class StampDto { public string Text { get; set; } = ""; }

    public class Crate
    {
        public int Price { get; set; }
        public Stamp? Stamp { get; set; }
    }

    public class CrateDto
    {
        public int Total { get; set; }
        public StampDto? Stamp { get; set; }
    }

    private sealed class CrateProfile : Profile
    {
        public CrateProfile()
            => CreateMap<Crate, CrateDto>()
                .ForMember(d => d.Total, o => o.MapFrom(s => s.Price * ProjectionParameter.Of<int>("rate")));
    }

    private static readonly IMapper Mapper = CreateMapperWithGeneratedStampPair();

    private static IMapper CreateMapperWithGeneratedStampPair()
    {
        GeneratedMapRegistry.Register<Stamp, StampDto>((source, destination) => destination.Text = source.Text + " generated");
        return MapperConfiguration.Create(cfg => cfg.AddProfile<CrateProfile>()).CreateMapper();
    }

    private static IReadOnlyDictionary<string, object?> RateOf(int value) => new Dictionary<string, object?> { ["rate"] = value };

    [Fact]
    public void MapWithParameters_CompiledParentReadsAValueAndTheChildIsGenerated_BothMap()
    {
        var crate = new Crate { Price = Price, Stamp = new Stamp { Text = "fragile" } };

        var dto = Mapper.MapWithParameters<Crate, CrateDto>(crate, RateOf(Rate));

        dto.Total.Should().Be(Price * Rate);
        dto.Stamp!.Text.Should().Be("fragile generated");
    }

    [Fact]
    public void MapWithParameters_GeneratedPairCalledDirectly_IgnoresTheValues()
    {
        var dto = Mapper.MapWithParameters<Stamp, StampDto>(new Stamp { Text = "fragile" }, RateOf(Rate));

        dto.Text.Should().Be("fragile generated");
    }
}
