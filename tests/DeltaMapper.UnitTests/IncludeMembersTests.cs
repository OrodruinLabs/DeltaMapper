using DeltaMapper.Configuration;
using FluentAssertions;
using Xunit;

namespace DeltaMapper.UnitTests;

/// <summary>
/// IncludeMembers: members of an included source member fill destination members by name, after the
/// source's own members (rules 1-3) and before unflattening, which reads the source's own members only.
/// </summary>
public class IncludeMembersTests
{
    // ── Model ─────────────────────────────────────────────────────────────────

    public enum EA { X = 1, Y = 2 }
    public enum EB { Y = 1, X = 2 }

    public class Actor { public Guid Id { get; set; } public string Name { get; set; } = ""; }
    public record Authenticated<TBody>(TBody Body, Guid RouteId, Actor Actor);
    public record Scoped<TBody>(TBody Body, Guid PersonId);

    public class PersonBody { public string First { get; set; } = ""; public string Last { get; set; } = ""; }
    public record PersonCmd(string First, string Last);

    public class IdBody { public Guid PublicId { get; set; } }
    public record IdCmd(Guid PublicId);

    public class PersonIdBody { public Guid PersonId { get; set; } }
    public record PersonIdCmd(Guid PersonId);

    public class ActorIdBody { public Guid ActorId { get; set; } }
    public record ActorIdCmd(Guid ActorId);

    public class Address { public string City { get; set; } = ""; }
    public class AddressBody { public string? AddressCity { get; set; } public Address? Address { get; set; } }
    public class NestedAddressBody { public Address? Address { get; set; } }
    public record CityCmd(string? AddressCity);

    public class NoteA { public string Note { get; set; } = "a"; }
    public class NoteB { public string Note { get; set; } = "b"; }
    public class TwoParts { public NoteA? A { get; set; } = new(); public NoteB? B { get; set; } = new(); }
    public record NoteCmd(string Note);

    public class ClerkBody { public string? AuthClerkUserId { get; set; } }
    public class AuthInfo { public string? ClerkUserId { get; set; } }
    public class AuthCmd { public AuthInfo? Auth { get; set; } }

    public class CountBody { public int Count { get; set; } public string? First { get; set; } }
    public class CountHolder { public CountBody? Body { get; set; } }
    public class CountCls { public int Count { get; set; } = 7; public string? First { get; set; } = "init"; }
    public record CountRec(int Count = 3, string? First = "dflt");

    public class Customer { public string Name { get; set; } = ""; }
    public record CustomerDto(string Name);
    public class RichBody { public EA Kind { get; set; } public int Total { get; set; } public Customer? Customer { get; set; } }
    public record RichCmd(EB Kind, long Total, CustomerDto? Customer);

    public class NickBody { public string? Nick { get; set; } }
    public class NickCmd { public string? Nick { get; set; } }

    public class Inner { public string X { get; set; } = ""; }
    public class DeepBody { public Inner? Inner { get; set; } }
    public class Rejecting
    {
        public DeepBody? Body { get; set; }
        public string Name { get; set; } = "";
        public List<string> Tags { get; set; } = [];
        public int Count { get; set; }
        public EA Kind { get; set; }
        public DateTime Created { get; set; }
        public Guid? Token { get; set; }
        public DeepBody? GetBody() => Body;
    }

    public class EnvCls { public PersonBody? Body { get; set; } public Guid RouteId { get; set; } }
    public class PersonCls { public string First { get; set; } = ""; public string Last { get; set; } = ""; }

    private sealed class MapsProfile : Profile
    {
        public MapsProfile(Action<MapsProfile> configure) => configure(this);
        public IMappingExpression<TSrc, TDst> Add<TSrc, TDst>() => CreateMap<TSrc, TDst>();
    }

    private static MapperConfiguration Config(Action<MapsProfile> maps)
        => MapperConfiguration.Create(cfg => cfg.AddProfile(new MapsProfile(maps)));

    private static Authenticated<T> Env<T>(T body, Guid? routeId = null, Guid? actorId = null)
        => new(body, routeId ?? Guid.NewGuid(), new Actor { Id = actorId ?? Guid.NewGuid(), Name = "actor" });

    // ── Precedence ────────────────────────────────────────────────────────────

    [Fact]
    public void Envelope_BodyMembersFillCommand()
    {
        var mapper = Config(p => p.Add<Authenticated<PersonBody>, PersonCmd>().IncludeMembers(s => s.Body)).CreateMapper();

        var result = mapper.Map<Authenticated<PersonBody>, PersonCmd>(Env(new PersonBody { First = "Ann", Last = "Lee" }));

        result.Should().Be(new PersonCmd("Ann", "Lee"));
    }

    [Fact]
    public void Explicit_BeatsEverything()
    {
        var routeId = Guid.NewGuid();
        var mapper = Config(p => p.Add<Authenticated<IdBody>, IdCmd>()
            .IncludeMembers(s => s.Body)
            .ForMember(d => d.PublicId, o => o.MapFrom(s => s.RouteId))).CreateMapper();

        var result = mapper.Map<Authenticated<IdBody>, IdCmd>(Env(new IdBody { PublicId = Guid.NewGuid() }, routeId));

        result.PublicId.Should().Be(routeId);
    }

