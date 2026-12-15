using DeltaMapper.Middleware;
using DeltaMapper.Runtime;
using System.Linq.Expressions;
using FluentAssertions;
using Xunit;
using static DeltaMapper.UnitTests.TestMappers;

namespace DeltaMapper.UnitTests;

/// <summary>A value supplied with a Map or Patch call reaches the lambdas of every map the call runs.</summary>
public class PerCallValuesTests
{
    private const int Rate = 3;
    private const int OtherRate = 5;
    private const int Price = 10;
    private const int ParallelCalls = 2_000;
    private const string Secret = "sk-live-4242";

    private static IReadOnlyDictionary<string, object?> RateOf(object? value)
        => new Dictionary<string, object?> { ["rate"] = value };

    private static readonly MapperConfiguration Config = ConfigurationFor(maps =>
    {
        maps.Add<Item, ItemDto>().ForMember(d => d.Total, o => o.MapFrom(s => s.Price * ProjectionParameter.Of<int>("rate")));
        maps.Add<Cart, CartDto>();
        maps.Add<Note, NoteDto>().ForMember(d => d.Text, o => o.Condition(s => s.IsPublic || ProjectionParameter.Of<bool>("includePrivate")));
        maps.Add<Label, LabelDto>().ForMember(d => d.Text, o => o.MapFrom(s => s.Text + ProjectionParameter.Of<string?>("suffix")));
        maps.Add<Plain, PlainDto>();
        maps.Add<Sole, SoleDto>().ForMember(d => d.Total, o => o.MapFrom(s => s.Price * ProjectionParameter.Of<int>("rate")));
        maps.Add<Holder, HolderDto>();
    });

    private static readonly IMapper Mapper = Config.CreateMapper();

    [Fact]
    public void Map_LambdaReadsAParameter_UsesTheValueOfTheCall()
    {
        var item = new Item { Price = Price };

        Mapper.MapWithParameters<Item, ItemDto>(item, RateOf(Rate)).Total.Should().Be(Price * Rate);
        Mapper.MapWithParameters<Item, ItemDto>(item, RateOf(OtherRate)).Total.Should().Be(Price * OtherRate);
    }

    [Fact]
    public void Map_BySourceTypeAtRuntime_UsesTheValueOfTheCall()
    {
        object item = new Item { Price = Price };

        Mapper.MapWithParameters<ItemDto>(item, RateOf(Rate)).Total.Should().Be(Price * Rate);
    }

    [Fact]
    public void Map_ToAnExistingDestination_UsesTheValueOfTheCall()
    {
        var destination = new ItemDto();

        var result = Mapper.MapWithParameters(new Item { Price = Price }, destination, RateOf(Rate));

        result.Should().BeSameAs(destination);
        destination.Total.Should().Be(Price * Rate);
    }

    [Fact]
    public void Patch_LambdaReadsAParameter_ReportsTheChangeItCauses()
    {
        var destination = new ItemDto { Total = Price };

        var diff = Mapper.Patch(new Item { Price = Price }, destination, RateOf(Rate));

        diff.Result.Total.Should().Be(Price * Rate);
        diff.Changes.Should().ContainSingle(c => c.PropertyName == nameof(ItemDto.Total));
    }

    [Fact]
    public void Map_NestedAndListMaps_ReadTheValueOfTheSameCall()
    {
        var cart = new Cart { Main = new Item { Price = Price }, Items = [new Item { Price = 1 }, new Item { Price = 2 }] };

        var dto = Mapper.MapWithParameters<Cart, CartDto>(cart, RateOf(Rate));

        dto.Main!.Total.Should().Be(Price * Rate);
        dto.Items.Select(i => i.Total).Should().Equal(1 * Rate, 2 * Rate);
    }

    [Fact]
    public void Map_PairReachedByNothingElse_ReadsTheValueOfTheCall()
    {
        var dto = Mapper.MapWithParameters<SoleDto>((object)new Sole { Price = Price }, RateOf(Rate));

        dto.Total.Should().Be(Price * Rate);
    }

    [Fact]
    public void Map_ParentReadsNoParameterButItsOnlyChildDoes_ReachesTheChild()
    {
        var dto = Mapper.MapWithParameters<HolderDto>((object)new Holder { Only = new Sole { Price = Price } }, RateOf(Rate));

        dto.Only!.Total.Should().Be(Price * Rate);
    }

    [Fact]
    public void Map_ListRoot_ReadsTheValueOfTheCall()
    {
        List<Item> items = [new() { Price = 1 }, new() { Price = 2 }];

        var dtos = Mapper.MapWithParameters<List<ItemDto>>(items, RateOf(Rate));

        dtos.Select(i => i.Total).Should().Equal(1 * Rate, 2 * Rate);
    }

