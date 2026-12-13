using DeltaMapper.IntegrationTests.Relational;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace DeltaMapper.IntegrationTests.Parity;

/// <summary>
/// Map, ProjectTo over in-memory LINQ and ProjectTo over SQLite read the same member plan, so they must
/// give the same result. A failure here is a product defect in the consumer that disagrees.
/// Seeded rows (<see cref="SqliteContext.CreateSeeded"/>): order 1 has a customer, two items, a note
/// and Kind X; order 2 has no customer, no items, no note and Kind Y.
/// </summary>
public class ParityTests
{
    public static TheoryData<string, string> Matrix()
    {
        var data = new TheoryData<string, string>();
        foreach (var shape in Parity.Shapes)
        foreach (var binding in Parity.Bindings.Keys)
            data.Add(shape, binding);
        return data;
    }

    [Theory]
    [MemberData(nameof(Matrix))]
    public void MapAndProjections_Agree(string shape, string binding)
    {
        // Null substitution needs a null source; every other binding reads the fully populated row.
        var orderId = binding == "NullSubstitute" ? 2 : 1;
        var profile = ProfileFor(shape, Parity.Bindings[binding],
            includeCustomer: binding == "IncludedMember", substituteNote: binding == "NullSubstitute");

        Run(shape, profile, orderId, (mapped, inMemory, relational) =>
        {
            // Agreement alone would pass if all three dropped the binding, so pin Map's value too.
            Value(mapped, Parity.Bindings[binding]).Should().BeEquivalentTo(Expected[binding], $"Map binds {binding}");
            inMemory().Should().BeEquivalentTo(mapped, $"in-memory ProjectTo must match Map ({shape}, {binding})");
            relational().Should().BeEquivalentTo(mapped, $"SQLite ProjectTo must match Map ({shape}, {binding})");
        });
    }

    private static readonly IReadOnlyDictionary<string, object> Expected = new Dictionary<string, object>
    {
        ["Direct"] = 1,
        ["Flattened"] = "Ann",
        ["NestedMap"] = new PCustomer("Ann"),
        ["Collection"] = new List<PItem> { new("a"), new("b") },
        ["EnumByName"] = EB.X,
        ["IncludedMember"] = "Ann",
        ["NullSubstitute"] = "none",
    };

    public static TheoryData<string> ShapeData() => new(Parity.Shapes);

    [Theory]
    [MemberData(nameof(ShapeData))]
    public void NullPath_IntoNullableDestination_IsNullInMapAndSql(string shape)
    {
        // Spec 5.4: in-memory LINQ has no null propagation, so it throws; SQL and Map give null.
        Run(shape, ProfileFor(shape, "CustomerName"), orderId: 2, (mapped, inMemory, relational) =>
        {
            Value(mapped, "CustomerName").Should().BeNull();
            Value(relational(), "CustomerName").Should().BeNull();
            inMemory.Should().Throw<NullReferenceException>();
        });
    }

    [Theory]
    [MemberData(nameof(ShapeData))]
    public void NullPath_IntoNonNullableValueType_MapKeepsDefault_ProjectionsThrow(string shape)
    {
        // Spec 5.4: the stated exception to parity. Map keeps the default; projections never invent one.
        Run(shape, ProfileFor(shape, "CustomerAge"), orderId: 2, (mapped, inMemory, relational) =>
        {
            Value(mapped, "CustomerAge").Should().Be(0);
            relational.Should().Throw<InvalidOperationException>();
            inMemory.Should().Throw<NullReferenceException>();
        });
    }

    // ── tg-core probes ─────────────────────────────────────────────────────────

    public class PersonBody { public Guid PersonId { get; set; } public string First { get; set; } = ""; }
    public class Envelope { public PersonBody Body { get; set; } = new(); public Guid PersonId { get; set; } }
    public record PersonCommand(Guid PersonId, string First);

    private sealed class UnstatedEnvelopeProfile : Profile
    {
        public UnstatedEnvelopeProfile() => CreateMap<Envelope, PersonCommand>().IncludeMembers(s => s.Body);
    }

    private sealed class EnvelopeProfile : Profile
    {
        public EnvelopeProfile() => CreateMap<Envelope, PersonCommand>()
            .IncludeMembers(s => s.Body)
            .ForMember(d => d.PersonId, o => o.MapFrom(s => s.PersonId));
    }

