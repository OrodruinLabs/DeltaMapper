using DeltaMapper.Runtime;
using FluentAssertions;
using Xunit;
using static DeltaMapper.UnitTests.TestMappers;

namespace DeltaMapper.UnitTests;

/// <summary>A proxy's collection navigation is never read, and the destination keeps what it held.</summary>
public class SkipNullProxySourceTests
{
    public class LineForm { public string? Text { get; set; } }
    public class LineCard { public string? Text { get; set; } = "old"; }

    public class CountingBasket
    {
        public int Reads { get; private set; }
        public string? Name { get; set; }
        public List<LineForm>? Lines { get => Read(_lines); set => _lines = value; }
        public ICollection<string>? Labels { get => Read(_labels); set => _labels = value; }

        private List<LineForm>? _lines = [new LineForm { Text = "new" }];
        private ICollection<string>? _labels = new List<string> { "new" };

        private T Read<T>(T value)
        {
            Reads++;
            return value;
        }
    }

    public class BasketCard
    {
        public string? Name { get; set; } = "old";
        public List<LineCard>? Lines { get; set; } = [new LineCard()];
        public List<string>? Labels { get; set; } = ["old"];
    }

    public record SealedBasket(string? Name)
    {
        public List<LineCard>? Lines { get; init; }
        public List<string>? Labels { get; init; }
    }

    private static MapperConfiguration Config<TDestination>()
        => ConfigurationFor(
            p =>
            {
                p.Add<CountingBasket, TDestination>();
                p.Add<LineForm, LineCard>();
            },
            cfg => cfg.SkipNullSourceMembers());

    private static object MapAsProxy<TDestination>(MapperConfiguration config, CountingBasket source, TDestination existing)
        where TDestination : class
        => config.Execute(
            source, typeof(CountingBasket), typeof(TDestination), new MapperContext(config) { IsProxyMapping = true }, existing);

    [Fact]
    public void Map_ProxyCollections_AreNotReadAndTheDestinationKeepsItsLists()
    {
        var source = new CountingBasket { Name = "Bea" };
        var existing = new BasketCard();
        var oldLines = existing.Lines;

        var result = (BasketCard)MapAsProxy(Config<BasketCard>(), source, existing);

        source.Reads.Should().Be(0, "reading a proxy's navigation can run a query");
        result.Name.Should().Be("Bea");
        result.Lines.Should().BeSameAs(oldLines);
        result.Labels.Should().Equal("old");
    }

    [Fact]
    public void Map_ProxyCollectionsOntoAConstructedDestination_AreNotReadAndKeepThePassedLists()
    {
        var source = new CountingBasket { Name = "Bea" };
        var passed = new SealedBasket("Ann") { Lines = [new LineCard()], Labels = ["old"] };

        var result = (SealedBasket)MapAsProxy(Config<SealedBasket>(), source, passed);

        source.Reads.Should().Be(0);
        result.Name.Should().Be("Bea");
        result.Lines.Should().BeSameAs(passed.Lines, "the new instance takes the passed lists, not nothing");
        result.Labels.Should().BeSameAs(passed.Labels);
    }
}
