using System.Linq.Expressions;
using FluentAssertions;
using Xunit;

namespace DeltaMapper.UnitTests;

/// <summary>IgnoredConstructorParameter reports an ignored parameter that would receive default(T).</summary>
public class StrictIgnoredConstructorParameterTests
{
    public class Person
    {
        public string Name { get; set; } = "";
        public string Email { get; set; } = "";
    }

    public record Contact(string Name, string Email);

    public record OptionalContact(string Name, string Email = "none");

    public record TaggedContact(string Name, params string[] Tags);

    public record Sized(string Name, int Size);

    public record DefaultSized(string Name, int Size = 5);

    public class SettableContact { public string Name { get; set; } = ""; public string Email { get; set; } = ""; }

    public class InitContact { public string Name { get; init; } = ""; public string Email { get; init; } = ""; }

    private sealed record ParityCase(bool Reported, Func<MapperConfiguration> Build, Func<IMapper, bool> MapPassesDefault);

    private static ParityCase Case<TDestination>(
        bool reported, Action<IMappingExpression<Person, TDestination>> configure, Func<TDestination, bool> isTheFallback)
        => new(reported,
            () => TestMappers.ConfigurationFor(maps => configure(maps.Add<Person, TDestination>(MemberList.None))),
            mapper => isTheFallback(mapper.Map<Person, TDestination>(new Person { Name = "Ada", Email = "ada@example.com" })));

    private static readonly Dictionary<string, ParityCase> Cases = new()
    {
        ["an ignored string parameter with no default"] =
            Case<Contact>(true, map => map.ForMember(d => d.Email, o => o.Ignore()), d => d.Email is null),
        ["an ignored int parameter with no default"] =
            Case<Sized>(true, map => map.ForMember(d => d.Size, o => o.Ignore()), d => d.Size == 0),
        ["an ignored parameter with a declared default"] =
            Case<DefaultSized>(false, map => map.ForMember(d => d.Size, o => o.Ignore()), d => d.Size == 0),
        ["an ignored params array"] =
            Case<TaggedContact>(false, map => map.ForMember(d => d.Tags, o => o.Ignore()), d => d.Tags is null),
        ["a parameter the source feeds"] = Case<Contact>(false, _ => { }, d => d.Email is null),
    };

    public static TheoryData<string> CaseNames => new(Cases.Keys);

    private static void AssertRule(MapperConfiguration config)
        => config.AssertConfigurationIsValid(ValidationRules.IgnoredConstructorParameter);

    private static MapperConfiguration IgnoringEmail<TDestination>(Expression<Func<TDestination, string>> email)
        => TestMappers.ConfigurationFor(maps => maps.Add<Person, TDestination>().ForMember(email, o => o.Ignore()));

    [Fact]
    public void IgnoredConstructorParameter_NoDeclaredDefault_NamesTheParameterAndItsType()
    {
        var act = () => AssertRule(IgnoringEmail<Contact>(d => d.Email));

        act.Should().Throw<DeltaMapperException>().WithMessage("*'Email'*'Contact'*(source: 'Person')*default('String')*");
    }

    [Fact]
    public void IgnoredConstructorParameter_RuleNotRequested_PlainAssertPassesAndMapGivesDefault()
    {
        var config = IgnoringEmail<Contact>(d => d.Email);

        var plain = () => config.AssertConfigurationIsValid();
        var contact = config.CreateMapper().Map<Person, Contact>(new Person { Name = "Ada", Email = "ada@example.com" });

        plain.Should().NotThrow();
        contact.Email.Should().BeNull();
    }

    [Fact]
    public void IgnoredConstructorParameter_DeclaredDefault_IsNotReportedAndMapUsesIt()
    {
        var config = IgnoringEmail<OptionalContact>(d => d.Email);

        var act = () => AssertRule(config);

        act.Should().NotThrow();
        config.CreateMapper().Map<Person, OptionalContact>(new Person { Email = "x" }).Email.Should().Be("none");
    }

    [Fact]
    public void IgnoredConstructorParameter_ParamsArray_IsNotReported()
    {
        var config = TestMappers.ConfigurationFor(maps => maps.Add<Person, TaggedContact>(MemberList.None).ForMember(d => d.Tags, o => o.Ignore()));

        var act = () => AssertRule(config);

        act.Should().NotThrow();
    }

    [Fact]
    public void IgnoredConstructorParameter_IgnoredSettableAndInitMembers_AreNotReported()
    {
        var config = TestMappers.ConfigurationFor(maps =>
        {
            maps.Add<Person, SettableContact>().ForMember(d => d.Email, o => o.Ignore());
            maps.Add<Person, InitContact>().ForMember(d => d.Email, o => o.Ignore());
        });

        var act = () => AssertRule(config);

        act.Should().NotThrow();
    }

    [Fact]
    public void IgnoredConstructorParameter_ParameterMappedFromTheSource_IsNotReported()
    {
        var config = TestMappers.ConfigurationFor(maps => maps.Add<Person, Contact>());

        var act = () => AssertRule(config);

        act.Should().NotThrow();
    }

    [Theory]
    [MemberData(nameof(CaseNames))]
    public void IgnoredConstructorParameter_ReportsAParameterExactlyWhenMapPassesItsDefault(string name)
    {
        var parity = Cases[name];
        var config = parity.Build();

        var rule = () => AssertRule(config);

        parity.MapPassesDefault(config.CreateMapper()).Should().Be(parity.Reported);
        if (parity.Reported)
            rule.Should().Throw<DeltaMapperException>();
        else
            rule.Should().NotThrow();
    }
}
