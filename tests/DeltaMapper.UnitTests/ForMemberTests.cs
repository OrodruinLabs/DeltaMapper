using System.Linq.Expressions;
using DeltaMapper.Configuration;
using DeltaMapper.UnitTests.TestModels;
using FluentAssertions;
using Xunit;
using static DeltaMapper.UnitTests.TestMappers;

namespace DeltaMapper.UnitTests;

public class ForMemberTests
{
    // FM-01: MapFrom applies a custom resolver to compute FullName
    [Fact]
    public void ForMember_MapFrom_AppliesCustomResolver()
    {
        var config = MapperConfiguration.Create(cfg =>
            cfg.AddProfile<FM01Profile>());
        var mapper = config.CreateMapper();

        var user = new User { Id = 1, FirstName = "Jane", LastName = "Smith", Email = "jane@test.com", Age = 28 };
        var dto = mapper.Map<User, UserSummaryDto>(user);

        dto.FullName.Should().Be("Jane Smith");
    }

    private class FM01Profile : Profile
    {
        public FM01Profile()
        {
            CreateMap<User, UserSummaryDto>()
                .ForMember(d => d.FullName, o => o.MapFrom(s => $"{s.FirstName} {s.LastName}"));
        }
    }

    // FM-02: MapFrom with a complex expression (derived value)
    [Fact]
    public void ForMember_MapFrom_WithComplexExpression()
    {
        var config = MapperConfiguration.Create(cfg =>
            cfg.AddProfile<FM02Profile>());
        var mapper = config.CreateMapper();

        // Email length: "john@test.com" = 13 characters — mapped into FullName via complex expression
        var user = new User { Id = 2, FirstName = "John", LastName = "Doe", Email = "john@test.com", Age = 35 };
        var dto = mapper.Map<User, UserSummaryDto>(user);

        // FullName derived from email character count
        dto.FullName.Should().Be("Email length: 13");
    }

    private class FM02Profile : Profile
    {
        public FM02Profile()
        {
            CreateMap<User, UserSummaryDto>()
                .ForMember(d => d.FullName, o => o.MapFrom(s => $"Email length: {s.Email.Length}"));
        }
    }

    // FM-03: Ignore skips the property, leaving it at default
    [Fact]
    public void ForMember_Ignore_SkipsProperty()
    {
        var config = MapperConfiguration.Create(cfg =>
            cfg.AddProfile<FM03Profile>());
        var mapper = config.CreateMapper();

        var user = new User { Id = 3, FirstName = "Alice", LastName = "Wonder", Email = "alice@test.com", Age = 22 };
        var dto = mapper.Map<User, UserDto>(user);

        dto.Email.Should().Be(string.Empty);
    }

    private class FM03Profile : Profile
    {
        public FM03Profile()
        {
            CreateMap<User, UserDto>()
                .ForMember(d => d.Email, o => o.Ignore());
        }
    }

    // FM-04: Ignoring one property does not affect others
    [Fact]
    public void ForMember_Ignore_DoesNotAffectOtherProperties()
    {
        var config = MapperConfiguration.Create(cfg =>
            cfg.AddProfile<FM04Profile>());
        var mapper = config.CreateMapper();

        var user = new User { Id = 4, FirstName = "Bob", LastName = "Builder", Email = "bob@test.com", Age = 40 };
        var dto = mapper.Map<User, UserDto>(user);

        dto.Id.Should().Be(4);
        dto.FirstName.Should().Be("Bob");
        dto.LastName.Should().Be("Builder");
        dto.Age.Should().Be(40);
        dto.Email.Should().Be(string.Empty); // ignored
    }

    private class FM04Profile : Profile
    {
        public FM04Profile()
        {
            CreateMap<User, UserDto>()
                .ForMember(d => d.Email, o => o.Ignore());
        }
    }

    // FM-05: NullSubstitute uses the substitute value when source is null
    [Fact]
    public void ForMember_NullSubstitute_WhenSourceIsNull_UsesSubstitute()
    {
        var config = MapperConfiguration.Create(cfg =>
            cfg.AddProfile<FM05Profile>());
        var mapper = config.CreateMapper();

        var user = new User { Id = 5, FirstName = "Carol", LastName = "White", Email = null!, Age = 30 };
        var dto = mapper.Map<User, UserSummaryDto>(user);

        dto.Email.Should().Be("N/A");
    }

    private class FM05Profile : Profile
    {
        public FM05Profile()
        {
            CreateMap<User, UserSummaryDto>()
                .ForMember(d => d.FullName, o => o.MapFrom(s => $"{s.FirstName} {s.LastName}"))
                .ForMember(d => d.Email, o => o.NullSubstitute("N/A"));
        }
    }

