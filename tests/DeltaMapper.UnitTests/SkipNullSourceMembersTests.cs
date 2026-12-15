using DeltaMapper.Configuration;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using Xunit;
using static DeltaMapper.UnitTests.TestMappers;

namespace DeltaMapper.UnitTests;

/// <summary>A map that skips null source members leaves each such destination member as it is.</summary>
public class SkipNullSourceMembersTests
{
    public enum Level { Low, High }

    public class CustomerForm { public string? Name { get; set; } }
    public class CustomerCard { public string? Name { get; set; } = "old"; }

    public class Form
    {
        public string? Name { get; set; }
        public string? Nickname { get; set; }
        public int? Age { get; set; }
        public Level? Level { get; set; }
        public List<string>? Tags { get; set; }
        public Dictionary<string, int>? Scores { get; set; }
        public CustomerForm? Customer { get; set; }
        public int Code { get; set; }
        public bool NameWasSent { get; set; }
    }

    public class Card
    {
        public string? Name { get; set; } = "old";
        public string? Nickname { get; set; } = "old nick";
        public int Age { get; set; } = 30;
        public Level Level { get; set; } = Level.High;
        public List<string>? Tags { get; set; } = ["old"];
        public Dictionary<string, int>? Scores { get; set; } = new() { ["old"] = 1 };
        public CustomerCard? Customer { get; set; } = new();
        public string? CustomerName { get; set; } = "old customer";
        public string? Code { get; set; } = "old code";
    }

    private static IMapper MapperWith(
        Action<MapsProfile> maps, bool global = true, Action<MapperConfigurationBuilder>? builder = null)
        => ConfigurationFor(maps, cfg =>
        {
            if (global)
                cfg.SkipNullSourceMembers();
            builder?.Invoke(cfg);
        }).CreateMapper();

    private static IMapper CardMapper(Action<IMappingExpression<Form, Card>>? configure = null, bool global = true)
        => MapperWith(p =>
        {
            configure?.Invoke(p.Add<Form, Card>());
            if (configure == null)
                p.Add<Form, Card>();
            p.Add<CustomerForm, CustomerCard>();
        }, global, cfg => cfg.CreateTypeConverter<int, string?>(code => $"code {code}"));

    private static Form AllNull() => new();

    [Fact]
    public void Map_OntoAnExistingDestination_NullSourceMembersKeepTheirValue()
    {
        var existing = new Card();
        var oldCustomer = existing.Customer;

        var result = CardMapper().Map(new Form { Code = 7 }, existing);

        result.Name.Should().Be("old");
        result.Nickname.Should().Be("old nick");
        result.Age.Should().Be(30, "a null int? into int is skipped, not written as 0");
        result.Level.Should().Be(Level.High, "a null enum is skipped, not thrown for");
        result.Tags.Should().Equal("old");
        result.Scores.Should().Equal(new Dictionary<string, int> { ["old"] = 1 });
        result.Customer.Should().BeSameAs(oldCustomer);
        result.CustomerName.Should().Be("old customer");
    }

    [Fact]
    public void Map_OntoAnExistingDestination_ValuesThatAreNotNullAreWritten()
    {
        var form = new Form
        {
            Name = "new", Nickname = "", Age = 0, Level = Level.Low, Tags = [], Scores = new(),
            Customer = new CustomerForm { Name = "Cy" },
        };

        var result = CardMapper().Map(form, new Card());

        result.Name.Should().Be("new");
        result.Nickname.Should().BeEmpty("an empty string is a value");
        result.Age.Should().Be(0, "a zero is a value");
        result.Level.Should().Be(Level.Low);
        result.Tags.Should().BeEmpty("an empty list clears the old one");
        result.Scores.Should().BeEmpty();
        result.Customer!.Name.Should().Be("Cy");
        result.CustomerName.Should().Be("Cy");
    }

    [Fact]
    public void Map_ToANewDestination_KeepsTheInitializerOfEachNullMember()
    {
        var result = CardMapper().Map<Form, Card>(AllNull());

        result.Name.Should().Be("old");
        result.Age.Should().Be(30);
        result.Tags.Should().Equal("old");
    }

    [Fact]
    public void Map_NestedObjectThatIsNotNull_IsMappedToANewObject()
    {
        var existing = new Card();
        var oldCustomer = existing.Customer;

        var result = CardMapper().Map(new Form { Customer = new CustomerForm() }, existing);

        result.Customer.Should().NotBeSameAs(oldCustomer);
        result.Customer!.Name.Should().Be("old", "the child map skips the null too, so the new object keeps its initializer");
    }

    [Fact]
    public void Map_FlattenedPathWithANullLink_KeepsTheMember()
    {
        var result = CardMapper().Map(new Form { Customer = null }, new Card());

        result.CustomerName.Should().Be("old customer");
    }

    [Fact]
    public void Map_NullSubstituteMember_GetsItsSubstituteNotSkipped()
    {
        var mapper = CardMapper(map => map.ForMember(d => d.Name, o => o.NullSubstitute("n/a")));

        var result = mapper.Map(AllNull(), new Card());

        result.Name.Should().Be("n/a");
    }

    [Fact]
    public void Map_MapFromThatReturnsNull_KeepsTheMember()
    {
        var mapper = CardMapper(map => map.ForMember(
            d => d.Nickname, o => o.MapFrom(s => s.Name == null ? null : s.Name.ToUpperInvariant())));

        var kept = mapper.Map(AllNull(), new Card());
        var written = mapper.Map(new Form { Name = "ann" }, new Card());

        kept.Nickname.Should().Be("old nick");
        written.Nickname.Should().Be("ANN");
    }

