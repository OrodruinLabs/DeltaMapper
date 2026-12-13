using DeltaMapper.Configuration;
using FluentAssertions;
using Xunit;

namespace DeltaMapper.UnitTests;

/// <summary>
/// Validation of maps with included members: source-side paths through included members, and
/// collisions where an included member's property and another candidate both match a destination member.
/// </summary>
public class IncludeMembersValidationTests
{
    public class PersonIdBody { public Guid PersonId { get; set; } }
    public record Scoped<TBody>(TBody Body, Guid PersonId);
    public record PersonIdCmd(Guid PersonId);

    public class FirstBody { public string First { get; set; } = ""; public string Extra { get; set; } = ""; }
    public class FirstHolder { public FirstBody? Body { get; set; } }
    public class FirstCmd { public string First { get; set; } = ""; }

    public class NoteA { public string Note { get; set; } = "a"; }
    public class NoteB { public string Note { get; set; } = "b"; }
    public class TwoParts { public NoteA? A { get; set; } public NoteB? B { get; set; } }
    public record NoteCmd(string Note);

    public class Customer { public string Name { get; set; } = ""; }
    public class FlatAndNested { public string CustomerName { get; set; } = ""; public Customer? Customer { get; set; } }
    public class CustomerNameDto { public string CustomerName { get; set; } = ""; }

    public class TwoFieldBody { public Guid PersonId { get; set; } public string Other { get; set; } = ""; }
    public class TwoFieldHolder { public TwoFieldBody? Body { get; set; } }
    public class IdOnly { public Guid Id { get; set; } }
    public record BodyDto(Guid PersonId, string Other);
    public class PayloadCmd { public BodyDto? Payload { get; set; } }

    private sealed class MapsProfile : Profile
    {
        public MapsProfile(Action<MapsProfile> configure) => configure(this);
        public IMappingExpression<TSrc, TDst> Add<TSrc, TDst>(MemberList list = MemberList.Destination) => CreateMap<TSrc, TDst>(list);
    }

    private static MapperConfiguration Config(Action<MapsProfile> maps)
        => MapperConfiguration.Create(cfg => cfg.AddProfile(new MapsProfile(maps)));

    private static Action Validating(MapperConfiguration config) => config.AssertConfigurationIsValid;

    private static Action Building(Action<MapsProfile> maps) => () => Config(maps);

    // ── Source side ───────────────────────────────────────────────────────────

    [Fact]
    public void Source_IncludedMember_IsCountedByItsProperties()
    {
        var config = Config(p => p.Add<FirstHolder, FirstCmd>(MemberList.Source).IncludeMembers(s => s.Body));

        var error = Validating(config).Should().Throw<DeltaMapperException>().Which.Message;

        error.Should().StartWith("Configuration validation failed with 1 error:")
            .And.Contain("Unconsumed source property 'Body.Extra' on source type 'FirstHolder' (destination: 'FirstCmd').")
            .And.NotContain("'Body' ");
    }

    [Fact]
    public void Source_ShadowedIncludedProperty_IsUnconsumed()
    {
        var config = Config(p => p.Add<Scoped<PersonIdBody>, PersonIdCmd>(MemberList.Both)
            .IncludeMembers(s => s.Body)
            .ForMember(d => d.PersonId, o => o.MapFrom(s => s.PersonId)));

        var error = Validating(config).Should().Throw<DeltaMapperException>().Which.Message;

        error.Should().StartWith("Configuration validation failed with 1 error:")
            .And.Contain("Unconsumed source property 'Body.PersonId'");
    }

    [Fact]
    public void MapFrom_SubPath_ConsumesOnlyThatProperty()
    {
        var config = Config(p => p.Add<TwoFieldHolder, IdOnly>(MemberList.Source)
            .IncludeMembers(s => s.Body)
            .ForMember(d => d.Id, o => o.MapFrom(s => s.Body!.PersonId)));

        var error = Validating(config).Should().Throw<DeltaMapperException>().Which.Message;

        error.Should().StartWith("Configuration validation failed with 1 error:")
            .And.Contain("'Body.Other'")
            .And.NotContain("'Body.PersonId'");
    }

    [Fact]
    public void MapFrom_WholeIncludedMember_ConsumesAllOfIt()
    {
        var config = Config(p =>
        {
            p.Add<TwoFieldHolder, PayloadCmd>(MemberList.Source)
                .IncludeMembers(s => s.Body)
                .ForMember(d => d.Payload, o => o.MapFrom(s => s.Body));
            p.Add<TwoFieldBody, BodyDto>();
        });

        Validating(config).Should().NotThrow();
    }

    // ── Collisions ────────────────────────────────────────────────────────────

