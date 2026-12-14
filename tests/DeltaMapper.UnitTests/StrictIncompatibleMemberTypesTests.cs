using DeltaMapper.Configuration;
using FluentAssertions;
using Xunit;

namespace DeltaMapper.UnitTests;

/// <summary>IncompatibleMemberTypes reports a name match Map does not carry, and nothing Map converts.</summary>
public class StrictIncompatibleMemberTypesTests
{
    public enum Hue { Red, Green }
    public enum Tint { Green, Red }

    public class Source
    {
        public int Number { get; set; } = 7;
        public string Text { get; set; } = "Green";
        public string Token { get; set; } = "5b3c6b8f-6f6f-4c1b-9a43-0d1f0a3f7a11";
        public Hue Colour { get; set; } = Hue.Green;
    }

    public class LongNumber { public long Number { get; set; } }
    public class TextNumber { public string Number { get; set; } = ""; }
    public class NumberText { public int Text { get; set; } }
    public class HueText { public Hue Text { get; set; } }
    public class TintColour { public Tint Colour { get; set; } }
    public class TextColour { public string Colour { get; set; } = ""; }
    public class GuidToken { public Guid Token { get; set; } }
    public record NumberTextCtor(int Text);
    public record FlatTextCtorWithDefault(string InnerNumber = "");

    public class Wrapper { public Source Inner { get; set; } = new(); }
    public class FlatText { public string InnerNumber { get; set; } = ""; }
    public class FlatLong { public long InnerNumber { get; set; } }

    private sealed record ParityCase(bool Reported, Func<MapperConfiguration> Build, Func<IMapper, bool> MapCarriesTheValue);

    private static ParityCase Case<TSource, TDestination>(
        bool reported, TSource source, Func<TDestination, bool> carried, Action<MapperConfigurationBuilder>? builder = null,
        Action<IMappingExpression<TSource, TDestination>>? configure = null)
        where TSource : class
        => new(reported,
            () => TestMappers.ConfigurationFor(maps =>
            {
                var map = maps.Add<TSource, TDestination>(MemberList.None);
                configure?.Invoke(map);
            }, builder),
            mapper => Carries(() => carried(mapper.Map<TSource, TDestination>(source))));

    private static bool Carries(Func<bool> carried)
    {
        try
        {
            return carried();
        }
        catch (Exception)
        {
            return false;
        }
    }

    private static readonly Dictionary<string, ParityCase> Cases = new()
    {
        ["int widened to long"] = Case<Source, LongNumber>(false, new Source(), d => d.Number == 7),
        ["int into string"] = Case<Source, TextNumber>(true, new Source(), d => d.Number == "7"),
        ["string into int"] = Case<Source, NumberText>(true, new Source(), d => d.Text != 0),
        ["string into enum"] = Case<Source, HueText>(true, new Source(), d => d.Text == Hue.Green),
        ["enum into another enum by name"] = Case<Source, TintColour>(false, new Source(), d => d.Colour == Tint.Green),
        ["enum into string"] = Case<Source, TextColour>(true, new Source(), d => d.Colour == "Green"),
        ["string into Guid, no converter"] = Case<Source, GuidToken>(true, new Source(), d => d.Token != Guid.Empty),
        ["string into Guid, with a converter"] = Case<Source, GuidToken>(false, new Source(), d => d.Token != Guid.Empty,
            cfg => cfg.CreateTypeConverter<string, Guid>(Guid.Parse)),
        ["a constructor parameter, string into int"] = Case<Source, NumberTextCtor>(true, new Source(), d => d.Text != 0),
        ["a flattened int into string"] = Case<Wrapper, FlatText>(true, new Wrapper(), d => d.InnerNumber == "7"),
        ["string into int under NullSubstitute"] = Case<Source, NumberText>(true, new Source(), d => d.Text != 0,
            configure: map => map.ForMember(d => d.Text, o => o.NullSubstitute(0))),
        ["a flattened int into long"] = Case<Wrapper, FlatLong>(true, new Wrapper(), d => d.InnerNumber == 7),
    };

    public static TheoryData<string> CaseNames => new(Cases.Keys);

    private static void AssertRule(MapperConfiguration config) => config.AssertConfigurationIsValid(ValidationRules.IncompatibleMemberTypes);

    [Fact]
    public void IncompatibleMemberTypes_StringIntoEnum_NamesTheMemberAndBothTypes()
    {
        var config = TestMappers.ConfigurationFor(maps => maps.Add<Source, HueText>(MemberList.None));

        var act = () => AssertRule(config);

        act.Should().Throw<DeltaMapperException>()
            .WithMessage("*'Text'*'HueText'*(source: 'Source')*'String'*'Hue'*");
    }

    [Fact]
    public void IncompatibleMemberTypes_RuleNotRequested_PlainAssertPassesAndMapLeavesTheMember()
    {
        var config = TestMappers.ConfigurationFor(maps => maps.Add<Source, HueText>(MemberList.None));

        var plain = () => config.AssertConfigurationIsValid();
        var result = config.CreateMapper().Map<Source, HueText>(new Source { Text = "Green" });

        plain.Should().NotThrow();
        result.Text.Should().Be(Hue.Red);
    }

    [Fact]
    public void IncompatibleMemberTypes_ConstructorParameter_IsReportedThoughPlainAssertPasses()
    {
        var config = TestMappers.ConfigurationFor(maps => maps.Add<Source, NumberTextCtor>());

        var plain = () => config.AssertConfigurationIsValid();
        var rule = () => AssertRule(config);

        plain.Should().NotThrow();
        rule.Should().Throw<DeltaMapperException>().WithMessage("*'Text'*'NumberTextCtor'*'String'*'Int32'*");
    }

    [Fact]
    public void IncompatibleMemberTypes_DefaultedConstructorParameterWithAnIncompatibleFlattenedSource_IsNotReportedKnownGap()
    {
        var config = TestMappers.ConfigurationFor(maps => maps.Add<Wrapper, FlatTextCtorWithDefault>(MemberList.None));

        var rule = () => AssertRule(config);
        var mapped = config.CreateMapper().Map<Wrapper, FlatTextCtorWithDefault>(new Wrapper());

        rule.Should().NotThrow();
        mapped.InnerNumber.Should().BeEmpty();
    }

    [Fact]
    public void IncompatibleMemberTypes_UnderMemberListDestination_TheMemberIsAlsoListedAsUnmapped()
    {
        var config = TestMappers.ConfigurationFor(maps => maps.Add<Source, NumberText>());

        var act = () => AssertRule(config);

        act.Should().Throw<DeltaMapperException>().WithMessage("*2 errors*Unmapped property 'Text'*matches a source member*");
    }

    [Fact]
    public void IncompatibleMemberTypes_MapFromStatesTheConversion_IsNotReported()
    {
        var config = TestMappers.ConfigurationFor(maps => maps.Add<Source, HueText>(MemberList.None)
            .ForMember(d => d.Text, o => o.MapFrom(s => Enum.Parse<Hue>(s.Text))));

        var act = () => AssertRule(config);

        act.Should().NotThrow();
    }

    [Theory]
    [MemberData(nameof(CaseNames))]
    public void IncompatibleMemberTypes_ReportsAMemberExactlyWhenMapDoesNotCarryItsValue(string name)
    {
        var parity = Cases[name];
        var config = parity.Build();

        var rule = () => AssertRule(config);

        parity.MapCarriesTheValue(config.CreateMapper()).Should().Be(!parity.Reported);
        if (parity.Reported)
            rule.Should().Throw<DeltaMapperException>();
        else
            rule.Should().NotThrow();
    }
}
