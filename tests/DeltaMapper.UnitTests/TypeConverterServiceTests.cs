using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using Xunit;
using static DeltaMapper.UnitTests.TestMappers;

namespace DeltaMapper.UnitTests;

/// <summary>A type converter built from the provider reads its services; a Func converter stays as it was.</summary>
public class TypeConverterServiceTests
{
    private const string Prefix = "tag";
    private const int TicketNumber = 7;
    private const int ElementCount = 2;
    private const string Converted = "converted";

    private sealed class Parcel { public string? Weight { get; set; } }

    private sealed class ParcelDto { public int Weight { get; set; } = -1; }

    private sealed class Line { public int Number { get; set; } }

    private sealed class LineDto { public string Number { get; set; } = ""; }

    private sealed class Order { public Line Line { get; set; } = new(); }

    private sealed class OrderDto { public LineDto Line { get; set; } = new(); }

    private sealed class Draft { public string? Text { get; set; } }

    private sealed record Slug(string Value);

    private sealed class Entry { public Slug? Text { get; set; } }

    private sealed class Item { public string Sku { get; set; } = ""; }

    private sealed record ItemView(string Sku);

    private sealed class Owner { public string Name { get; set; } = ""; }

    private sealed record OwnerView(string Name);

    private sealed class Shelf
    {
        public List<Item> Items { get; set; } = [];
        public Owner Owner { get; set; } = new();
    }

    private sealed class ShelfView
    {
        public List<ItemView> Items { get; set; } = [];
        public OwnerView Owner { get; set; } = new("");
    }

    private sealed class CountedNumberFormatter : ITypeConverter<int, string>
    {
        public CountedNumberFormatter(ServiceCounter counter) => counter.Built++;

        public string Convert(int source) => source.ToString();
    }

    private sealed class CountedWeightParser : ITypeConverter<string, int>
    {
        public CountedWeightParser(ServiceCounter counter) => counter.Built++;

        public int Convert(string source) => int.Parse(source);
    }

    private sealed class ItemsConverter(ITagger tagger) : ITypeConverter<List<Item>, List<ItemView>>
    {
        public List<ItemView> Convert(List<Item> source) => [new ItemView(tagger.Tag(Converted))];
    }

    private sealed class OwnerConverter(ITagger tagger) : ITypeConverter<Owner, OwnerView>
    {
        public OwnerView Convert(Owner source) => new(tagger.Tag(Converted));
    }

    private static ServiceProvider ProviderWith(Action<IServiceCollection> register)
    {
        var services = new ServiceCollection();
        register(services);
        return services.BuildServiceProvider();
    }

    [Fact]
    public void ServiceConverter_InjectedDependency()
    {
        using var provider = ProviderWith(s => s.AddSingleton<ITagger>(new PrefixTagger(Prefix)).AddTransient<NumberFormatter>());
        var config = ConfigurationFor(
            maps => maps.Add<Ticket, TicketDto>(), cfg => cfg.CreateTypeConverter<int, string, NumberFormatter>());

        var dto = config.CreateMapper(provider).Map<Ticket, TicketDto>(new Ticket { Number = TicketNumber });

        dto.Number.Should().Be($"{Prefix}:{TicketNumber}");
    }

    [Fact]
    public void FuncConverter_UnchangedResults()
    {
        var config = ConfigurationFor(
            maps =>
            {
                maps.Add<Ticket, TicketDto>();
                maps.Add<Draft, Entry>();
            },
            cfg =>
            {
                cfg.CreateTypeConverter<int, string>(number => $"#{number}");
                cfg.CreateTypeConverter<string, Slug>(text => new Slug(text));
            });
        var mapper = config.CreateMapper();

        mapper.Map<Ticket, TicketDto>(new Ticket { Number = TicketNumber }).Number.Should().Be($"#{TicketNumber}");
        mapper.Map<Draft, Entry>(new Draft { Text = "a" }).Text.Should().Be(new Slug("a"));
        mapper.Map<Draft, Entry>(new Draft { Text = null }).Text.Should().BeNull("a null value skips the converter");
    }

    [Fact]
    public void FuncConverter_NullValue_GivesDefaultOfANonNullableTarget()
    {
        var config = ConfigurationFor(
            maps => maps.Add<Parcel, ParcelDto>(), cfg => cfg.CreateTypeConverter<string, int>(int.Parse));

        var dto = config.CreateMapper().Map<Parcel, ParcelDto>(new Parcel { Weight = null });

        dto.Weight.Should().Be(0, "a null value gives default, not a skipped member that keeps its -1");
    }

    [Fact]
    public void ServiceConverter_InAChildMapOfAParentWithoutState_ReadsTheCallsServices()
    {
        using var provider = ProviderWith(s => s.AddSingleton<ITagger>(new PrefixTagger(Prefix)).AddTransient<NumberFormatter>());
        var config = ConfigurationFor(
            maps =>
            {
                maps.Add<Order, OrderDto>();
                maps.Add<Line, LineDto>();
            },
            cfg => cfg.CreateTypeConverter<int, string, NumberFormatter>());

        var dto = config.CreateMapper(provider).Map<Order, OrderDto>(new Order { Line = new Line { Number = TicketNumber } });

        dto.Line.Number.Should().Be($"{Prefix}:{TicketNumber}");
    }

