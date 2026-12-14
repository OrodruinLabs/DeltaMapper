using FluentAssertions;
using Xunit;

namespace DeltaMapper.UnitTests;

/// <summary>DuplicateMemberConfiguration reports a member that two ForMember calls configure.</summary>
public class StrictDuplicateMemberConfigurationTests
{
    public class Person { public string First { get; set; } = ""; public string Last { get; set; } = ""; }
    public class PersonDto { public string Name { get; set; } = ""; public string Last { get; set; } = ""; }

    private static MapperConfiguration TwoForMemberCalls() => TestMappers.ConfigurationFor(maps => maps.Add<Person, PersonDto>()
        .ForMember(d => d.Name, o => o.MapFrom(s => s.First))
        .ForMember(d => d.Name, o => o.MapFrom(s => s.Last)));

    [Fact]
    public void DuplicateMemberConfiguration_TwoForMemberCallsOnOneMember_NamesTheMemberAndTheMap()
    {
        var act = () => TwoForMemberCalls().AssertConfigurationIsValid(ValidationRules.DuplicateMemberConfiguration);

        act.Should().Throw<DeltaMapperException>()
            .WithMessage("*'Name'*'PersonDto'*'Person'*2 ForMember calls*");
    }

    [Fact]
    public void DuplicateMemberConfiguration_TwoCalls_MapUsesTheFirstAsTheMessageSays()
    {
        var config = TwoForMemberCalls();

        var mapped = config.CreateMapper().Map<Person, PersonDto>(new Person { First = "first", Last = "last" });
        var act = () => config.AssertConfigurationIsValid(ValidationRules.DuplicateMemberConfiguration);

        mapped.Name.Should().Be("first");
        act.Should().Throw<DeltaMapperException>().WithMessage("*only the first is used*");
    }

    [Fact]
    public void DuplicateMemberConfiguration_RuleNotRequested_PlainAssertPasses()
    {
        var act = () => TwoForMemberCalls().AssertConfigurationIsValid();

        act.Should().NotThrow();
    }

    [Fact]
    public void DuplicateMemberConfiguration_OneForMemberCallWithSeveralOptions_IsNotReported()
    {
        var config = TestMappers.ConfigurationFor(maps => maps.Add<Person, PersonDto>()
            .ForMember(d => d.Name, o => { o.Condition(s => s.First != ""); o.MapFrom(s => s.First); }));

        var act = () => config.AssertConfigurationIsValid(ValidationRules.DuplicateMemberConfiguration);

        act.Should().NotThrow();
    }

    [Fact]
    public void DuplicateMemberConfiguration_DifferentMembersConfiguredOnce_AreNotReported()
    {
        var config = TestMappers.ConfigurationFor(maps => maps.Add<Person, PersonDto>()
            .ForMember(d => d.Name, o => o.MapFrom(s => s.First))
            .ForMember(d => d.Last, o => o.MapFrom(s => s.Last)));

        var act = () => config.AssertConfigurationIsValid(ValidationRules.DuplicateMemberConfiguration);

        act.Should().NotThrow();
    }

    [Fact]
    public void DuplicateMemberConfiguration_IncludeMembersMapWithTwoForMemberCalls_FailsTheBuildAndIsReportedOnce()
    {
        var act = () => TestMappers.ConfigurationFor(maps => maps.Add<Wrapped, PersonDto>(MemberList.None)
                .IncludeMembers(s => s.Body)
                .ForMember(d => d.Name, o => o.MapFrom(s => s.Body.First))
                .ForMember(d => d.Name, o => o.MapFrom(s => s.Body.Last)))
            .AssertConfigurationIsValid(ValidationRules.DuplicateMemberConfiguration);

        var message = act.Should().Throw<DeltaMapperException>().Which.Message;
        message.Should().Contain("'Name' on destination type 'PersonDto'");
        message.Split("2 ForMember calls").Should().HaveCount(2);
    }

    public class Wrapped { public Person Body { get; set; } = new(); }
}
