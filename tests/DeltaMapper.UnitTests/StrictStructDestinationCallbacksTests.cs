using DeltaMapper.Configuration;
using FluentAssertions;
using Xunit;
using static DeltaMapper.UnitTests.StructDestinationTests;

namespace DeltaMapper.UnitTests;

/// <summary>StructDestinationCallbacks reports a callback exactly when its write to the destination is lost.</summary>
public class StrictStructDestinationCallbacksTests
{
    public class MoneyClass { public int Amount { get; set; } public string Currency { get; set; } = ""; public string Note { get; set; } = ""; }

    private const string Written = "written";

    private sealed record ParityCase(bool Reported, Func<MapperConfiguration> Build, Func<IMapper, bool> CallbackWriteSurvives);

    private static ParityCase Case<TDestination>(
        bool reported, Action<IMappingExpression<MoneyView, TDestination>> configure, Func<TDestination, string?> note)
        => new(reported,
            () => TestMappers.ConfigurationFor(maps => configure(maps.Add<MoneyView, TDestination>(MemberList.None))),
            mapper => note(mapper.Map<MoneyView, TDestination>(new MoneyView())) == Written);

    private static readonly Dictionary<string, ParityCase> Cases = new()
    {
        ["BeforeMap on a struct"] = Case<MoneyStruct>(true, map => map.BeforeMap((_, dst) => dst.Note = Written), d => d.Note),
        ["AfterMap on a struct"] = Case<MoneyStruct>(true, map => map.AfterMap((_, dst) => dst.Note = Written), d => d.Note),
        ["BeforeMap on a class"] = Case<MoneyClass>(false, map => map.BeforeMap((_, dst) => dst.Note = Written), d => d.Note),
        ["AfterMap on a class"] = Case<MoneyClass>(false, map => map.AfterMap((_, dst) => dst.Note = Written), d => d.Note),
    };

    public static TheoryData<string> CaseNames => new(Cases.Keys);

    private static void AssertRule(MapperConfiguration config) => config.AssertConfigurationIsValid(ValidationRules.StructDestinationCallbacks);

    [Fact]
    public void StructDestinationCallbacks_BothCallbacks_NamesTheMapAndEachCallback()
    {
        var config = TestMappers.ConfigurationFor(maps => maps.Add<MoneyView, MoneyStruct>(MemberList.None)
            .BeforeMap((_, dst) => dst.Note = Written)
            .AfterMap((_, dst) => dst.Note = Written));

        var act = () => AssertRule(config);

        act.Should().Throw<DeltaMapperException>()
            .WithMessage("*'MoneyView'*'MoneyStruct'*BeforeMap*AfterMap*copy*write to the destination*lost*");
    }

    [Fact]
    public void StructDestinationCallbacks_RuleNotRequested_PlainAssertPasses()
    {
        var config = TestMappers.ConfigurationFor(maps => maps.Add<MoneyView, MoneyStruct>(MemberList.None)
            .AfterMap((_, dst) => dst.Note = Written));

        var act = () => config.AssertConfigurationIsValid();

        act.Should().NotThrow();
    }

    [Fact]
    public void StructDestinationCallbacks_StructWithoutCallbacks_IsNotReported()
    {
        var config = TestMappers.ConfigurationFor(maps => maps.Add<MoneyView, MoneyStruct>(MemberList.None)
            .ConstructUsing(_ => new MoneyStruct { Note = Written }));

        var act = () => AssertRule(config);

        act.Should().NotThrow();
    }

    [Theory]
    [MemberData(nameof(CaseNames))]
    public void StructDestinationCallbacks_ReportsACallbackExactlyWhenItsWriteIsLost(string name)
    {
        var parity = Cases[name];
        var config = parity.Build();

        var rule = () => AssertRule(config);

        parity.CallbackWriteSurvives(config.CreateMapper()).Should().Be(!parity.Reported);
        if (parity.Reported)
            rule.Should().Throw<DeltaMapperException>();
        else
            rule.Should().NotThrow();
    }
}
