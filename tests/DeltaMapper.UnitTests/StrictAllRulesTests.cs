using FluentAssertions;
using Xunit;

namespace DeltaMapper.UnitTests;

/// <summary>ValidationRules.Strict runs every 1.4.0 rule, and a member two rules describe is reported once.</summary>
public class StrictAllRulesTests
{
    public enum Colour { Red, Green, Blue }
    public enum Shade { Red, Green }

    public class NullableSource { public int? Amount { get; set; } }
    public class NullableTarget { public int Amount { get; set; } }

    public class TextSource { public string Text { get; set; } = ""; }
    public class NumberTarget { public int Text { get; set; } }

    public class PairSource { public string Name { get; set; } = ""; public string Email { get; set; } = ""; }
    public record IgnoredCtorTarget(string Name, string Email);

    public class RepeatedSource { public int Id { get; set; } }
    public class RepeatedTarget { public int Id { get; set; } }

    public class ColourSource { public Colour Colour { get; set; } }
    public class ShadeTarget { public Shade Colour { get; set; } }

    public class Leaf { public int Value { get; set; } }
    public class LeafDto { public int Value { get; set; } }
    public class NestedSource { public Leaf Inner { get; set; } = new(); }
    public class NestedTarget { public LeafDto Inner { get; set; } = new(); }

    public class DoubleConfiguredSource { public string First { get; set; } = ""; public string Last { get; set; } = ""; }
    public class DoubleConfiguredTarget { public string Name { get; set; } = ""; }

    public class WideSource { public long Big { get; set; } }
    public class NarrowTarget { public int Big { get; set; } }

    public class PrivateSetTarget { public string Name { get; private set; } = ""; }
    public class NameSource { public string Name { get; set; } = ""; }

    public class SubstituteSource { public int? Count { get; set; } }
    public class SubstituteTarget { public int Count { get; set; } }

    public class MoneyView { public int Amount { get; set; } }
    public struct MoneyStruct { public int Amount { get; set; } public string Note { get; set; } }

    public class CasedSource { public string Title { get; set; } = ""; public string title { get; set; } = ""; }
    public class TitleTarget { public string Title { get; set; } = ""; }

    private static MapperConfiguration BreakingEveryRuleOnce() => TestMappers.ConfigurationFor(maps =>
    {
        maps.Add<NullableSource, NullableTarget>(MemberList.None);
        maps.Add<TextSource, NumberTarget>(MemberList.None);
        maps.Add<PairSource, IgnoredCtorTarget>(MemberList.None).ForMember(d => d.Email, o => o.Ignore());
        maps.Add<RepeatedSource, RepeatedTarget>();
        maps.Add<RepeatedSource, RepeatedTarget>();
        maps.Add<ColourSource, ShadeTarget>();
        maps.Add<NestedSource, NestedTarget>();
        maps.Add<DoubleConfiguredSource, DoubleConfiguredTarget>(MemberList.None)
            .ForMember(d => d.Name, o => o.MapFrom(s => s.First))
            .ForMember(d => d.Name, o => o.MapFrom(s => s.Last));
        maps.Add<WideSource, NarrowTarget>(MemberList.None).ForMember(d => d.Big, o => o.MapFrom(s => s.Big));
        maps.Add<NameSource, PrivateSetTarget>(MemberList.None);
        maps.Add<SubstituteSource, SubstituteTarget>(MemberList.None).ForMember(d => d.Count, o => o.NullSubstitute("none"));
        maps.Add<MoneyView, MoneyStruct>(MemberList.None).AfterMap((_, dst) => dst.Note = "written");
        maps.Add<CasedSource, TitleTarget>(MemberList.None);
    });

    /// <summary>Each rule with its error count alone; ProjectionDiffersFromMap also lists the Text member.</summary>
    public static TheoryData<ValidationRules, int> EveryRule => new()
    {
        { ValidationRules.NullableToNonNullable, 1 },
        { ValidationRules.IncompatibleMemberTypes, 1 },
        { ValidationRules.IgnoredConstructorParameter, 1 },
        { ValidationRules.DuplicateMaps, 1 },
        { ValidationRules.EnumMembersMissing, 1 },
        { ValidationRules.MissingNestedMaps, 1 },
        { ValidationRules.DuplicateMemberConfiguration, 1 },
        { ValidationRules.ProjectionDiffersFromMap, 2 },
        { ValidationRules.NonPublicAccessors, 1 },
        { ValidationRules.NullSubstituteType, 1 },
        { ValidationRules.StructDestinationCallbacks, 1 },
        { ValidationRules.CaseCollidingMembers, 1 },
    };

    [Theory]
    [MemberData(nameof(EveryRule))]
    public void TheConfiguration_BreaksEachRule(ValidationRules rule, int errors)
    {
        var act = () => BreakingEveryRuleOnce().AssertConfigurationIsValid(rule);

        act.Should().Throw<DeltaMapperException>().WithMessage($"*with {errors} error*");
    }

    [Fact]
    public void Strict_TheConfigurationBreakingEveryRule_ReportsEveryRuleInOneException()
    {
        var act = () => BreakingEveryRuleOnce().AssertConfigurationIsValid(ValidationRules.Strict);

        act.Should().Throw<DeltaMapperException>().WithMessage("*12 errors*");
    }

    [Fact]
    public void Strict_PlainAssertOnTheSameConfiguration_Passes()
    {
        var act = () => BreakingEveryRuleOnce().AssertConfigurationIsValid();

        act.Should().NotThrow();
    }

    [Fact]
    public void IncompatibleMemberTypesWithProjectionDiffersFromMap_AMemberNoConversionJoins_IsReportedOnce()
    {
        var config = TestMappers.ConfigurationFor(maps => maps.Add<TextSource, NumberTarget>(MemberList.None));

        var act = () => config.AssertConfigurationIsValid(
            ValidationRules.IncompatibleMemberTypes | ValidationRules.ProjectionDiffersFromMap);

        act.Should().Throw<DeltaMapperException>().WithMessage("*1 error*no conversion from 'String' to 'Int32' exists*");
    }

    [Fact]
    public void ProjectionDiffersFromMap_AMemberNoConversionJoins_StillReportsItWhenRequestedAlone()
    {
        var config = TestMappers.ConfigurationFor(maps => maps.Add<TextSource, NumberTarget>(MemberList.None));

        var act = () => config.AssertConfigurationIsValid(ValidationRules.ProjectionDiffersFromMap);

        act.Should().Throw<DeltaMapperException>().WithMessage("*1 error*ProjectTo casts*");
    }
}