    [Fact]
    public void Probe_BodyPersonId_NeverSilentlyOverwritesEnvelope()
    {
        // Unstated, the configuration does not build, so no host can run it without validating.
        ((Action)(() => MapperConfiguration.Create(cfg => cfg.AddProfile<UnstatedEnvelopeProfile>())))
            .Should().Throw<DeltaMapperException>().WithMessage("*Ambiguous source for member 'PersonId'*");

        var mapper = MapperConfiguration.Create(cfg => cfg.AddProfile<EnvelopeProfile>()).CreateMapper();
        var envelope = new Envelope { PersonId = Guid.NewGuid(), Body = new PersonBody { PersonId = Guid.NewGuid(), First = "Ann" } };

        var mapped = mapper.Map<Envelope, PersonCommand>(envelope);
        var projected = mapper.ProjectTo<Envelope, PersonCommand>(new[] { envelope }.AsQueryable()).Single();

        mapped.Should().Be(new PersonCommand(envelope.PersonId, "Ann"));
        projected.Should().Be(mapped);
    }

    [Fact]
    public void Probe_Enum_EA_EB_SameValueInMapAndProjectTo()
    {
        foreach (var orderId in new[] { 1, 2 })
        {
            Run("Settable", ProfileFor("Settable", "Kind"), orderId, (mapped, inMemory, relational) =>
            {
                var expected = ((PSettable)mapped).Kind;
                expected.ToString().Should().Be(orderId == 1 ? "X" : "Y");
                ((PSettable)inMemory()).Kind.Should().Be(expected);
                ((PSettable)relational()).Kind.Should().Be(expected);
            });
        }
    }

    [Fact]
    public void Probe_PositionalRecord_Projects()
    {
        using var db = SqliteContext.CreateSeeded();
        var mapper = Config<PPositional>(new ParityProfile<PPositional>("CustomerName")).CreateMapper();

        var result = mapper.ProjectTo<ROrder, PPositional>(db.Orders.Where(o => o.Id == 1)).Single();

        result.CustomerName.Should().Be("Ann");
    }

    [Fact]
    public void Probe_GetOnlyCtorClass_Maps()
    {
        var mapper = Config<PCtorOnly>(new ParityProfile<PCtorOnly>("Id")).CreateMapper();

        var result = mapper.Map<ROrder, PCtorOnly>(new ROrder { Id = 42 });

        result.Id.Should().Be(42);
    }

    public record ItemsOnly(List<PItem> Items);

    private sealed class ItemsWithoutElementMap : Profile
    {
        public ItemsWithoutElementMap() => CreateMap<ROrder, ItemsOnly>();
    }

    [Fact]
    public void Probe_CollectionWithoutElementMap_ThrowsInBoth()
    {
        var mapper = MapperConfiguration.Create(cfg => cfg.AddProfile<ItemsWithoutElementMap>()).CreateMapper();
        var order = new ROrder { Id = 1, Items = [new RItem { Id = 1, Sku = "a" }] };

        var map = () => mapper.Map<ROrder, ItemsOnly>(order);
        var project = () => mapper.ProjectTo<ROrder, ItemsOnly>(new[] { order }.AsQueryable()).ToList();

        map.Should().Throw<DeltaMapperException>();
        project.Should().Throw<DeltaMapperException>().WithMessage("*'Items'*not registered*");
    }

    // ── Helpers ────────────────────────────────────────────────────────────────

    private static Profile ProfileFor(string shape, string keep, bool includeCustomer = false, bool substituteNote = false)
        => (Profile)Activator.CreateInstance(
            typeof(ParityProfile<>).MakeGenericType(Parity.ShapeType(shape)), keep, includeCustomer, substituteNote)!;

    private static MapperConfiguration Config<TDst>(Profile profile)
        => MapperConfiguration.Create(cfg => cfg.AddProfile(profile));

    private delegate void Check(object mapped, Func<object> inMemory, Func<object> relational);

    /// <summary>
    /// Maps the order with the given id three ways: Map over the loaded entity, ProjectTo over an
    /// in-memory query holding that entity, and ProjectTo over SQLite. The projections run when called.
    /// </summary>
    private static void Run(string shape, Profile profile, int orderId, Check check)
    {
        var method = typeof(ParityTests).GetMethod(nameof(RunTyped), System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)!
            .MakeGenericMethod(Parity.ShapeType(shape));
        try
        {
            method.Invoke(null, [profile, orderId, check]);
        }
        catch (System.Reflection.TargetInvocationException e) when (e.InnerException != null)
        {
            System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(e.InnerException).Throw();
        }
    }

    private static void RunTyped<TDst>(Profile profile, int orderId, Check check)
    {
        var mapper = Config<TDst>(profile).CreateMapper();
        using var db = SqliteContext.CreateSeeded();
        var entity = db.Orders.Include(o => o.Customer).Include(o => o.Items).AsNoTracking().Single(o => o.Id == orderId);

        var mapped = mapper.Map<ROrder, TDst>(entity)!;
        check(
            mapped,
            () => mapper.ProjectTo<ROrder, TDst>(new[] { entity }.AsQueryable()).Single()!,
            () => mapper.ProjectTo<ROrder, TDst>(db.Orders.Where(o => o.Id == orderId)).Single()!);
    }

    private static object? Value(object instance, string member) => instance.GetType().GetProperty(member)!.GetValue(instance);
}
