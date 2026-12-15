using System.Globalization;
using DeltaMapper.Configuration;
using FluentAssertions;
using Xunit;
using static DeltaMapper.UnitTests.TestMappers;

namespace DeltaMapper.UnitTests;

/// <summary>List items and dictionary values convert as they are, by a map, a converter, then the table.</summary>
public class SimpleConversionElementTests
{
    public enum Level { Low, High }

    public struct Pt { public int X { get; set; } }

    public struct PtDto { public int X { get; set; } }

    public class Items<T> { public List<T>? Values { get; set; } }

    public class Lookup<TValue> { public Dictionary<string, TValue>? Values { get; set; } }

    public class KeyedLookup<TKey> where TKey : notnull { public Dictionary<TKey, string>? Values { get; set; } }

    public class ArrayItems<T> { public T[]? Values { get; set; } }

    private static IMapper MapperWith<TSource, TDestination>(
        Action<MapperConfigurationBuilder>? configure = null, bool convertSimpleTypes = true, Action<MapsProfile>? more = null)
        => ConfigurationFor(maps =>
        {
            maps.Add<TSource, TDestination>();
            more?.Invoke(maps);
        }, cfg =>
        {
            if (convertSimpleTypes)
                cfg.ConvertSimpleTypes();
            configure?.Invoke(cfg);
        }).CreateMapper();

    private static List<TDestination>? ConvertList<TSource, TDestination>(
        List<TSource> values, Action<MapperConfigurationBuilder>? configure = null, bool convertSimpleTypes = true)
        => MapperWith<Items<TSource>, Items<TDestination>>(configure, convertSimpleTypes)
            .Map<Items<TDestination>>(new Items<TSource> { Values = values }).Values;

    [Fact]
    public void Map_converts_each_item_of_a_list_with_the_table()
    {
        ConvertList<Level, string>([Level.High, Level.Low]).Should().Equal("High", "Low");
        ConvertList<string, int>(["1", "-2"]).Should().Equal(1, -2);
        ConvertList<int?, string>([5, null]).Should().Equal("5", null);
        ConvertList<int, long>([1, 2]).Should().Equal(1L, 2L);
    }

    [Fact]
    public void Map_converts_a_list_of_numbers_to_text_the_same_under_every_culture()
    {
        var saved = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("de-DE");
        try
        {
            ConvertList<double, string>([1234.5]).Should().Equal("1234.5");
        }
        finally
        {
            CultureInfo.CurrentCulture = saved;
        }
    }

    [Fact]
    public void Map_converts_an_array_into_a_list_and_a_list_into_an_array()
    {
        MapperWith<ArrayItems<string>, Items<int>>().Map<Items<int>>(new ArrayItems<string> { Values = ["7"] }).Values
            .Should().Equal(7);
        MapperWith<Items<int>, ArrayItems<string>>().Map<ArrayItems<string>>(new Items<int> { Values = [7] }).Values
            .Should().Equal("7");
    }

    [Fact]
    public void Map_converts_the_values_of_a_dictionary_and_not_its_keys()
    {
        var mapper = MapperWith<Lookup<string>, Lookup<int>>();

        mapper.Map<Lookup<int>>(new Lookup<string> { Values = new() { ["a"] = "1" } }).Values
            .Should().Equal(new Dictionary<string, int> { ["a"] = 1 });

        var keys = MapperWith<KeyedLookup<int>, KeyedLookup<string>>();
        var act = () => keys.Map<KeyedLookup<string>>(new KeyedLookup<int> { Values = new() { [1] = "x" } });
        act.Should().Throw<DeltaMapperException>().WithMessage("No mapping registered from 'Int32' to 'String'*");
    }

    [Fact]
    public void Map_throws_for_an_item_that_does_not_convert_and_names_the_member_not_the_value()
    {
        var act = () => ConvertList<string, int>(["SECRET"]);

        act.Should().Throw<DeltaMapperException>()
            .WithMessage("Cannot map a value of member 'Values'. The text is not a valid 'Int32'.")
            .Which.InnerException.Should().BeNull();
    }