    [Fact]
    public void OwnMember_AndIncludedMember_DoNotBuild_UntilForMemberStatesTheSource()
    {
        // tg-core's security probe: a body cannot override the envelope's own identity, even without validation.
        ((Action)(() => Config(p => p.Add<Scoped<PersonIdBody>, PersonIdCmd>().IncludeMembers(s => s.Body))))
            .Should().Throw<DeltaMapperException>().WithMessage("*Ambiguous source for member 'PersonId'*");

        var envelopeId = Guid.NewGuid();
        var mapper = Config(p => p.Add<Scoped<PersonIdBody>, PersonIdCmd>()
            .IncludeMembers(s => s.Body)
            .ForMember(d => d.PersonId, o => o.MapFrom(s => s.PersonId))).CreateMapper();

        var result = mapper.Map<Scoped<PersonIdBody>, PersonIdCmd>(
            new Scoped<PersonIdBody>(new PersonIdBody { PersonId = Guid.NewGuid() }, envelopeId));

        result.PersonId.Should().Be(envelopeId);
    }

    [Fact]
    public void OwnFlattening_AndIncludedMember_DoNotBuild_UntilForMemberStatesTheSource()
    {
        ((Action)(() => Config(p => p.Add<Authenticated<ActorIdBody>, ActorIdCmd>().IncludeMembers(s => s.Body))))
            .Should().Throw<DeltaMapperException>().WithMessage("*Ambiguous source for member 'ActorId'*");

        var actorId = Guid.NewGuid();
        var mapper = Config(p => p.Add<Authenticated<ActorIdBody>, ActorIdCmd>()
            .IncludeMembers(s => s.Body)
            .ForMember(d => d.ActorId, o => o.MapFrom(s => s.Actor.Id))).CreateMapper();

        var result = mapper.Map<Authenticated<ActorIdBody>, ActorIdCmd>(
            Env(new ActorIdBody { ActorId = Guid.NewGuid() }, actorId: actorId));

        result.ActorId.Should().Be(actorId);
    }

    [Fact]
    public void IncludedDirect_BeatsIncludedFlattening()
    {
        var mapper = Config(p => p.Add<Authenticated<AddressBody>, CityCmd>().IncludeMembers(s => s.Body)).CreateMapper();

        var result = mapper.Map<Authenticated<AddressBody>, CityCmd>(
            Env(new AddressBody { AddressCity = "direct", Address = new Address { City = "nested" } }));

        result.AddressCity.Should().Be("direct");
    }

    [Fact]
    public void TwoIncludedMembers_DoNotBuild_InEitherOrder_UntilForMemberStatesTheSource()
    {
        ((Action)(() => Config(p => p.Add<TwoParts, NoteCmd>().IncludeMembers(s => s.B, s => s.A))))
            .Should().Throw<DeltaMapperException>().WithMessage("*Ambiguous source for member 'Note'*: B.Note, A.Note.*");
        ((Action)(() => Config(p => p.Add<TwoParts, NoteCmd>().IncludeMembers(s => s.A, s => s.B))))
            .Should().Throw<DeltaMapperException>().WithMessage("*Ambiguous source for member 'Note'*: A.Note, B.Note.*");

        var stated = Config(p => p.Add<TwoParts, NoteCmd>()
            .IncludeMembers(s => s.A, s => s.B)
            .ForMember(d => d.Note, o => o.MapFrom(s => s.B!.Note))).CreateMapper();
        stated.Map<TwoParts, NoteCmd>(new TwoParts()).Note.Should().Be("b");
    }

    [Fact]
    public void FlatteningThroughIncludedMember()
    {
        var config = Config(p => p.Add<Authenticated<NestedAddressBody>, CityCmd>().IncludeMembers(s => s.Body));

        var result = config.CreateMapper().Map<Authenticated<NestedAddressBody>, CityCmd>(
            Env(new NestedAddressBody { Address = new Address { City = "nested" } }));

        result.AddressCity.Should().Be("nested");
        var member = config.GetPlan(typeof(Authenticated<NestedAddressBody>), typeof(CityCmd))!.Members.Single();
        member.Kind.Should().Be(MemberMapKind.IncludedMember);
        member.Source!.ToString().Should().Be("Body.Address.City");
    }

    [Fact]
    public void Unflattening_NeverReadsIncludedMembers()
    {
        var config = Config(p => p.Add<Authenticated<ClerkBody>, AuthCmd>().IncludeMembers(s => s.Body));

        var result = config.CreateMapper().Map<Authenticated<ClerkBody>, AuthCmd>(Env(new ClerkBody { AuthClerkUserId = "u1" }));

        result.Auth.Should().BeNull();
        config.GetPlan(typeof(Authenticated<ClerkBody>), typeof(AuthCmd))!.Members.Single().Kind
            .Should().Be(MemberMapKind.Unmapped);
    }