    // FM-06: NullSubstitute does not override a present source value
    [Fact]
    public void ForMember_NullSubstitute_WhenSourceHasValue_UsesSourceValue()
    {
        var config = MapperConfiguration.Create(cfg =>
            cfg.AddProfile<FM06Profile>());
        var mapper = config.CreateMapper();

        var user = new User { Id = 6, FirstName = "Dave", LastName = "Brown", Email = "dave@test.com", Age = 45 };
        var dto = mapper.Map<User, UserSummaryDto>(user);

        dto.Email.Should().Be("dave@test.com");
    }

    private class FM06Profile : Profile
    {
        public FM06Profile()
        {
            CreateMap<User, UserSummaryDto>()
                .ForMember(d => d.FullName, o => o.MapFrom(s => $"{s.FirstName} {s.LastName}"))
                .ForMember(d => d.Email, o => o.NullSubstitute("N/A"));
        }
    }

    // FM-07: Multiple ForMember overrides on the same mapping are all respected
    [Fact]
    public void ForMember_MultipleOverrides_AllApplied()
    {
        var config = MapperConfiguration.Create(cfg =>
            cfg.AddProfile<FM07Profile>());
        var mapper = config.CreateMapper();

        var user = new User { Id = 7, FirstName = "Eve", LastName = "Adams", Email = null!, Age = 33 };
        var dto = mapper.Map<User, UserSummaryDto>(user);

        dto.Id.Should().Be(7);
        dto.FullName.Should().Be("Eve Adams");
        dto.Email.Should().Be("no-email");
    }

    private class FM07Profile : Profile
    {
        public FM07Profile()
        {
            CreateMap<User, UserSummaryDto>()
                .ForMember(d => d.FullName, o => o.MapFrom(s => $"{s.FirstName} {s.LastName}"))
                .ForMember(d => d.Email, o => o.NullSubstitute("no-email"));
        }
    }

    // ── The destination member must be a direct member ───────────────────────

    private const string NotAMemberMessage = "Expression must be a member access expression*";
    private const string MapFromMessage = "ForMember names a direct member of the destination; use MapFrom on";
    private const string MappedValue = "mapped";
    private const string SourceValue = "from source";
    private const string InitialValue = "initial";

    private static readonly Raw StaticSource = new();

    public readonly record struct Money(string Label)
    {
        public static implicit operator string(Money money) => money.Label;
    }

    public sealed class Raw
    {
        public string Value { get; set; } = MappedValue;
        public int Number { get; set; } = 7;
        public Address Home { get; set; } = new() { City = SourceValue };
        public Money Money { get; set; } = new(SourceValue);
    }

    public sealed class Place { public string City { get; set; } = ""; }

    public sealed class Address
    {
        public string City { get; set; } = "";
        public Place Place { get; set; } = new();
        public Address GetSelf() => this;
    }

    public interface IHasLabel { string Label { get; set; } }

    public interface IHasHome { Address Home { get; set; } }

    public class Named { public string Name { get; set; } = ""; }

    public sealed class Wrapper
    {
        public string Name { get; set; } = "";

        public static explicit operator Wrapper(Person person) => new() { Name = person.Name };
    }

    public sealed class Person : Named, IHasLabel, IHasHome
    {
        public string Tag = "";
        public string Label { get; set; } = "";
        public int Count { get; set; }
        public Money Money { get; set; } = new(InitialValue);
        public Address Home { get; set; } = new();
        public Address[] Homes { get; set; } = [];
        public List<Address> HomeList { get; set; } = [];
        public Address GetHome() => Home;
        public static string Shared { get; set; } = "";
    }

    private static Person MapPerson(Action<IMappingExpression<Raw, Person>> configure)
    {
        var config = ConfigurationFor(maps => configure(maps.Add<Raw, Person>(MemberList.None)));
        return config.CreateMapper().Map<Raw, Person>(new Raw());
    }

    private static void MapNameThroughDoubleCast<TDst>(IMappingExpression<Raw, TDst> map)
        where TDst : class
        => map.ForMember(d => ((Named)(object)d).Name, o => o.MapFrom(s => s.Value));

    public static TheoryData<Expression<Func<Person, string>>, Func<Person, string>> DirectMembers => new()
    {
        { d => d.Name, p => p.Name },
        { d => ((Named)d).Name, p => p.Name },
        { d => ((IHasLabel)d).Label, p => p.Label },
        { d => ((Named)(object)d).Name, p => p.Name },
        { d => ((IHasLabel)(object)d).Label, p => p.Label },
        { d => ((Named)(Named)d).Name, p => p.Name },
        { d => (d as Named)!.Name, p => p.Name },
        { d => (d as IHasLabel)!.Label, p => p.Label },
    };

