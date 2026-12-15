using DeltaMapper.Configuration;
using FluentAssertions;
using Xunit;
using static DeltaMapper.UnitTests.TestMappers;

namespace DeltaMapper.UnitTests;

/// <summary>A destination built by a constructor takes a passed instance's value for a skipped null.</summary>
public class SkipNullConstructedDestinationTests
{
    public class AccountForm
    {
        public string? Name { get; set; }
        public string? Nickname { get; set; }
        public int? Age { get; set; }
        public string? Note { get; set; }
        public string? Label { get; set; }
        public bool Sent { get; set; }
    }

    public record Account(string? Name, string? Nickname, int Age)
    {
        public string? Note { get; init; }
        public string? Label { get; set; }
    }

    public record Greeting(string Name, string? Nickname = "none");

    public class GreetingForm
    {
        public string Name { get; set; } = "";
        public string? Nickname { get; set; }
    }

    private static Account Passed() => new("Ann", "Ace", 41) { Note = "note", Label = "label" };

    private static IMapper AccountMapper(bool skips = true, Action<MapperConfigurationBuilder>? builder = null)
        => ConfigurationFor(p => p.Add<AccountForm, Account>(), cfg =>
        {
            if (skips)
                cfg.SkipNullSourceMembers();
            builder?.Invoke(cfg);
        }).CreateMapper();

    [Fact]
    public void Map_PassedInstance_NewInstanceTakesItsValueForEachSkippedNull()
    {
        var passed = Passed();

        var result = AccountMapper().Map(new AccountForm { Name = "Bea" }, passed);

        result.Should().NotBeSameAs(passed, "a constructed record is a new instance");
        result.Should().BeEquivalentTo(passed with { Name = "Bea" }, "parameters, init and settable members keep their value");
    }

    [Fact]
    public void Map_PassedInstance_ValuesThatAreNotNullAreWritten()
    {
        var form = new AccountForm { Name = "Bea", Nickname = "", Age = 0, Note = "n2", Label = "l2" };

        var result = AccountMapper().Map(form, Passed());

        result.Should().Be(new Account("Bea", "", 0) { Note = "n2", Label = "l2" });
    }

    [Fact]
    public void Map_NoPassedInstance_NullsAreWrittenAsBefore()
    {
        var result = AccountMapper().Map<AccountForm, Account>(new AccountForm());

        result.Should().Be(new Account(null, null, 0), "a parameter needs a value, so a null is passed as it was");
        result.Note.Should().BeNull();
    }

    [Fact]
    public void Map_NoPassedInstance_ParameterWithADefaultStillTakesTheNull()
    {
        var mapper = ConfigurationFor(p => p.Add<GreetingForm, Greeting>(), cfg => cfg.SkipNullSourceMembers()).CreateMapper();

        var result = mapper.Map<GreetingForm, Greeting>(new GreetingForm());

        result.Nickname.Should().BeNull("with no instance passed, the result is the one before the map skipped nulls");
    }

    [Fact]
    public void Map_PassedInstance_ParameterWithADefaultTakesThePassedValue()
    {
        var mapper = ConfigurationFor(p => p.Add<GreetingForm, Greeting>(), cfg => cfg.SkipNullSourceMembers()).CreateMapper();

        var result = mapper.Map(new GreetingForm { Name = "Cy" }, new Greeting("Cy", "Chip"));

        result.Nickname.Should().Be("Chip");
    }

    [Fact]
    public void Map_MapFromThatReturnsNull_TakesThePassedValue()
    {
        var mapper = ConfigurationFor(
            p => p.Add<AccountForm, Account>()
                .ForMember(d => d.Nickname, o => o.MapFrom(s => s.Nickname == null ? null : s.Nickname.ToUpperInvariant()))
                .ForMember(d => d.Label, o => o.MapFrom(s => s.Label == null ? null : s.Label.ToUpperInvariant())),
            cfg => cfg.SkipNullSourceMembers()).CreateMapper();

        var result = mapper.Map(new AccountForm { Name = "Ann" }, Passed());

        result.Nickname.Should().Be("Ace");
        result.Label.Should().Be("label");
    }

