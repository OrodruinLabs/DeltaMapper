using System.Linq.Expressions;
using FluentAssertions;
using Xunit;

namespace DeltaMapper.UnitTests;

/// <summary>NullSubstituteType reports a substitute Map cannot assign to its member, and nothing else.</summary>
public class StrictNullSubstituteTypeTests
{
    public enum Colour { Red, Green }
    public enum Shade { Red, Green }

    public class Source
    {
        public int? Count { get; set; }
        public string? Label { get; set; }
        public Colour? Colour { get; set; }
        public Guid? Token { get; set; }
    }

    public class IntDest { public int Count { get; set; } }
    public class LongDest { public long Count { get; set; } }
    public class NullableIntDest { public int? Count { get; set; } }
    public class StringDest { public string Label { get; set; } = ""; }
    public class ColourDest { public Colour Colour { get; set; } }
    public class ShadeDest { public Shade Colour { get; set; } }
    public class NullableColourDest { public Colour? Colour { get; set; } }
    public class ColourCountDest { public int Count { get; set; } }
    public class GuidDest { public Guid Token { get; set; } }
    public class NoSourceDest { public int Extra { get; set; } }
    public record IntCtor(int Count);

    private sealed record ParityCase(bool Reported, Func<MapperConfiguration> Build, Func<IMapper, object?> MapNullSource);

    private static ParityCase Case<TDestination, TMember>(
        bool reported, Expression<Func<TDestination, TMember>> member, Action<IMemberOptions<Source>> substitute)
        => new(reported,
            () => TestMappers.ConfigurationFor(maps => maps.Add<Source, TDestination>(MemberList.None).ForMember(member, substitute)),
            mapper => mapper.Map<Source, TDestination>(new Source()));

    private static readonly Dictionary<string, ParityCase> Cases = new()
    {
        ["a string for an int"] = Case<IntDest, int>(true, d => d.Count, o => o.NullSubstitute("n/a")),
        ["an int for an int"] = Case<IntDest, int>(false, d => d.Count, o => o.NullSubstitute(-1)),
        ["an int widened for a long"] = Case<LongDest, long>(false, d => d.Count, o => o.NullSubstitute(-1)),
        ["a long for an int"] = Case<IntDest, int>(true, d => d.Count, o => o.NullSubstitute(-1L)),
        ["a double for a long"] = Case<LongDest, long>(true, d => d.Count, o => o.NullSubstitute(1.5)),
        ["null for an int"] = Case<IntDest, int>(false, d => d.Count, o => o.NullSubstitute(null)),
        ["an int for a nullable int"] = Case<NullableIntDest, int?>(false, d => d.Count, o => o.NullSubstitute(-1)),
        ["a string for a nullable int"] = Case<NullableIntDest, int?>(true, d => d.Count, o => o.NullSubstitute("n/a")),
        ["an int for a string"] = Case<StringDest, string>(true, d => d.Label, o => o.NullSubstitute(5)),
        ["a string for a string"] = Case<StringDest, string>(false, d => d.Label, o => o.NullSubstitute("n/a")),
        ["an enum of the member's type"] = Case<ColourDest, Colour>(false, d => d.Colour, o => o.NullSubstitute(Colour.Green)),
        ["an enum of the source's type, kept by number"] = Case<ShadeDest, Shade>(false, d => d.Colour, o => o.NullSubstitute(Colour.Green)),
        ["an enum of the member's type, source another enum"] = Case<ShadeDest, Shade>(false, d => d.Colour, o => o.NullSubstitute(Shade.Green)),
        ["an int for an enum"] = Case<ColourDest, Colour>(false, d => d.Colour, o => o.NullSubstitute(1)),
        ["an int for a nullable enum, which unboxing does not accept"] = Case<NullableColourDest, Colour?>(true, d => d.Colour, o => o.NullSubstitute(1)),
        ["an enum for an int"] = Case<ColourCountDest, int>(false, d => d.Count, o => o.NullSubstitute(Colour.Green)),
        ["an enum for a nullable int, which unboxing does not accept"] = Case<NullableIntDest, int?>(true, d => d.Count, o => o.NullSubstitute(Colour.Green)),
        ["a long for an enum"] = Case<ColourDest, Colour>(true, d => d.Colour, o => o.NullSubstitute(1L)),
        ["a string for an enum"] = Case<ColourDest, Colour>(true, d => d.Colour, o => o.NullSubstitute("Green")),
        ["a Guid for a Guid"] = Case<GuidDest, Guid>(false, d => d.Token, o => o.NullSubstitute(Guid.Empty)),
        ["a string for a member with no source"] = Case<NoSourceDest, int>(true, d => d.Extra, o => o.NullSubstitute("n/a")),
        ["an int for a member with no source"] = Case<NoSourceDest, int>(false, d => d.Extra, o => o.NullSubstitute(3)),
    };

    public static TheoryData<string> CaseNames => new(Cases.Keys);

    private static void AssertRule(MapperConfiguration config) => config.AssertConfigurationIsValid(ValidationRules.NullSubstituteType);

    [Fact]
    public void NullSubstituteType_StringForAnInt_NamesTheMemberAndBothTypesButNotTheValue()
    {
        var config = TestMappers.ConfigurationFor(maps =>
            maps.Add<Source, IntDest>(MemberList.None).ForMember(d => d.Count, o => o.NullSubstitute("n/a")));

        var act = () => AssertRule(config);

        var message = act.Should().Throw<DeltaMapperException>().Which.Message;
        message.Should().Match("*'Count'*'IntDest'*(source: 'Source')*'String'*'Int32'*").And.NotContain("n/a");
    }

    [Fact]
    public void NullSubstituteType_AnIntForAnEnum_MapGivesTheEnumValueOfThatNumber()
    {
        var config = TestMappers.ConfigurationFor(maps =>
            maps.Add<Source, ColourDest>(MemberList.None).ForMember(d => d.Colour, o => o.NullSubstitute(1)));

        config.CreateMapper().Map<Source, ColourDest>(new Source()).Colour.Should().Be(Colour.Green);
    }

    [Fact]
    public void NullSubstituteType_RuleNotRequested_PlainAssertPassesAndMapThrowsForANullSource()
    {
        var config = TestMappers.ConfigurationFor(maps =>
            maps.Add<Source, IntDest>(MemberList.None).ForMember(d => d.Count, o => o.NullSubstitute("n/a")));

        var plain = () => config.AssertConfigurationIsValid();
        var map = () => config.CreateMapper().Map<Source, IntDest>(new Source());

        plain.Should().NotThrow();
        map.Should().Throw<Exception>();
    }

    [Fact]
    public void NullSubstituteType_ConstructorParameter_IsReported()
    {
        var config = TestMappers.ConfigurationFor(maps =>
            maps.Add<Source, IntCtor>().ForMember(d => d.Count, o => o.NullSubstitute("n/a")));

        var act = () => AssertRule(config);

        act.Should().Throw<DeltaMapperException>().WithMessage("*'Count'*'IntCtor'*'String'*'Int32'*");
    }

    [Theory]
    [MemberData(nameof(CaseNames))]
    public void NullSubstituteType_ReportsASubstituteExactlyWhenMapThrowsForANullSource(string name)
    {
        var parity = Cases[name];
        var config = parity.Build();

        var rule = () => AssertRule(config);
        var map = () => parity.MapNullSource(config.CreateMapper());

        if (parity.Reported)
        {
            rule.Should().Throw<DeltaMapperException>();
            map.Should().Throw<Exception>();
        }
        else
        {
            rule.Should().NotThrow();
            map.Should().NotThrow();
        }
    }
}