    [Theory]
    [InlineData(MemberList.Destination)]
    [InlineData(MemberList.Source)]
    [InlineData(MemberList.Both)]
    [InlineData(MemberList.None)]
    public void Collision_FailsWhenTheConfigurationIsBuilt_InEveryMemberListMode(MemberList list)
    {
        Building(p => p.Add<Scoped<PersonIdBody>, PersonIdCmd>(list).IncludeMembers(s => s.Body))
            .Should().Throw<DeltaMapperException>()
            .WithMessage("*Ambiguous source for member 'PersonId' on destination type 'PersonIdCmd' (source: 'Scoped`1'): " +
                         "PersonId, Body.PersonId. Add ForMember for 'PersonId' to state which one is meant.*");
    }

    [Fact]
    public void Collision_RemovedByForMember()
    {
        var config = Config(p => p.Add<Scoped<PersonIdBody>, PersonIdCmd>()
            .IncludeMembers(s => s.Body)
            .ForMember(d => d.PersonId, o => o.MapFrom(s => s.PersonId)));

        Validating(config).Should().NotThrow();
    }

    [Fact]
    public void Collision_RemovedByIgnore()
    {
        Building(p => p.Add<Scoped<PersonIdBody>, PersonIdCmd>(MemberList.None)
                .IncludeMembers(s => s.Body)
                .ForMember(d => d.PersonId, o => o.Ignore()))
            .Should().NotThrow();
    }

    [Fact]
    public void Collision_BetweenTwoIncludedMembers()
    {
        Building(p => p.Add<TwoParts, NoteCmd>().IncludeMembers(s => s.A, s => s.B))
            .Should().Throw<DeltaMapperException>()
            .WithMessage("*Ambiguous source for member 'Note'*: A.Note, B.Note.*");
    }

    [Fact]
    public void Collisions_InSeveralMaps_AreReportedInOneException()
    {
        Building(p =>
            {
                p.Add<Scoped<PersonIdBody>, PersonIdCmd>().IncludeMembers(s => s.Body);
                p.Add<TwoParts, NoteCmd>().IncludeMembers(s => s.A, s => s.B);
            })
            .Should().Throw<DeltaMapperException>()
            .WithMessage("*2 errors*member 'PersonId'*member 'Note'*");
    }

    [Fact]
    public void Collision_InARegistrationReplacedByALaterOne_IsNotReported()
    {
        Building(p =>
            {
                p.Add<Scoped<PersonIdBody>, PersonIdCmd>().IncludeMembers(s => s.Body);
                p.Add<Scoped<PersonIdBody>, PersonIdCmd>();
            })
            .Should().NotThrow("only the last registration for a pair is ever used");
    }

    [Fact]
    public void ReverseMap_OfAnIncludeMap_Builds()
    {
        Building(p => p.Add<FirstHolder, FirstCmd>()
                .IncludeMembers(s => s.Body)
                .ReverseMap())
            .Should().NotThrow("the generated reverse map has no included members");
    }

    // ── A NullSubstitute member cannot name which source it reads ─────────────

    [Fact]
    public void NullSubstitute_OnAMemberTheEnvelopeAndItsBodyBothHave_FailsWhenTheConfigurationIsBuilt()
    {
        Building(p => p.Add<Scoped<PersonIdBody>, PersonIdCmd>()
                .IncludeMembers(s => s.Body)
                .ForMember(d => d.PersonId, o => o.NullSubstitute(Guid.Empty)))
            .Should().Throw<DeltaMapperException>()
            .WithMessage("*Ambiguous source for member 'PersonId'*PersonId, Body.PersonId*" +
                         "A NullSubstitute cannot name a source*MapFrom(s => s.Body.PersonId ?? value)*");
    }

    [Fact]
    public void NullSubstitute_OnAMemberTwoIncludedMembersHave_FailsInEitherOrder()
    {
        Building(p => p.Add<TwoParts, NoteCmd>()
                .IncludeMembers(s => s.A, s => s.B)
                .ForMember(d => d.Note, o => o.NullSubstitute("none")))
            .Should().Throw<DeltaMapperException>().WithMessage("*Ambiguous source for member 'Note'*A.Note, B.Note*");
        Building(p => p.Add<TwoParts, NoteCmd>()
                .IncludeMembers(s => s.B, s => s.A)
                .ForMember(d => d.Note, o => o.NullSubstitute("none")))
            .Should().Throw<DeltaMapperException>().WithMessage("*Ambiguous source for member 'Note'*B.Note, A.Note*");
    }

    [Fact]
    public void MapFromWithAFallback_StatesTheSourceAndBuilds()
    {
        var config = Config(p => p.Add<TwoParts, NoteCmd>()
            .IncludeMembers(s => s.A, s => s.B)
            .ForMember(d => d.Note, o => o.MapFrom(s => s.A!.Note ?? "none")));

        var mapped = config.CreateMapper().Map<TwoParts, NoteCmd>(new TwoParts { A = new NoteA { Note = null! }, B = new NoteB() });

        mapped.Note.Should().Be("none");
    }