    [Theory]
    [InlineData(true, "private")]
    [InlineData(false, "")]
    public void Map_ConditionReadsAParameter_MapsTheMemberOnlyWhenItHolds(bool includePrivate, string expected)
    {
        var parameters = new Dictionary<string, object?> { ["includePrivate"] = includePrivate };

        var dto = Mapper.MapWithParameters<NoteDto>((object)new Note { Text = "private", IsPublic = false }, parameters);

        dto.Text.Should().Be(expected);
    }

    [Fact]
    public void Map_ReferenceParameterSuppliedAsNull_ReadsNull()
    {
        var dto = Mapper.MapWithParameters<Label, LabelDto>(new Label { Text = "a" }, new Dictionary<string, object?> { ["suffix"] = null });

        dto.Text.Should().Be("a");
    }

    [Fact]
    public void Map_MapThatReadsNoParameter_IgnoresTheValuesSupplied()
    {
        var dto = Mapper.MapWithParameters<Plain, PlainDto>(new Plain { Id = 7 }, RateOf(Rate));

        dto.Id.Should().Be(7);
    }

    [Fact]
    public void Map_ParameterMissing_NamesItAndItsType()
    {
        var map = () => Mapper.MapWithParameters<Item, ItemDto>(new Item(), new Dictionary<string, object?>());

        map.Should().Throw<DeltaMapperException>().WithMessage("The call needs the parameter 'rate' (Int32); supply it.");
    }

    [Fact]
    public void Map_ParameterOfAnotherType_NamesItAndNotTheValue()
    {
        var map = () => Mapper.MapWithParameters<Item, ItemDto>(new Item(), RateOf(Secret));

        var thrown = map.Should().Throw<DeltaMapperException>().WithMessage("*'rate'*Int32*String*").Which;
        thrown.ToString().Should().NotContain(Secret);
    }

    [Fact]
    public void Map_NullForAValueTypeParameter_NamesItAndNotTheValue()
    {
        var map = () => Mapper.MapWithParameters<Item, ItemDto>(new Item(), RateOf(null));

        map.Should().Throw<DeltaMapperException>().WithMessage("*'rate'*null*");
    }

    [Fact]
    public void Map_WithoutParametersAMapThatReadsOne_ThrowsNotSupportedNamingIt()
    {
        var map = () => Mapper.Map<Item, ItemDto>(new Item());

        map.Should().Throw<NotSupportedException>().WithMessage("*'rate'*MapWithParameters or Patch*");
    }

    [Fact]
    public void Map_ParameterNamedByAVariable_StillThrowsNotSupportedWhenTheCallRuns()
    {
        var name = "rate";
        var mapper = ConfigurationFor(maps => maps.Add<Item, ItemDto>()
            .ForMember(d => d.Total, o => o.MapFrom(s => s.Price * ProjectionParameter.Of<int>(name)))).CreateMapper();

        var map = () => mapper.MapWithParameters<Item, ItemDto>(new Item(), RateOf(Rate));

        map.Should().Throw<NotSupportedException>().WithMessage("*'rate'*evaluated directly*constant name*");
    }