    [Fact]
    public void Map_throws_for_a_null_item_into_a_non_nullable_element()
    {
        var act = () => ConvertList<string?, int>(["1", null]);

        act.Should().Throw<DeltaMapperException>()
            .WithMessage("Cannot map a value of member 'Values'. A null element cannot map to non-nullable type 'Int32'.");
        ConvertList<string?, int?>(["1", null]).Should().Equal(1, null);
    }

    [Fact]
    public void Map_names_a_generic_struct_item_as_C_sharp_writes_it()
    {
        var act = () => ConvertList<string?, KeyValuePair<string, int>>(
            [null], cfg => cfg.CreateTypeConverter<string, KeyValuePair<string, int>>(text => new(text, 1)));

        act.Should().Throw<DeltaMapperException>().WithMessage(
            "Cannot map a value of member 'Values'. A null element cannot map to non-nullable type 'KeyValuePair<String, Int32>'.");
    }

    [Fact]
    public void Map_converts_a_list_without_the_option_only_through_a_registered_converter()
    {
        var withoutConverter = () => ConvertList<Level, string>([Level.High], convertSimpleTypes: false);
        var withConverter = ConvertList<Level, string>(
            [Level.High], cfg => cfg.CreateTypeConverter<Level, string>(level => $"level-{(int)level}"), convertSimpleTypes: false);

        withoutConverter.Should().Throw<DeltaMapperException>().WithMessage("No mapping registered from 'Level' to 'String'*");
        withConverter.Should().Equal("level-1");
    }

    [Fact]
    public void A_registered_converter_wins_over_the_table_for_an_item_and_serves_its_nullable()
    {
        void Register(MapperConfigurationBuilder cfg) => cfg.CreateTypeConverter<Level, string>(level => $"level-{(int)level}");

        ConvertList<Level, string>([Level.Low], Register).Should().Equal("level-0");
        ConvertList<Level?, string>([Level.High, null], Register).Should().Equal("level-1", null);
    }

    [Fact]
    public void A_registered_map_wins_over_a_converter_for_an_item()
    {
        var mapper = MapperWith<Items<Pt>, Items<PtDto>>(
            cfg => cfg.CreateTypeConverter<Pt, PtDto>(_ => new PtDto { X = -1 }),
            more: maps => maps.Add<Pt, PtDto>());

        mapper.Map<Items<PtDto>>(new Items<Pt> { Values = [new Pt { X = 4 }] }).Values!.Select(p => p.X).Should().Equal(4);
    }

    [Fact]
    public void Map_converts_a_MapFrom_list()
    {
        var mapper = ConfigurationFor(
            maps => maps.Add<Items<string>, Items<int>>().ForMember(d => d.Values, o => o.MapFrom(s => s.Values)),
            cfg => cfg.ConvertSimpleTypes()).CreateMapper();

        mapper.Map<Items<int>>(new Items<string> { Values = ["3"] }).Values.Should().Equal(3);
    }

    [Fact]
    public void Validation_agrees_with_Map_about_which_items_convert()
    {
        var convertible = ConfigurationFor(maps => maps.Add<Items<string>, Items<int>>(), cfg => cfg.ConvertSimpleTypes());
        var omitted = ConfigurationFor(maps => maps.Add<Items<double>, Items<int>>(), cfg => cfg.ConvertSimpleTypes());
        var withoutOption = ConfigurationFor(maps => maps.Add<Items<string>, Items<int>>());

        var passes = () => convertible.AssertConfigurationIsValid(ValidationRules.MissingNestedMaps);
        var reportsOmitted = () => omitted.AssertConfigurationIsValid(ValidationRules.MissingNestedMaps);
        var reportsWithoutOption = () => withoutOption.AssertConfigurationIsValid(ValidationRules.MissingNestedMaps);

        passes.Should().NotThrow();
        reportsOmitted.Should().Throw<DeltaMapperException>();
        reportsWithoutOption.Should().Throw<DeltaMapperException>();
    }
}