    [Fact]
    public void Candidates_ListEveryByNameSourceInRuleOrder()
    {
        ((Action)(() => Config(p => p.Add<Authenticated<ActorIdBody>, ActorIdCmd>().IncludeMembers(s => s.Body))))
            .Should().Throw<DeltaMapperException>().WithMessage("*'ActorId'*: Actor.Id, Body.ActorId. Add ForMember*");

        var without = Config(p => p.Add<PersonBody, PersonCmd>()).GetPlan(typeof(PersonBody), typeof(PersonCmd))!.Members;
        without.Should().OnlyContain(m => m.Candidates.Count == 0);
    }

    // ── Values ────────────────────────────────────────────────────────────────

    [Fact]
    public void NullIncludedMember_KeepsDefaults()
    {
        var mapper = Config(p =>
        {
            p.Add<CountHolder, CountCls>().IncludeMembers(s => s.Body);
            p.Add<CountHolder, CountRec>().IncludeMembers(s => s.Body);
        }).CreateMapper();

        var cls = mapper.Map<CountHolder, CountCls>(new CountHolder { Body = null });
        var rec = mapper.Map<CountHolder, CountRec>(new CountHolder { Body = null });

        cls.Count.Should().Be(7);
        cls.First.Should().BeNull();
        rec.Should().Be(new CountRec(3, "dflt"));
    }

    [Fact]
    public void IncludedMember_GetsConversions()
    {
        var mapper = Config(p =>
        {
            p.Add<Authenticated<RichBody>, RichCmd>().IncludeMembers(s => s.Body);
            p.Add<Customer, CustomerDto>();
        }).CreateMapper();

        var result = mapper.Map<Authenticated<RichBody>, RichCmd>(
            Env(new RichBody { Kind = EA.X, Total = 5, Customer = new Customer { Name = "Ann" } }));

        result.Should().Be(new RichCmd(EB.X, 5L, new CustomerDto("Ann")));
    }

    [Fact]
    public void ProjectTo_MatchesMap()
    {
        var config = Config(p =>
        {
            p.Add<Authenticated<RichBody>, RichCmd>().IncludeMembers(s => s.Body);
            p.Add<Customer, CustomerDto>();
        });
        var envelope = Env(new RichBody { Kind = EA.Y, Total = 9, Customer = new Customer { Name = "Bo" } });

        var projected = config.GetProjection<Authenticated<RichBody>, RichCmd>().Compile()(envelope);
        var mapped = config.CreateMapper().Map<Authenticated<RichBody>, RichCmd>(envelope);

        projected.Should().Be(mapped);
    }

    [Fact]
    public void NullSubstitute_ReadsIncludedMember()
    {
        var mapper = Config(p => p.Add<Authenticated<NickBody>, NickCmd>()
            .IncludeMembers(s => s.Body)
            .ForMember(d => d.Nick, o => o.NullSubstitute("anon"))).CreateMapper();

        mapper.Map<Authenticated<NickBody>, NickCmd>(Env(new NickBody { Nick = null })).Nick.Should().Be("anon");
        mapper.Map<Authenticated<NickBody>, NickCmd>(Env(new NickBody { Nick = "x" })).Nick.Should().Be("x");
    }

    // ── Configuration ─────────────────────────────────────────────────────────

    [Fact]
    public void Rejects_DeepPath_MethodCall_Scalar_Collection()
    {
        Action Including(System.Linq.Expressions.Expression<Func<Rejecting, object?>> member)
            => () => Config(p => p.Add<Rejecting, NoteCmd>().IncludeMembers(member));

        foreach (var act in new[]
                 {
                     Including(s => s.Body!.Inner), Including(s => s.GetBody()), Including(s => s.Name),
                     Including(s => s.Tags), Including(s => s.Count), Including(s => s.Kind),
                     Including(s => s.Created), Including(s => s.Token),
                 })
        {
            act.Should().Throw<ArgumentException>()
                .WithMessage("IncludeMembers accepts direct members of the source only (for example s => s.Body).*")
                .Which.ParamName.Should().Be("members");
        }
    }

    [Fact]
    public void DuplicateInclude_IsIgnored()
    {
        var config = Config(p => p.Add<Authenticated<PersonBody>, PersonCmd>()
            .IncludeMembers(s => s.Body, s => s.Body)
            .IncludeMembers(s => s.Body));

        config.GetPlan(typeof(Authenticated<PersonBody>), typeof(PersonCmd))!.IncludedMembers.Should().HaveCount(1);
    }

    [Fact]
    public void ReverseMap_HasNoIncludedMembers()
    {
        var config = Config(p => p.Add<EnvCls, PersonCls>().IncludeMembers(s => s.Body).ReverseMap());

        config.GetPlan(typeof(EnvCls), typeof(PersonCls))!.IncludedMembers.Should().HaveCount(1);
        config.GetPlan(typeof(PersonCls), typeof(EnvCls))!.IncludedMembers.Should().BeEmpty();
    }
}
