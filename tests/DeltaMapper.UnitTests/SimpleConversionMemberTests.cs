using DeltaMapper.Configuration;
using FluentAssertions;
using Xunit;
using static DeltaMapper.UnitTests.TestMappers;

namespace DeltaMapper.UnitTests;

/// <summary>How ConvertSimpleTypes treats nulls, converters, other kinds of member and an unset option.</summary>
public class SimpleConversionMemberTests
{
    public enum Level { Low, High }

    public class Holder<T> { public T? Value { get; set; } }

    public class Customer
    {
        public int Age { get; set; }
        public string? Code { get; set; }
    }

    public class Order
    {
        public Customer? Customer { get; set; }
        public int Count { get; set; }
    }

    public class OrderDto
    {
        public string? CustomerAge { get; set; }
        public int CustomerCode { get; set; }
        public string? Total { get; set; }
    }

    public class Form { public string? Age { get; set; } }

    public class Card { public int Age { get; set; } = 30; }

    public record Labelled(string Value);

    private static IMapper MapperWith<TSource, TDestination>(Action<MapperConfigurationBuilder>? configure = null, bool convertSimpleTypes = true)
        => ConfigurationFor(maps => maps.Add<TSource, TDestination>(), cfg =>
        {
            if (convertSimpleTypes)
                cfg.ConvertSimpleTypes();
            configure?.Invoke(cfg);
        }).CreateMapper();

    private static TDestination? Convert<TSource, TDestination>(TSource? value, Action<MapperConfigurationBuilder>? configure = null)
        => MapperWith<Holder<TSource>, Holder<TDestination>>(configure)
            .Map<Holder<TSource>, Holder<TDestination>>(new Holder<TSource> { Value = value }).Value;

    [Fact]
    public void Map_gives_null_for_a_null_into_a_nullable_or_a_string()
    {
        Convert<int?, string>(null).Should().BeNull();
        Convert<string, int?>(null).Should().BeNull();
        Convert<Level?, string>(null).Should().BeNull();
    }

    [Fact]
    public void Map_gives_default_for_a_null_into_a_value_type()
    {
        Convert<string, int>(null).Should().Be(0);
        Convert<string, DateOnly>(null).Should().Be(default(DateOnly));
    }

    [Fact]
    public void Map_does_not_take_an_empty_string_for_null()
    {
        var act = () => Convert<string, int?>("");

        act.Should().Throw<DeltaMapperException>().WithMessage("*not a valid 'Int32'*");
    }

    [Fact]
    public void Map_throws_for_a_null_text_into_a_non_nullable_enum()
    {
        var act = () => Convert<string, Level>(null);

        act.Should().Throw<DeltaMapperException>()
            .WithMessage("Cannot map null enum value to non-nullable member 'Value' of type 'Level'.");
    }

    [Fact]
    public void Map_throws_for_a_null_number_into_a_non_nullable_enum()
    {
        var act = () => Convert<int?, Level>(null);

        act.Should().Throw<DeltaMapperException>()
            .WithMessage("Cannot map null enum value to non-nullable member 'Value' of type 'Level'.");
    }

    [Fact]
    public void SkipNullSourceMembers_acts_before_the_conversion()
    {
        var mapper = MapperWith<Form, Card>(cfg => cfg.SkipNullSourceMembers());
        var existing = new Card();

        mapper.Map(new Form { Age = null }, existing).Age.Should().Be(30, "a null text is skipped, not turned into 0");
        mapper.Map(new Form { Age = "41" }, existing).Age.Should().Be(41);
    }

    [Fact]
    public void Without_SkipNullSourceMembers_a_null_text_gives_default_over_the_old_value()
    {
        var mapper = MapperWith<Form, Card>();

        mapper.Map(new Form { Age = null }, new Card()).Age.Should().Be(0);
    }

    [Fact]
    public void A_registered_converter_wins_over_the_table_for_the_member_and_for_its_nullable()
    {
        void Register(MapperConfigurationBuilder cfg) => cfg.CreateTypeConverter<Level, string>(level => $"level-{(int)level}");

        Convert<Level, string>(Level.High, Register).Should().Be("level-1");
        Convert<Level?, string>(Level.High, Register).Should().Be("level-1", "the converter serves the nullable too");
        Convert<Level?, string>(null, Register).Should().BeNull();
    }

    [Fact]
    public void A_registered_converter_into_a_nullable_destination_wins_over_the_table()
    {
        void Register(MapperConfigurationBuilder cfg) => cfg.CreateTypeConverter<string, Level>(_ => Level.Low);

        Convert<string, Level?>("High", Register).Should().Be(Level.Low);
    }

    [Fact]
    public void Today_s_conversions_still_come_before_the_table()
    {
        Convert<int, long>(7, cfg => cfg.CreateTypeConverter<int, long>(_ => -1)).Should().Be(7, "widening ranks above a converter");
    }

    [Fact]
    public void Map_leaves_a_pair_the_table_omits_as_it_did_on_1_5_0()
    {
        Convert<double, int>(1.5).Should().Be(0);
        Convert<bool, int>(true).Should().Be(0);
        Convert<DateTime, DateTimeOffset>(new DateTime(2024, 5, 1)).Should().Be(default(DateTimeOffset));
        Convert<DateTime, DateOnly>(new DateTime(2024, 5, 1)).Should().Be(default(DateOnly));
    }