    [Fact]
    public void Map_ParametersNull_Throws()
    {
        var item = new Item();
        var none = (IReadOnlyDictionary<string, object?>)null!;

        ((Action)(() => Mapper.MapWithParameters<Item, ItemDto>(item, none))).Should().Throw<ArgumentNullException>();
        ((Action)(() => Mapper.MapWithParameters<ItemDto>((object)item, none))).Should().Throw<ArgumentNullException>();
        ((Action)(() => Mapper.MapWithParameters(item, new ItemDto(), none))).Should().Throw<ArgumentNullException>();
        ((Action)(() => Mapper.Patch(item, new ItemDto(), none))).Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void Map_ManyThreadsWithDifferentValues_GivesEveryCallItsOwn()
    {
        var results = new int[ParallelCalls];

        Parallel.For(0, ParallelCalls, i => results[i] = Mapper.MapWithParameters<Item, ItemDto>(new Item { Price = 1 }, RateOf(i)).Total);

        results.Should().Equal(Enumerable.Range(0, ParallelCalls));
    }

    [Fact]
    public void Map_WithMiddleware_StillReadsTheValueOfTheCall()
    {
        var mapper = ConfigurationFor(
            maps => maps.Add<Item, ItemDto>().ForMember(d => d.Total, o => o.MapFrom(s => s.Price * ProjectionParameter.Of<int>("rate"))),
            cfg => cfg.Use<PassThroughMiddleware>()).CreateMapper();

        mapper.MapWithParameters<Item, ItemDto>(new Item { Price = Price }, RateOf(Rate)).Total.Should().Be(Price * Rate);
        mapper.MapWithParameters(new Item { Price = Price }, new ItemDto(), RateOf(Rate)).Total.Should().Be(Price * Rate);
    }

    [Fact]
    public void Map_WithAResolverFromTheProvider_ServesBothInOneCall()
    {
        var provider = new FixedServiceProvider(new TagResolver(new PrefixTagger("tag")));
        var mapper = ConfigurationFor(maps => maps.Add<Widget, WidgetDto>()
            .ForMember(d => d.Tag, o => o.MapFrom<TagResolver, string>())
            .ForMember(d => d.Name, o => o.MapFrom(s => s.Name + ProjectionParameter.Of<string>("suffix"))))
            .CreateMapper(provider);

        var dto = mapper.MapWithParameters<Widget, WidgetDto>(new Widget { Name = "w" }, new Dictionary<string, object?> { ["suffix"] = "!" });

        dto.Name.Should().Be("w!");
        dto.Tag.Should().Be("tag:w");
    }

    [Fact]
    public void Patch_ParameterMissing_NamesTheParameterAndTheCall()
    {
        var patch = () => Mapper.Patch(new Item(), new ItemDto(), new Dictionary<string, object?>());

        patch.Should().Throw<DeltaMapperException>().WithMessage("The call needs the parameter 'rate' (Int32); supply it.");
    }

    [Fact]
    public void Patch_ParameterOfAnotherType_NamesItAndNotTheValue()
    {
        var patch = () => Mapper.Patch(new Item(), new ItemDto(), RateOf(Secret));

        var thrown = patch.Should().Throw<DeltaMapperException>().WithMessage("*'rate'*Int32*String*").Which;
        thrown.ToString().Should().NotContain(Secret);
    }

    [Fact]
    public void Map_ProviderWithoutParametersAMapThatReadsOne_ThrowsNotSupportedNamingIt()
    {
        var mapper = ConfigurationFor(maps => maps.Add<Widget, WidgetDto>()
            .ForMember(d => d.Tag, o => o.MapFrom<TagResolver, string>())
            .ForMember(d => d.Name, o => o.MapFrom(s => s.Name + ProjectionParameter.Of<string>("suffix"))))
            .CreateMapper(new FixedServiceProvider(new TagResolver(new PrefixTagger("tag"))));

        var map = () => mapper.Map<Widget, WidgetDto>(new Widget { Name = "w" });

        map.Should().Throw<NotSupportedException>().WithMessage("*'suffix'*MapWithParameters or Patch*");
    }

    [Fact]
    public void Map_OnlyTheDerivedMapReadsAParameter_ItReachesTheDerivedMap()
    {
        var mapper = MapperFor(maps =>
        {
            maps.Add<Animal, AnimalDto>().Include<Dog, DogDto>();
            maps.Add<Dog, DogDto>().ForMember(d => d.Scaled, o => o.MapFrom(s => s.Weight * ProjectionParameter.Of<int>("rate")));
        });

        var dto = mapper.MapWithParameters<AnimalDto>((object)new Dog { Weight = Price }, RateOf(Rate));

        dto.Should().BeOfType<DogDto>().Which.Scaled.Should().Be(Price * Rate);
    }

    [Fact]
    public void Map_OnlyTheBaseMapReadsAParameter_TheDerivedMapReadsItToo()
    {
        var mapper = MapperFor(maps =>
        {
            maps.Add<Animal, AnimalDto>()
                .ForMember(d => d.Scaled, o => o.MapFrom(s => s.Weight * ProjectionParameter.Of<int>("rate")))
                .Include<Dog, DogDto>();
            maps.Add<Dog, DogDto>();
        });

        var dto = mapper.MapWithParameters<AnimalDto>((object)new Dog { Weight = Price }, RateOf(Rate));

        dto.Should().BeOfType<DogDto>().Which.Scaled.Should().Be(Price * Rate);
    }

    [Fact]
    public void Map_InterfaceTypedMemberWhoseInstanceMapReadsAParameter_ReachesTheInstanceMap()
    {
        var mapper = MapperFor(maps =>
        {
            maps.Add<Kiosk, KioskDto>();
            maps.Add<Booth, BoothDto>().ForMember(d => d.Fee, o => o.MapFrom(s => s.Seats * ProjectionParameter.Of<int>("rate")));
        });

        var dto = mapper.MapWithParameters<Kiosk, KioskDto>(new Kiosk { Booth = new Booth { Seats = Price } }, RateOf(Rate));

        dto.Booth!.Fee.Should().Be(Price * Rate);
    }

    public static TheoryData<string, Expression<Func<Basket, int>>, int?> NestedAndHelperReads => new()
    {
        { "nested lambda", s => s.Prices.Count(p => p > ProjectionParameter.Of<int>("min")), 2 },
        { "static helper", s => s.Prices.Count(p => p > MinimumPrice()), null },
    };

    private static int MinimumPrice() => ProjectionParameter.Of<int>("min");

    [Theory]
    [MemberData(nameof(NestedAndHelperReads))]
    public void Map_ParameterReadInsideTheLambda_IsSeenOnlyWhereTheLambdaItselfReadsIt(
        string where, Expression<Func<Basket, int>> reads, int? expected)
    {
        var mapper = ConfigurationFor(maps => maps.Add<Basket, BasketDto>().ForMember(d => d.Count, o => o.MapFrom(reads))).CreateMapper();
        var basket = new Basket { Prices = [1, 5, 9] };
        var minimum = new Dictionary<string, object?> { ["min"] = 3 };

        var map = () => mapper.MapWithParameters<Basket, BasketDto>(basket, minimum).Count;

        if (expected is { } count)
            map().Should().Be(count, where);
        else
            map.Should().Throw<NotSupportedException>(where).WithMessage("*evaluated directly*");
    }

    [Theory]
    [InlineData(null)]
    [InlineData(4)]
    public void Map_NullableParameter_TakesNullAndAValue(int? cap)
    {
        var mapper = ConfigurationFor(maps => maps.Add<Basket, BasketDto>()
            .ForMember(d => d.Cap, o => o.MapFrom(s => ProjectionParameter.Of<int?>("cap")))).CreateMapper();

        var dto = mapper.MapWithParameters<Basket, BasketDto>(new Basket(), new Dictionary<string, object?> { ["cap"] = cap });

        dto.Cap.Should().Be(cap);
    }

    [Fact]
    public void Map_SameLambdaInProjectTo_GivesTheSameValue()
    {
        IQueryable<Item> query = new[] { new Item { Price = Price } }.AsQueryable();

        var projected = Mapper.ProjectTo<Item, ItemDto>(query, RateOf(Rate)).Single();

        projected.Total.Should().Be(Mapper.MapWithParameters<Item, ItemDto>(query.Single(), RateOf(Rate)).Total);
    }

    [Fact]
    public void Map_ToAnExistingReadOnlyDictionary_FillsAndReturnsThatInstance()
    {
        var mapper = MapperFor(maps => maps.Add<Plain, IReadOnlyDictionary<string, object?>>()
            .ConstructUsing(_ => new Dictionary<string, object?>())
            .AfterMap((s, d) => ((Dictionary<string, object?>)d)["id"] = s.Id));
        var existing = new Dictionary<string, object?>();
        IReadOnlyDictionary<string, object?> destination = existing;

        var result = mapper.Map<Plain, IReadOnlyDictionary<string, object?>>(new Plain { Id = 7 }, destination);

        result.Should().BeSameAs(destination);
        existing.Should().Contain("id", 7);
    }

    [Fact]
    public void Map_ToANewlyConstructedDestination_BindsToTheDestinationOverload()
    {
        var result = Mapper.Map<Plain, PlainDto>(new Plain { Id = 7 }, new());

        result.Id.Should().Be(7);
    }

    private class Animal { public int Weight { get; set; } }

    private sealed class Dog : Animal { }

    private class AnimalDto { public int Scaled { get; set; } }

    private sealed class DogDto : AnimalDto { }

    private interface IBooth { int Seats { get; } }

    private sealed class Booth : IBooth { public int Seats { get; set; } }

    private sealed class BoothDto { public int Fee { get; set; } }

    private sealed class Kiosk { public IBooth? Booth { get; set; } }

    private sealed class KioskDto { public BoothDto? Booth { get; set; } }

    public sealed class Basket { public List<int> Prices { get; set; } = []; }

    private sealed class BasketDto { public int Count { get; set; } public int? Cap { get; set; } }

    private sealed class Item { public int Price { get; set; } }

    private sealed class ItemDto { public int Total { get; set; } }

    private sealed class Sole { public int Price { get; set; } }

    private sealed class SoleDto { public int Total { get; set; } }

    private sealed class Holder { public Sole? Only { get; set; } }

    private sealed class HolderDto { public SoleDto? Only { get; set; } }

    private sealed class Cart { public Item? Main { get; set; } public List<Item> Items { get; set; } = []; }

    private sealed class CartDto { public ItemDto? Main { get; set; } public List<ItemDto> Items { get; set; } = []; }

    private sealed class Note { public string Text { get; set; } = ""; public bool IsPublic { get; set; } }

    private sealed class NoteDto { public string Text { get; set; } = ""; }

    private sealed class Label { public string Text { get; set; } = ""; }

    private sealed class LabelDto { public string Text { get; set; } = ""; }

    private sealed class Plain { public int Id { get; set; } }

    private sealed class PlainDto { public int Id { get; set; } }
}