    public static TheoryData<Expression<Func<Person, object?>>, string> NestedMembers => new()
    {
        { d => d.Home.City, "Home" },
        { d => d.Home.Place.City, "Home" },
        { d => d.Name.Length, "Name" },
        { d => ((IHasHome)d).Home.City, "Home" },
        { d => ((IHasHome)(object)d).Home.City, "Home" },
        { d => (d as IHasHome)!.Home.City, "Home" },
        { d => ((Address)(object)d.Home).City, "Home" },
        { d => (d.Home as Address)!.Place.City, "Home" },
    };

    public static TheoryData<Expression<Func<Person, object?>>> NoDestinationMember => new()
    {
        { d => Person.Shared },
        { d => StaticSource.Value },
        { d => d.GetHome().City },
        { d => d.Home.GetSelf().City },
        { d => d.Home.GetSelf().Place.City },
        { d => d.Homes[0].City },
        { d => d.Homes[0] },
        { d => d.HomeList[0].City },
        { d => ((Wrapper)d).Name },
    };

    [Theory]
    [MemberData(nameof(DirectMembers))]
    public void ForMember_DirectMember_IsConfigured(Expression<Func<Person, string>> member, Func<Person, string> read)
    {
        var person = MapPerson(m => m.ForMember(member, o => o.MapFrom(s => s.Value)));

        read(person).Should().Be(MappedValue, because: "the rule names {0}", member);
    }

    [Fact]
    public void ForMember_DirectMemberOfAGenericDestinationWithNoBaseClass_IsConfigured()
    {
        var person = MapPerson(MapNameThroughDoubleCast);

        person.Name.Should().Be(MappedValue);
    }

    [Fact]
    public void ForMember_Field_IsStillAccepted()
    {
        var act = () => MapPerson(m => m.ForMember(d => d.Tag, o => o.MapFrom(s => s.Value)));

        act.Should().NotThrow(because: "origin/main accepts a field, which the map then leaves alone");
    }

    [Fact]
    public void ForMember_MemberBoxedByAConvert_IsConfigured()
    {
        MapPerson(m => m.ForMember<object>(d => d.Count, o => o.MapFrom(s => s.Number))).Count.Should().Be(7);
    }

    [Fact]
    public void ForMember_IgnoredNestedObject_IsNotMapped()
    {
        var person = MapPerson(m => m.ForMember(d => d.Home, o => o.Ignore()));

        person.Home.City.Should().BeEmpty(because: "without the Ignore Home takes the source's Home, whose City is set");
    }

    [Fact]
    public void ForMember_MemberConvertedByAnImplicitOperatorAroundTheBody_IsConfigured()
    {
        var person = MapPerson(m => m.ForMember<string>(d => d.Money, o => o.Ignore()));

        person.Money.Label.Should().Be(InitialValue, because: "Money would take the source's Money without the Ignore");
    }

    [Theory]
    [MemberData(nameof(NestedMembers))]
    public void ForMember_NestedMember_NamesTheDestinationMemberTheMapFromBelongsOn(
        Expression<Func<Person, object?>> member, string root)
    {
        var act = () => MapPerson(m => m.ForMember(member, o => o.Ignore()));

        act.Should().Throw<ArgumentException>().WithMessage($"{MapFromMessage} '{root}'.*")
            .Which.ParamName.Should().Be("destinationMember");
    }

    [Theory]
    [MemberData(nameof(NoDestinationMember))]
    public void ForMember_ExpressionWithNoDestinationMember_ThrowsTheMemberAccessError(
        Expression<Func<Person, object?>> member)
    {
        var act = () => MapPerson(m => m.ForMember(member, o => o.Ignore()));

        act.Should().Throw<ArgumentException>().WithMessage(NotAMemberMessage)
            .Which.ParamName.Should().Be("destinationMember");
    }

    [Fact]
    public void ForMember_CapturedVariable_ThrowsTheMemberAccessError()
    {
        var captured = new Raw();

        var act = () => MapPerson(m => m.ForMember(d => captured.Value, o => o.Ignore()));

        act.Should().Throw<ArgumentException>().WithMessage(NotAMemberMessage);
    }

    public class SourceBase { public Place Body { get; set; } = new(); }

    public sealed class SourceWithBase : SourceBase;

    [Fact]
    public void IncludeMembers_CastOfTheSourceParameter_StaysRefused()
    {
        var act = () => ConfigurationFor(
            maps => maps.Add<SourceWithBase, Person>().IncludeMembers(s => ((SourceBase)s).Body));

        act.Should().Throw<ArgumentException>().WithMessage("*is not one.*")
            .Which.ParamName.Should().Be("members");
    }
}