    [Fact]
    public void Map_FillingInPlace_KeepsTheSameInstanceAndItsValue()
    {
        var mapper = AccountMapper(builder: cfg => cfg.FillExistingDestinationsInPlace());
        var passed = Passed();

        var result = mapper.Map(new AccountForm { Name = "Bea" }, passed);

        result.Should().BeSameAs(passed);
        result.Label.Should().Be("label");
        result.Name.Should().Be("Ann", "a parameter that has no setter is not written in place");
    }

    [Fact]
    public void Patch_SkippedNulls_ReportNoChange()
    {
        var diff = AccountMapper().Patch(new AccountForm { Name = "Ann" }, Passed());

        diff.HasChanges.Should().BeFalse();
        diff.Result.Should().Be(Passed());
    }

    [Fact]
    public void Patch_WithoutTheSetting_ReportsEachNullAsAChange()
    {
        var diff = AccountMapper(skips: false).Patch(new AccountForm { Name = "Ann" }, Passed());

        diff.Changes.Select(change => change.PropertyName).Should().Contain(["Nickname", "Age", "Note", "Label"]);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Map_ConditionThatIsFalse_TakesThePassedValueEvenForAMemberThatAcceptsNulls(bool substitutes)
    {
        var mapper = ConfigurationFor(
            p => p.Add<AccountForm, Account>()
                .ForMember(d => d.Nickname, o => Accept(o, substitutes))
                .ForMember(d => d.Note, o => Accept(o, substitutes)),
            cfg => cfg.SkipNullSourceMembers()).CreateMapper();

        var result = mapper.Map(new AccountForm { Name = "Bea", Sent = false }, Passed());

        result.Nickname.Should().Be("Ace", "a false condition leaves the member as it was, whatever a null would do");
        result.Note.Should().Be("note");
    }

    [Fact]
    public void Map_ConditionThatHoldsBesideAllowNull_WritesTheNull()
    {
        var mapper = ConfigurationFor(
            p => p.Add<AccountForm, Account>().ForMember(d => d.Nickname, o => Accept(o, substitutes: false)),
            cfg => cfg.SkipNullSourceMembers()).CreateMapper();

        var result = mapper.Map(new AccountForm { Name = "Bea", Sent = true }, Passed());

        result.Nickname.Should().BeNull();
    }

    private static void Accept(IMemberOptions<AccountForm> options, bool substitutes)
    {
        if (substitutes)
            options.NullSubstitute("n/a");
        else
            options.AllowNull();
        options.Condition(s => s.Sent);
    }

    public class Roster
    {
        public Roster(List<string> items, int count)
        {
            Items = items;
            Count = count;
        }

        public IReadOnlyList<string> Items { get; }
        public int? Count { get; }
    }

    public class RosterForm
    {
        public List<string>? Items { get; set; }
        public int? Count { get; set; }
    }

    [Fact]
    public void Map_ParameterNarrowerThanItsProperty_TakesThePassedValueThatFits()
    {
        var mapper = ConfigurationFor(p => p.Add<RosterForm, Roster>(), cfg => cfg.SkipNullSourceMembers()).CreateMapper();
        var passedItems = new List<string> { "a" };

        var result = mapper.Map(new RosterForm(), new Roster(passedItems, 5));

        result.Items.Should().BeSameAs(passedItems, "the property holds a List<string>, which the parameter takes");
        result.Count.Should().Be(5, "a boxed int fits the int parameter");
    }

    public class Holder
    {
        public Holder(List<string> items) => Items = items;

        public IReadOnlyList<string> Items { get; set; }
    }

    public class HolderForm { public List<string>? Items { get; set; } }

    [Fact]
    public void Map_ParameterNarrowerThanItsProperty_GetsItsFallbackForAValueThatDoesNotFit()
    {
        var mapper = ConfigurationFor(p => p.Add<HolderForm, Holder>(), cfg => cfg.SkipNullSourceMembers()).CreateMapper();
        var passed = new Holder([]) { Items = new[] { "a" } };

        var result = mapper.Map(new HolderForm(), passed);

        result.Items.Should().BeNull("an array is not a List<string>, so the parameter takes what it took before the setting");
    }

    public class SealedEntity
    {
        private SealedEntity() { }

        public static SealedEntity Of(string name, string note) => new() { Name = name, Note = note };

        public string? Name { get; init; }
        public string? Note { get; set; }
    }

    public class EntityForm
    {
        public string? Name { get; set; }
        public string? Note { get; set; }
    }

    [Fact]
    public void Map_ClassWithOnlyAPrivateConstructor_TakesThePassedValuesForNullSources()
    {
        var mapper = ConfigurationFor(p => p.Add<EntityForm, SealedEntity>(), cfg => cfg.SkipNullSourceMembers()).CreateMapper();
        var passed = SealedEntity.Of("old", "old note");

        var result = mapper.Map(new EntityForm { Note = "new note" }, passed);

        result.Name.Should().Be("old");
        result.Note.Should().Be("new note");
    }

    public interface IPetForm { string? Name { get; } }
    public class CatForm : IPetForm { public string? Name { get; set; } }
    public class StrayForm : IPetForm { public string? Name { get; set; } }
    public class PetCard { public string? Name { get; set; } }
    public record ZooForm(IPetForm? Pet);
    public record Zoo(PetCard? Pet);

    [Fact]
    public void Map_InstanceWithNoMapInItsClassChain_TakesThePassedValue()
    {
        var mapper = ConfigurationFor(
            p =>
            {
                p.Add<ZooForm, Zoo>();
                p.Add<CatForm, PetCard>();
            },
            cfg => cfg.SkipNullSourceMembers()).CreateMapper();
        var passed = new Zoo(new PetCard { Name = "old" });

        var result = mapper.Map(new ZooForm(new StrayForm { Name = "stray" }), passed);

        result.Pet.Should().BeSameAs(passed.Pet, "no map reaches the instance, so the member is skipped");
    }

    public class Identified
    {
        public Identified(in int id) => Id = id;

        public int Id { get; }
    }

    public class IdentifiedForm { public int? Id { get; set; } }

    [Theory]
    [InlineData(null, 5)]
    [InlineData(3, 3)]
    public void Map_InParameterConstructor_TakesThePassedValueForANullSource(int? sent, int expected)
    {
        var mapper = ConfigurationFor(p => p.Add<IdentifiedForm, Identified>(), cfg => cfg.SkipNullSourceMembers()).CreateMapper();

        var result = mapper.Map(new IdentifiedForm { Id = sent }, new Identified(5));

        result.Id.Should().Be(expected);
    }

    public struct Spot { public int X { get; set; } }
    public class SpotForm { public int X { get; set; } }
    public class PlotForm { public string? Name { get; set; } public SpotForm? Where { get; set; } }
    public record Plot(string Name) { public Spot Where { get; init; } }

    [Fact]
    public void Map_AllowNullStructMemberWithANullSource_TakesThePassedValue()
    {
        var mapper = ConfigurationFor(
            p =>
            {
                p.Add<PlotForm, Plot>().ForMember(d => d.Where, o => o.AllowNull());
                p.Add<SpotForm, Spot>();
            },
            cfg => cfg.SkipNullSourceMembers()).CreateMapper();

        var result = mapper.Map(new PlotForm { Name = "plot" }, new Plot("plot") { Where = new Spot { X = 7 } });

        result.Where.X.Should().Be(7, "a struct cannot hold a null, so the null source skips and the passed value stays");
    }
}
