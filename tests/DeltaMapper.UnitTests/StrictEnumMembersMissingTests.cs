using FluentAssertions;
using Xunit;

namespace DeltaMapper.UnitTests;

/// <summary>EnumMembersMissing reports an enum pair exactly when Map throws for one of the source's values.</summary>
public class StrictEnumMembersMissingTests
{
    public enum Colour { Red, Green, Blue }
    public enum Shade { Red, Green }
    public enum Hue { Red, Green, Blue, Yellow }
    public enum Tone { red, green, blue }
    public enum Twin { First = 1, Second = 1 }
    public enum Single { Third = 3 }
    public enum FirstOnly { First = 1 }

    [Flags] public enum Allowed { None = 0, Read = 1, Write = 2, ReadWrite = 3 }
    [Flags] public enum Granted { None = 0, Read = 1, Write = 2 }
    [Flags] public enum Rights { None = 0, Read = 1, Write = 2, Execute = 4 }

    public class ColourHolder { public Colour Colour { get; set; } }
    public class ShadeHolder { public Shade Colour { get; set; } }
    public class HueHolder { public Hue Colour { get; set; } }
    public class ToneHolder { public Tone Colour { get; set; } }
    public class TwinHolder { public Twin Colour { get; set; } }
    public class SingleHolder { public Single Colour { get; set; } }
    public class FirstOnlyHolder { public FirstOnly Colour { get; set; } }
    public class NullableColourHolder { public Colour? Colour { get; set; } }
    public class NullableShadeHolder { public Shade? Colour { get; set; } }

    public class AllowedHolder { public Allowed Colour { get; set; } }
    public class GrantedHolder { public Granted Colour { get; set; } }
    public class RightsHolder { public Rights Colour { get; set; } }

    private sealed record ParityCase(bool Reported, Func<MapperConfiguration> Build, Func<IMapper, bool> MapThrowsForSomeValue);

    private static ParityCase Case<TSource, TDestination>(bool reported, Func<object, TSource> holderFor, Type sourceEnum)
        where TSource : class
        => new(reported,
            () => TestMappers.ConfigurationFor(maps => maps.Add<TSource, TDestination>()),
            mapper => Enum.GetValues(sourceEnum).Cast<object>().Any(value => Throws(() => mapper.Map<TSource, TDestination>(holderFor(value)))));

    private static bool Throws(Action action)
    {
        try
        {
            action();
            return false;
        }
        catch (DeltaMapperException)
        {
            return true;
        }
    }

    private static readonly Dictionary<string, ParityCase> Cases = new()
    {
        ["a name the destination lacks"] = Case<ColourHolder, ShadeHolder>(true, v => new ColourHolder { Colour = (Colour)v }, typeof(Colour)),
        ["the destination has every name and more"] = Case<ColourHolder, HueHolder>(false, v => new ColourHolder { Colour = (Colour)v }, typeof(Colour)),
        ["names that differ by case"] = Case<ColourHolder, ToneHolder>(true, v => new ColourHolder { Colour = (Colour)v }, typeof(Colour)),
        ["an aliased source value the destination has no name for"] =
            Case<TwinHolder, SingleHolder>(true, v => new TwinHolder { Colour = (Twin)v }, typeof(Twin)),
        ["an aliased source value the destination names once"] =
            Case<TwinHolder, FirstOnlyHolder>(false, v => new TwinHolder { Colour = (Twin)v }, typeof(Twin)),
        ["a nullable source with a lacking name"] =
            Case<NullableColourHolder, NullableShadeHolder>(true, v => new NullableColourHolder { Colour = (Colour)v }, typeof(Colour)),
        ["a flags value the destination composes from its names"] =
            Case<AllowedHolder, GrantedHolder>(false, v => new AllowedHolder { Colour = (Allowed)v }, typeof(Allowed)),
        ["a flags name the destination lacks"] = Case<RightsHolder, GrantedHolder>(true, v => new RightsHolder { Colour = (Rights)v }, typeof(Rights)),
    };

    public static TheoryData<string> CaseNames => new(Cases.Keys);

    [Fact]
    public void EnumMembersMissing_ALackingName_NamesTheMemberBothEnumsAndTheName()
    {
        var config = TestMappers.ConfigurationFor(maps => maps.Add<ColourHolder, ShadeHolder>());

        var act = () => config.AssertConfigurationIsValid(ValidationRules.EnumMembersMissing);

        act.Should().Throw<DeltaMapperException>()
            .WithMessage("*'Colour'*'ShadeHolder'*(source: 'ColourHolder')*'Colour' to 'Shade'*'Blue'*");
    }

    [Fact]
    public void EnumMembersMissing_AliasedSourceNames_ListsTheOneNameMapResolves()
    {
        var config = TestMappers.ConfigurationFor(maps => maps.Add<TwinHolder, SingleHolder>());

        var act = () => config.AssertConfigurationIsValid(ValidationRules.EnumMembersMissing);

        act.Should().Throw<DeltaMapperException>().WithMessage("*1 error*").Which.Message
            .Should().MatchRegex("'First'|'Second'").And.NotMatchRegex("'First'.*'Second'|'Second'.*'First'");
    }

    [Fact]
    public void EnumMembersMissing_RuleNotRequested_PlainAssertPassesAndMapThrowsForTheName()
    {
        var config = TestMappers.ConfigurationFor(maps => maps.Add<ColourHolder, ShadeHolder>());

        var plain = () => config.AssertConfigurationIsValid();
        var map = () => config.CreateMapper().Map<ColourHolder, ShadeHolder>(new ColourHolder { Colour = Colour.Blue });

        plain.Should().NotThrow();
        map.Should().Throw<DeltaMapperException>();
    }

    [Fact]
    public void EnumMembersMissing_SeveralLackingNames_ListsEachOnce()
    {
        var config = TestMappers.ConfigurationFor(maps => maps.Add<RightsHolder, GrantedHolder>());

        var act = () => config.AssertConfigurationIsValid(ValidationRules.EnumMembersMissing);

        act.Should().Throw<DeltaMapperException>().WithMessage("*1 error*'Execute'*");
    }

    [Theory]
    [MemberData(nameof(CaseNames))]
    public void EnumMembersMissing_ReportsAnEnumPairExactlyWhenMapThrowsForOneOfItsValues(string name)
    {
        var parity = Cases[name];
        var config = parity.Build();

        var rule = () => config.AssertConfigurationIsValid(ValidationRules.EnumMembersMissing);

        parity.MapThrowsForSomeValue(config.CreateMapper()).Should().Be(parity.Reported);
        if (parity.Reported)
            rule.Should().Throw<DeltaMapperException>();
        else
            rule.Should().NotThrow();
    }
}
