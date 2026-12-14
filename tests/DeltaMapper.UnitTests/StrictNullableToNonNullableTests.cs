using FluentAssertions;
using Xunit;

namespace DeltaMapper.UnitTests;

/// <summary>NullableToNonNullable reports a nullable value read into a non-nullable member by convention.</summary>
public class StrictNullableToNonNullableTests
{
    public enum Level { Low, High }
    public enum Rank { Low, High }

    public class Reading
    {
        public int? Count { get; set; }
        public Level? Level { get; set; }
        public string? Label { get; set; }
        public int Whole { get; set; }
    }

    public class Tally
    {
        public int Count { get; set; }
        public Level Level { get; set; }
        public string Label { get; set; } = "";
        public int? Whole { get; set; }
    }

    public class NullableTally { public int? Count { get; set; } }
    public class CountOnly { public int Count { get; set; } }
    public class WideCountOnly { public long Count { get; set; } }
    public class LevelOnly { public Level Level { get; set; } }
    public class RankOnly { public Rank Level { get; set; } }
    public class NullableLevelOnly { public Level? Level { get; set; } }
    public class LabelOnly { public string Label { get; set; } = ""; }

    public record PositionalTally(int Count);

    public class Wrapped { public Reading Inner { get; set; } = new(); }
    public class FlatTally { public int InnerCount { get; set; } }

    private sealed record ParityCase(bool Reported, Func<MapperConfiguration> Build, Func<IMapper, bool> MapKeepsTheNull);

    private static ParityCase Case<TDestination>(bool reported, Func<TDestination, object?> member)
        => new(reported,
            () => TestMappers.ConfigurationFor(maps => maps.Add<Reading, TDestination>(MemberList.None)),
            mapper => KeepsTheNull(() => member(mapper.Map<Reading, TDestination>(new Reading()))));

    private static bool KeepsTheNull(Func<object?> mappedMember)
    {
        try
        {
            return mappedMember() is null;
        }
        catch (DeltaMapperException)
        {
            return false;
        }
    }

    private static readonly Dictionary<string, ParityCase> Cases = new()
    {
        ["int? into int"] = Case<CountOnly>(true, d => d.Count),
        ["int? into long"] = Case<WideCountOnly>(true, d => d.Count),
        ["int? into int?"] = Case<NullableTally>(false, d => d.Count),
        ["enum? into its enum, where Map throws"] = Case<LevelOnly>(true, d => d.Level),
        ["enum? into another enum by name, where Map throws"] = Case<RankOnly>(true, d => d.Level),
        ["enum? into its enum?"] = Case<NullableLevelOnly>(false, d => d.Level),
        ["string? into string"] = Case<LabelOnly>(false, d => d.Label),
    };

    public static TheoryData<string> CaseNames => new(Cases.Keys);

    private static void AssertRule(MapperConfiguration config) => config.AssertConfigurationIsValid(ValidationRules.NullableToNonNullable);

    private static MapperConfiguration ConfigFor<TDestination>(Action<IMappingExpression<Reading, TDestination>>? configure = null)
        => TestMappers.ConfigurationFor(maps =>
        {
            var map = maps.Add<Reading, TDestination>(MemberList.None);
            configure?.Invoke(map);
        });

    [Fact]
    public void NullableToNonNullable_NullableIntoInt_NamesTheMemberAndBothTypes()
    {
        var act = () => AssertRule(ConfigFor<Tally>());

        act.Should().Throw<DeltaMapperException>()
            .WithMessage("*'Count'*'Tally'*(source: 'Reading')*'Int32?'*'Int32'*");
    }

    [Fact]
    public void NullableToNonNullable_RuleNotRequested_PlainAssertPassesAndMapGivesDefault()
    {
        var config = ConfigFor<Tally>();

        var plain = () => config.AssertConfigurationIsValid();
        var tally = config.CreateMapper().Map<Reading, Tally>(new Reading { Count = null, Level = Level.High });

        plain.Should().NotThrow();
        tally.Count.Should().Be(0);
    }

    [Fact]
    public void NullableToNonNullable_NullableEnumIntoItsEnum_IsReported()
    {
        var act = () => AssertRule(ConfigFor<Tally>());

        act.Should().Throw<DeltaMapperException>().WithMessage("*'Level'*'Level?'*'Level'*");
    }

    [Fact]
    public void NullableToNonNullable_ConstructorParameter_IsReported()
    {
        var act = () => AssertRule(ConfigFor<PositionalTally>());

        act.Should().Throw<DeltaMapperException>().WithMessage("*'Count'*'PositionalTally'*'Int32?'*'Int32'*");
    }