    [Fact]
    public void ServiceConverter_ConvertsANonNullValue_UnderNullSubstitute()
    {
        const int Substitute = 5;
        var counter = new ServiceCounter();
        using var provider = ProviderWith(s => s.AddSingleton(counter).AddTransient<CountedWeightParser>());
        var config = ConfigurationFor(
            maps => maps.Add<Parcel, ParcelDto>().ForMember(d => d.Weight, o => o.NullSubstitute(Substitute)),
            cfg => cfg.CreateTypeConverter<string, int, CountedWeightParser>());
        var mapper = config.CreateMapper(provider);

        mapper.Map<Parcel, ParcelDto>(new Parcel { Weight = "9" }).Weight.Should().Be(9, "a value that is not an int goes through the converter");
        counter.Built.Should().Be(1);
        mapper.Map<Parcel, ParcelDto>(new Parcel { Weight = null }).Weight.Should().Be(Substitute, "a null value takes the substitute");
        counter.Built.Should().Be(1, "the substitute never asks the container for the converter");
    }

    [Fact]
    public void ProjectTo_ProjectsWithoutConverter_AsFunc()
    {
        using var provider = ProviderWith(s => s.AddSingleton<ITagger>(new PrefixTagger(Prefix))
            .AddTransient<ItemsConverter>().AddTransient<OwnerConverter>());
        var config = ConfigurationFor(
            maps =>
            {
                maps.Add<Item, ItemView>();
                maps.Add<Owner, OwnerView>();
                maps.Add<Shelf, ShelfView>();
            },
            cfg =>
            {
                cfg.CreateTypeConverter<List<Item>, List<ItemView>, ItemsConverter>();
                cfg.CreateTypeConverter<Owner, OwnerView, OwnerConverter>();
            });
        var shelf = new Shelf { Items = [new Item { Sku = "a" }], Owner = new Owner { Name = "Ann" } };

        var projected = new[] { shelf }.AsQueryable().Select(config.GetProjection<Shelf, ShelfView>()).Single();
        var mapped = config.CreateMapper(provider).Map<Shelf, ShelfView>(shelf);

        projected.Items.Should().Equal(new ItemView("a"));
        projected.Owner.Should().Be(new OwnerView("Ann"));
        mapped.Items.Should().Equal(new ItemView($"{Prefix}:{Converted}"));
        mapped.Owner.Should().Be(new OwnerView($"{Prefix}:{Converted}"));
    }

    [Fact]
    public void ServiceConverter_OneInstancePerRootCall()
    {
        var counter = new ServiceCounter();
        using var provider = ProviderWith(s => s.AddSingleton(counter).AddTransient<CountedNumberFormatter>());
        var config = ConfigurationFor(
            maps => maps.Add<Ticket, TicketDto>(), cfg => cfg.CreateTypeConverter<int, string, CountedNumberFormatter>());
        var tickets = Enumerable.Range(1, ElementCount).Select(number => new Ticket { Number = number }).ToList();

        var mapped = config.CreateMapper(provider).Map<Ticket, TicketDto>(tickets);

        mapped.Select(dto => dto.Number).Should().Equal(tickets.Select(ticket => ticket.Number.ToString()));
        counter.Built.Should().Be(1, "a list is one root call, so the container is asked once for the converter type");
    }

    [Fact]
    public void ServiceConverter_NullValue_GivesDefaultWithoutResolving()
    {
        var counter = new ServiceCounter();
        using var provider = ProviderWith(s => s.AddSingleton(counter).AddTransient<CountedWeightParser>());
        var config = ConfigurationFor(
            maps => maps.Add<Parcel, ParcelDto>(), cfg => cfg.CreateTypeConverter<string, int, CountedWeightParser>());

        var dto = config.CreateMapper(provider).Map<Parcel, ParcelDto>(new Parcel { Weight = null });

        dto.Weight.Should().Be(0, "a null value gives default, as a Func converter does");
        counter.Built.Should().Be(0, "a null value never asks the container for the converter");
    }

    [Fact]
    public void CreateMapper_WithServiceConverter_ThrowsNamingIt()
    {
        var config = ConfigurationFor(
            maps => maps.Add<Ticket, TicketDto>(), cfg => cfg.CreateTypeConverter<int, string, NumberFormatter>());

        var act = () => config.CreateMapper();

        act.Should().Throw<DeltaMapperException>()
            .WithMessage($"*{nameof(NumberFormatter)}*AddDeltaMapper*CreateMapper(IServiceProvider)*");
    }

    [Fact]
    public void ServiceConverter_RegisteredLast_ReplacesAFuncConverterOfThePair()
    {
        using var provider = ProviderWith(s => s.AddSingleton<ITagger>(new PrefixTagger(Prefix)).AddTransient<NumberFormatter>());
        var config = ConfigurationFor(
            maps => maps.Add<Ticket, TicketDto>(),
            cfg =>
            {
                cfg.CreateTypeConverter<int, string>(number => $"#{number}");
                cfg.CreateTypeConverter<int, string, NumberFormatter>();
            });

        config.CreateMapper(provider).Map<Ticket, TicketDto>(new Ticket { Number = TicketNumber }).Number
            .Should().Be($"{Prefix}:{TicketNumber}");
    }

    [Fact]
    public void FuncConverter_RegisteredLast_ReplacesAServiceConverterOfThePair()
    {
        var config = ConfigurationFor(
            maps => maps.Add<Ticket, TicketDto>(),
            cfg =>
            {
                cfg.CreateTypeConverter<int, string, NumberFormatter>();
                cfg.CreateTypeConverter<int, string>(number => $"#{number}");
            });

        config.CreateMapper().Map<Ticket, TicketDto>(new Ticket { Number = TicketNumber }).Number
            .Should().Be($"#{TicketNumber}", "the pair's last converter wins, so no provider is needed");
    }
}