    [Fact]
    public void Map_converts_nothing_without_the_option()
    {
        var mapper = MapperWith<Holder<string>, Holder<int>>(convertSimpleTypes: false);

        mapper.Map<Holder<string>, Holder<int>>(new Holder<string> { Value = "42" }).Value.Should().Be(0);
    }

    [Fact]
    public void Validation_reports_the_pairs_Map_cannot_convert_and_none_it_can()
    {
        var convertible = ConfigurationFor(maps => maps.Add<Holder<string>, Holder<int>>(), cfg => cfg.ConvertSimpleTypes());
        var omitted = ConfigurationFor(maps => maps.Add<Holder<double>, Holder<int>>(), cfg => cfg.ConvertSimpleTypes());

        var passes = () => convertible.AssertConfigurationIsValid(ValidationRules.IncompatibleMemberTypes);
        var reports = () => omitted.AssertConfigurationIsValid(ValidationRules.IncompatibleMemberTypes);

        passes.Should().NotThrow();
        reports.Should().Throw<DeltaMapperException>().WithMessage("*no conversion from 'Double' to 'Int32'*");
    }

    [Fact]
    public void Validation_still_reports_the_pair_without_the_option()
    {
        var config = ConfigurationFor(maps => maps.Add<Holder<string>, Holder<int>>());

        var act = () => config.AssertConfigurationIsValid(ValidationRules.IncompatibleMemberTypes);

        act.Should().Throw<DeltaMapperException>().WithMessage("*no conversion from 'String' to 'Int32'*");
    }

    [Fact]
    public void Map_converts_a_flattened_leaf_and_a_MapFrom_result()
    {
        var mapper = ConfigurationFor(
            maps => maps.Add<Order, OrderDto>().ForMember(d => d.Total, o => o.MapFrom(s => s.Count)),
            cfg => cfg.ConvertSimpleTypes()).CreateMapper();

        var full = mapper.Map<OrderDto>(new Order { Customer = new Customer { Age = 41, Code = "7" }, Count = 3 });
        var noCustomer = mapper.Map<OrderDto>(new Order { Count = 3 });
        var noCode = mapper.Map<OrderDto>(new Order { Customer = new Customer { Age = 41 } });

        full.CustomerAge.Should().Be("41");
        full.CustomerCode.Should().Be(7);
        full.Total.Should().Be("3");
        noCustomer.CustomerAge.Should().BeNull();
        noCustomer.CustomerCode.Should().Be(0, "a null leaf into a value type assigns nothing");
        noCode.CustomerCode.Should().Be(0);
    }

    [Fact]
    public void Map_converts_into_a_constructor_parameter()
    {
        var mapper = MapperWith<Holder<int>, Labelled>();

        mapper.Map<Labelled>(new Holder<int> { Value = 5 }).Value.Should().Be("5");
    }

    [Fact]
    public void Validation_reports_a_converted_pair_that_ProjectTo_cannot_run()
    {
        var config = ConfigurationFor(maps => maps.Add<Holder<string>, Holder<int>>(), cfg => cfg.ConvertSimpleTypes());

        var act = () => config.AssertConfigurationIsValid(ValidationRules.ProjectionDiffersFromMap);

        act.Should().Throw<DeltaMapperException>()
            .WithMessage("*converts 'String' to 'Int32' with ConvertSimpleTypes*ProjectTo*");
    }

    [Fact]
    public void Validation_says_a_null_number_into_an_enum_throws()
    {
        var config = ConfigurationFor(maps => maps.Add<Holder<int?>, Holder<Level>>(), cfg => cfg.ConvertSimpleTypes());

        var act = () => config.AssertConfigurationIsValid(ValidationRules.NullableToNonNullable);

        act.Should().Throw<DeltaMapperException>().WithMessage("*Map throws for a null source value*");
    }

    [Fact]
    public void A_converter_for_the_enum_s_number_does_not_serve_the_enum()
        => Convert<Level, string>(Level.High, cfg => cfg.CreateTypeConverter<int, string>(_ => "never")).Should().Be("High");

    public class SpanSource
    {
        public string Name { get; set; } = "";
        public ReadOnlySpan<char> Chars => Name;
    }

    public class SpanNames
    {
        public string? Name { get; set; }
        public string? Chars { get; set; }
    }

    public class SpanOrText
    {
        public SpanOrText(string name) => Name = name;
        public SpanOrText(ReadOnlySpan<char> name, int length = 0) => Name = $"span {length}";
        public string Name { get; }
    }

    [Fact]
    public void A_span_property_stays_unmapped_and_does_not_stop_the_configuration()
    {
        var mapper = ConfigurationFor(maps => maps.Add<SpanSource, SpanNames>(), cfg => cfg.ConvertSimpleTypes()).CreateMapper();

        mapper.Map<SpanNames>(new SpanSource { Name = "Ann" }).Should().BeEquivalentTo(new SpanNames { Name = "Ann" });
    }

    [Fact]
    public void A_span_constructor_parameter_does_not_stop_the_configuration()
    {
        var mapper = ConfigurationFor(maps => maps.Add<SpanSource, SpanOrText>(), cfg => cfg.ConvertSimpleTypes()).CreateMapper();

        mapper.Map<SpanOrText>(new SpanSource { Name = "Ann" }).Name.Should().Be("Ann");
    }
}