    [Fact]
    public void NullableToNonNullable_FlattenedNullableLeaf_IsReported()
    {
        var config = TestMappers.ConfigurationFor(maps => maps.Add<Wrapped, FlatTally>(MemberList.None));

        var act = () => AssertRule(config);

        act.Should().Throw<DeltaMapperException>().WithMessage("*'InnerCount'*'FlatTally'*'Int32?'*'Int32'*");
    }

    [Fact]
    public void NullableToNonNullable_OnlyTheTwoNullableValueMembers_AreReported()
    {
        var act = () => AssertRule(ConfigFor<Tally>());

        act.Should().Throw<DeltaMapperException>().WithMessage("*2 errors*");
    }

    [Fact]
    public void NullableToNonNullable_MapFromStatesTheIntent_IsNotReported()
    {
        var config = ConfigFor<Tally>(map => map
            .ForMember(d => d.Count, o => o.MapFrom(s => s.Count ?? -1))
            .ForMember(d => d.Level, o => o.MapFrom(s => s.Level ?? Level.High)));

        var act = () => AssertRule(config);

        act.Should().NotThrow();
    }

    [Fact]
    public void NullableToNonNullable_NullSubstituteStatesTheIntent_IsNotReported()
    {
        var config = ConfigFor<Tally>(map => map
            .ForMember(d => d.Count, o => o.NullSubstitute(-1))
            .ForMember(d => d.Level, o => o.NullSubstitute(Level.High)));

        var act = () => AssertRule(config);

        act.Should().NotThrow();
    }

    [Fact]
    public void NullableToNonNullable_NullableIntoNullable_IsNotReported()
    {
        var config = ConfigFor<NullableTally>();

        var act = () => AssertRule(config);

        act.Should().NotThrow();
    }

    [Fact]
    public void NullableToNonNullable_NonNullableIntoNullableAndReferenceNullability_AreNotReported()
    {
        var config = TestMappers.ConfigurationFor(maps => maps.Add<Reading, Tally>(MemberList.None)
            .ForMember(d => d.Count, o => o.Ignore())
            .ForMember(d => d.Level, o => o.Ignore()));

        var act = () => AssertRule(config);

        act.Should().NotThrow();
    }

    [Theory]
    [MemberData(nameof(CaseNames))]
    public void NullableToNonNullable_ReportsAMemberExactlyWhenMapDoesNotKeepTheNull(string name)
    {
        var parity = Cases[name];
        var config = parity.Build();

        var rule = () => AssertRule(config);

        parity.MapKeepsTheNull(config.CreateMapper()).Should().Be(!parity.Reported);
        if (parity.Reported)
            rule.Should().Throw<DeltaMapperException>();
        else
            rule.Should().NotThrow();
    }

    private sealed record OutcomeCase(bool MapThrows, Func<MapperConfiguration> Build, Action<IMapper> MapANull);

    private static OutcomeCase Outcome<TDestination>(bool mapThrows)
        => new(mapThrows,
            () => TestMappers.ConfigurationFor(maps => maps.Add<Reading, TDestination>(MemberList.None)),
            mapper => mapper.Map<Reading, TDestination>(new Reading()));

    private static readonly Dictionary<string, OutcomeCase> Outcomes = new()
    {
        ["int? into int"] = Outcome<CountOnly>(false),
        ["int? into long"] = Outcome<WideCountOnly>(false),
        ["int? into a constructor parameter"] = Outcome<PositionalTally>(false),
        ["enum? into its enum"] = Outcome<LevelOnly>(true),
        ["enum? into another enum by name"] = Outcome<RankOnly>(true),
    };

    public static TheoryData<string> OutcomeNames => new(Outcomes.Keys);

    [Theory]
    [MemberData(nameof(OutcomeNames))]
    public void NullableToNonNullable_MessageStatesWhatMapDoesForTheNull(string name)
    {
        var outcome = Outcomes[name];
        var config = outcome.Build();

        var rule = () => AssertRule(config);
        var map = () => outcome.MapANull(config.CreateMapper());

        if (outcome.MapThrows)
            map.Should().Throw<DeltaMapperException>();
        else
            map.Should().NotThrow();
        rule.Should().Throw<DeltaMapperException>()
            .WithMessage(outcome.MapThrows ? "*so Map throws for a null*" : "*so Map gives default(*) for a null*");
    }
}
