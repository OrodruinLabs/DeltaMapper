using DeltaMapper.Configuration;
using FluentAssertions;
using Xunit;
using static DeltaMapper.UnitTests.TestMappers;

namespace DeltaMapper.UnitTests;

/// <summary>What a null source value does to a converted member, by its kind and SkipNullSourceMembers.</summary>
public class SimpleConversionNullTests
{
    public enum Level { Low, High }

    public class Holder<T> { public T? Value { get; set; } }

    public class Inner<T> { public T? Kind { get; set; } }

    public class Outer<T> { public Inner<T>? Inner { get; set; } }

    public class Flat { public Level InnerKind { get; set; } }

    public record Constructed(Level Value);

    public record Labelled(string Value);

    private static IMapper MapperWith<TSource, TDestination>(bool skipsNull)
        => ConfigurationFor(maps => maps.Add<TSource, TDestination>(), cfg =>
        {
            cfg.ConvertSimpleTypes();
            if (skipsNull)
                cfg.SkipNullSourceMembers();
        }).CreateMapper();

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_null_text_into_an_own_enum_property_throws_and_keeps_its_value_under_skip(bool skipsNull)
    {
        var mapper = MapperWith<Holder<string>, Holder<Level>>(skipsNull);

        var result = () => mapper.Map(new Holder<string>(), new Holder<Level> { Value = Level.High });

        if (skipsNull)
            result().Value.Should().Be(Level.High);
        else
            result.Should().Throw<DeltaMapperException>();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_null_text_into_a_flattened_enum_keeps_the_value_the_member_had(bool skipsNull)
    {
        var mapper = MapperWith<Outer<string>, Flat>(skipsNull);

        var result = mapper.Map(new Outer<string> { Inner = new Inner<string>() }, new Flat { InnerKind = Level.High });

        result.InnerKind.Should().Be(Level.High);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_null_text_into_an_enum_constructor_parameter_throws_when_no_destination_is_passed(bool skipsNull)
    {
        var mapper = MapperWith<Holder<string>, Constructed>(skipsNull);

        var act = () => mapper.Map<Constructed>(new Holder<string>());

        act.Should().Throw<DeltaMapperException>();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_null_text_into_an_enum_constructor_parameter_throws_unless_skip_keeps_the_passed_value(bool skipsNull)
    {
        var mapper = MapperWith<Holder<string>, Constructed>(skipsNull);

        var act = () => mapper.Map(new Holder<string>(), new Constructed(Level.High));

        if (skipsNull)
            act().Value.Should().Be(Level.High);
        else
            act.Should().Throw<DeltaMapperException>();
    }

    [Fact]
    public void With_SkipNullSourceMembers_a_converted_constructor_parameter_keeps_the_passed_value()
    {
        var mapper = MapperWith<Holder<int?>, Labelled>(skipsNull: true);

        mapper.Map(new Holder<int?>(), new Labelled("old")).Value.Should().Be("old");
        mapper.Map(new Holder<int?> { Value = 5 }, new Labelled("old")).Value.Should().Be("5");
    }

    [Fact]
    public void Validation_does_not_say_Map_throws_for_a_null_flattened_number_into_an_enum()
    {
        var config = ConfigurationFor(maps => maps.Add<Outer<int?>, Flat>(), cfg => cfg.ConvertSimpleTypes());

        var act = () => config.AssertConfigurationIsValid(ValidationRules.NullableToNonNullable);

        act.Should().Throw<DeltaMapperException>().Which.Message.Should().Contain("Map gives default").And.NotContain("Map throws");
    }

    [Fact]
    public void Validation_says_Map_throws_for_a_null_own_number_into_an_enum()
    {
        var config = ConfigurationFor(maps => maps.Add<Holder<int?>, Holder<Level>>(), cfg => cfg.ConvertSimpleTypes());

        var act = () => config.AssertConfigurationIsValid(ValidationRules.NullableToNonNullable);

        act.Should().Throw<DeltaMapperException>().WithMessage("*Map throws for a null source value*");
    }
}