    [Fact]
    public void Map_MapFromThatReturnsANullNestedObject_KeepsTheMember()
    {
        var mapper = CardMapper(map => map.ForMember(d => d.Customer, o => o.MapFrom(s => s.Customer)));
        var existing = new Card();
        var oldCustomer = existing.Customer;

        var result = mapper.Map(AllNull(), existing);

        result.Customer.Should().BeSameAs(oldCustomer);
    }

    [Fact]
    public void Map_ConverterThatReturnsNullForANonNullSource_WritesTheNull()
    {
        var mapper = MapperWith(
            p => p.Add<Form, Card>(),
            builder: cfg => cfg.CreateTypeConverter<int, string?>(_ => null));

        var result = mapper.Map(new Form { Code = 7 }, new Card());

        result.Code.Should().BeNull("the source value is not null; the converter's null is the result");
    }

    [Fact]
    public void Map_ConditionThatIsFalse_SkipsAMemberWhoseValueIsNotNull()
    {
        var mapper = CardMapper(map => map.ForMember(d => d.Name, o => o.Condition(s => s.NameWasSent)));

        var result = mapper.Map(new Form { Name = "new" }, new Card());

        result.Name.Should().Be("old");
    }

    [Theory]
    [InlineData(true, null)]
    [InlineData(false, "old")]
    public void Map_AllowNullWithACondition_WritesTheNullOnlyWhenTheConditionHolds(bool nameWasSent, string? expected)
    {
        var mapper = CardMapper(map => map.ForMember(d => d.Name, o =>
        {
            o.AllowNull();
            o.Condition(s => s.NameWasSent);
        }));

        var result = mapper.Map(new Form { NameWasSent = nameWasSent }, new Card());

        result.Name.Should().Be(expected);
    }

    [Fact]
    public void Map_AllowNull_LetsThatMemberTakeANullWhileOthersAreSkipped()
    {
        var mapper = CardMapper(map => map.ForMember(d => d.Nickname, o => o.AllowNull()));

        var result = mapper.Map(AllNull(), new Card());

        result.Nickname.Should().BeNull();
        result.Name.Should().Be("old");
    }

    [Fact]
    public void Map_MapSettingFalse_OptsOneMapOutOfTheGlobalSetting()
    {
        var mapper = CardMapper(map => map.SkipNullSourceMembers(false));

        var result = mapper.Map(new Form { Level = Level.Low }, new Card());

        result.Name.Should().BeNull();
        result.Age.Should().Be(0);
    }

    [Fact]
    public void Map_MapSettingTrueWithNoGlobalSetting_SkipsInThatMapOnly()
    {
        var mapper = MapperWith(p =>
        {
            p.Add<Form, Card>().SkipNullSourceMembers();
            p.Add<CustomerForm, CustomerCard>();
        }, global: false);

        var skipped = mapper.Map(AllNull(), new Card());
        var written = mapper.Map(new CustomerForm(), new CustomerCard());

        skipped.Name.Should().Be("old");
        written.Name.Should().BeNull("the other map does not skip");
    }

    [Fact]
    public void Map_WithNoSetting_WritesNulls()
    {
        var result = CardMapper(global: false).Map(new Form { Level = Level.Low }, new Card());

        result.Name.Should().BeNull();
    }

    [Fact]
    public void Map_MapFromBesideANullSubstitute_SkipsTheNullAndWritesNoSubstitute()
    {
        var mapper = CardMapper(map => map.ForMember(d => d.Nickname, o =>
        {
            o.MapFrom(s => s.Nickname);
            o.NullSubstitute("n/a");
        }));

        var result = mapper.Map(AllNull(), new Card());

        result.Nickname.Should().Be("old nick", "a NullSubstitute is ignored beside a MapFrom, so the null is skipped");
    }

    [Fact]
    public void Map_FlattenedPathWithANullLeaf_KeepsTheMember()
    {
        var result = CardMapper().Map(new Form { Customer = new CustomerForm { Name = null } }, new Card());

        result.CustomerName.Should().Be("old customer");
    }

    internal sealed class NullNicknameResolver : IMemberResolver<Form, string?>
    {
        public string? Resolve(Form source) => null;
    }

    [Fact]
    public void Map_MemberResolverThatReturnsNull_KeepsTheMember()
    {
        var config = ConfigurationFor(
            p => p.Add<Form, Card>().ForMember(d => d.Nickname, o => o.MapFrom<NullNicknameResolver, string?>()),
            cfg => cfg.SkipNullSourceMembers());
        using var provider = new ServiceCollection().AddTransient<NullNicknameResolver>().BuildServiceProvider();

        var result = config.CreateMapper(provider).Map(AllNull(), new Card());

        result.Nickname.Should().Be("old nick");
    }

    [Fact]
    public void ProjectTo_IgnoresTheSetting()
    {
        var config = ConfigurationFor(
            p =>
            {
                p.Add<Form, Card>().ForMember(d => d.Code, o => o.Ignore());
                p.Add<CustomerForm, CustomerCard>();
            },
            cfg => cfg.SkipNullSourceMembers());

        var projected = new[] { new Form { Age = 5, Level = Level.Low, Customer = new CustomerForm() } }.AsQueryable().Select(config.GetProjection<Form, Card>()).Single();

        projected.Name.Should().BeNull("a query has no destination whose value a skipped member could keep");
    }

    [Fact]
    public void Patch_WithNullSourceMembers_ReportsNoChangeForThem()
    {
        var mapper = CardMapper();

        var diff = mapper.Patch(new Form { Code = 7 }, new Card { Code = "code 7" });

        diff.HasChanges.Should().BeFalse();
    }
}