    // ── A member configured by more than one ForMember call ───────────────────

    [Fact]
    public void SecondForMember_OnAnIncludeMap_FailsWhenTheConfigurationIsBuilt()
    {
        Building(p => p.Add<Scoped<PersonIdBody>, PersonIdCmd>()
                .IncludeMembers(s => s.Body)
                .ForMember(d => d.PersonId, o => o.Condition(s => s.PersonId != Guid.Empty))
                .ForMember(d => d.PersonId, o => o.MapFrom(s => s.PersonId)))
            .Should().Throw<DeltaMapperException>()
            .WithMessage("*'PersonId' on destination type 'PersonIdCmd' (source: 'Scoped`1') is configured by 2 ForMember calls*");
    }

    [Fact]
    public void SecondForMember_BeforeIncludeMembers_AlsoFails()
    {
        Building(p => p.Add<Scoped<PersonIdBody>, PersonIdCmd>(MemberList.None)
                .ForMember(d => d.PersonId, o => o.Condition(s => s.PersonId != Guid.Empty))
                .ForMember(d => d.PersonId, o => o.MapFrom(s => s.PersonId))
                .IncludeMembers(s => s.Body))
            .Should().Throw<DeltaMapperException>()
            .WithMessage("*configured by 2 ForMember calls*");
    }

    [Fact]
    public void OneForMember_WithConditionAndMapFrom_Builds()
    {
        var config = Config(p => p.Add<Scoped<PersonIdBody>, PersonIdCmd>()
            .IncludeMembers(s => s.Body)
            .ForMember(d => d.PersonId, o =>
            {
                o.Condition(s => s.PersonId != Guid.Empty);
                o.MapFrom(s => s.PersonId);
            }));

        var route = Guid.NewGuid();
        config.CreateMapper().Map<Scoped<PersonIdBody>, PersonIdCmd>(new Scoped<PersonIdBody>(new PersonIdBody { PersonId = Guid.NewGuid() }, route))
            .PersonId.Should().Be(route);
    }

    [Fact]
    public void OwnMembersOnly_DuplicateNames_NotReported()
    {
        var config = Config(p => p.Add<FlatAndNested, CustomerNameDto>());

        Validating(config).Should().NotThrow();
    }

    // ── Interface sources: members inherited from a base interface are the source's own ──

    public interface IActorPart { Guid ActorId { get; } }
    public interface IActorEnvelope : IActorPart { ActorBody Body { get; } }
    public class ActorBody { public Guid ActorId { get; set; } public string First { get; set; } = ""; }
    public class ActorEnvelope : IActorEnvelope { public Guid ActorId { get; set; } public ActorBody Body { get; set; } = new(); }
    public class ActorCmd { public Guid ActorId { get; set; } public string First { get; set; } = ""; }

    [Fact]
    public void InterfaceSource_InheritedMember_StatedWithForMember_IsTheEnvelopes()
    {
        var config = Config(p => p.Add<IActorEnvelope, ActorCmd>()
            .IncludeMembers(s => s.Body)
            .ForMember(d => d.ActorId, o => o.MapFrom(s => s.ActorId)));
        var envelope = new ActorEnvelope { ActorId = Guid.NewGuid(), Body = new ActorBody { ActorId = Guid.NewGuid(), First = "f" } };

        var mapped = config.CreateMapper().Map<IActorEnvelope, ActorCmd>(envelope);
        var projected = new IActorEnvelope[] { envelope }.AsQueryable()
            .Select(config.GetProjection<IActorEnvelope, ActorCmd>()).Single();

        mapped.ActorId.Should().Be(envelope.ActorId);
        projected.ActorId.Should().Be(envelope.ActorId);
        mapped.First.Should().Be("f");
    }

    [Fact]
    public void InterfaceSource_InheritedMember_CollisionIsReported()
    {
        Building(p => p.Add<IActorEnvelope, ActorCmd>(MemberList.Both).IncludeMembers(s => s.Body))
            .Should().Throw<DeltaMapperException>().WithMessage("*Ambiguous source for member 'ActorId'*");
    }

    // ── Own unflattening against an included member's object ─────────────────

    public class ActorRef { public Guid Id { get; set; } }
    public class UnflatBody { public ActorRef? Actor { get; set; } }
    public class UnflatEnvelope { public Guid ActorId { get; set; } public UnflatBody? Body { get; set; } }
    public class UnflatCmd { public ActorRef? Actor { get; set; } }

    [Fact]
    public void OwnUnflattening_AgainstAnIncludedObject_IsReportedAsAmbiguous()
    {
        Building(p => p.Add<UnflatEnvelope, UnflatCmd>().IncludeMembers(s => s.Body))
            .Should().Throw<DeltaMapperException>().WithMessage("*Ambiguous source for member 'Actor'*ActorId*Body.Actor*");
    }
}
