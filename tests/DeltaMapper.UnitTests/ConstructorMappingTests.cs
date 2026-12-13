using System.Globalization;
using DeltaMapper.Configuration;
using FluentAssertions;
using Xunit;

namespace DeltaMapper.UnitTests;

/// <summary>Mapping into constructor-built and init-only destinations converts like a settable property.</summary>
public class ConstructorMappingTests
{
    private sealed class MapsProfile : Profile
    {
        public MapsProfile(Action<MapsProfile> configure) => configure(this);
        public IMappingExpression<TSrc, TDst> Add<TSrc, TDst>() => CreateMap<TSrc, TDst>();
    }

    private static MapperConfiguration Config(Action<MapsProfile> maps, Action<MapperConfigurationBuilder>? builder = null)
        => MapperConfiguration.Create(cfg =>
        {
            builder?.Invoke(cfg);
            cfg.AddProfile(new MapsProfile(maps));
        });

    // ── Models ───────────────────────────────────────────────────────────────

    public class Customer { public string Name { get; set; } = ""; }
    public class Order { public int Id { get; set; } public Customer? Customer { get; set; } }

    public record CustomerRec(string Name);
    public record OrderFlatRec(int Id, string CustomerName);
    public record OrderNestedRec(int Id, CustomerRec? Customer);
    public record OrderInitRec
    {
        public int Id { get; init; }
        public CustomerRec? Customer { get; init; }
    }

    // ── Tests ────────────────────────────────────────────────────────────────

    [Fact]
    public void Map_Record_FlattenedCtorParam()
    {
        var mapper = Config(p => p.Add<Order, OrderFlatRec>()).CreateMapper();

        var result = mapper.Map<Order, OrderFlatRec>(new Order { Id = 1, Customer = new Customer { Name = "n" } });

        result.Should().Be(new OrderFlatRec(1, "n"));
    }

    [Fact]
    public void Map_Record_NestedCtorParam()
    {
        var mapper = Config(p => { p.Add<Customer, CustomerRec>(); p.Add<Order, OrderNestedRec>(); }).CreateMapper();

        var result = mapper.Map<Order, OrderNestedRec>(new Order { Id = 1, Customer = new Customer { Name = "n" } });

        result.Should().Be(new OrderNestedRec(1, new CustomerRec("n")));
    }

    [Fact]
    public void Map_Record_NestedCtorParam_NullSource()
    {
        var mapper = Config(p => { p.Add<Customer, CustomerRec>(); p.Add<Order, OrderNestedRec>(); }).CreateMapper();

        var result = mapper.Map<Order, OrderNestedRec>(new Order { Id = 1, Customer = null });

        result.Should().Be(new OrderNestedRec(1, null));
    }

    [Fact]
    public void Map_InitOnlyRecord_NestedMember()
    {
        var config = Config(p => { p.Add<Customer, CustomerRec>(); p.Add<Order, OrderInitRec>(); });

        var result = config.CreateMapper().Map<Order, OrderInitRec>(new Order { Id = 2, Customer = new Customer { Name = "n" } });

        result.Customer.Should().Be(new CustomerRec("n"));
        var act = () => config.AssertConfigurationIsValid();
        act.Should().NotThrow();
    }

    public class MixedSource
    {
        public int Count { get; set; }
        public Dictionary<string, int> Scores { get; set; } = new();
        public string Born { get; set; } = "";
    }

    public record MixedInit
    {
        public long Count { get; init; }
        public Dictionary<string, int> Scores { get; init; } = new();
        public DateTime Born { get; init; }
    }

    [Fact]
    public void Map_InitOnlyRecord_WideningDictionaryAndConverterMembers()
    {
        var mapper = Config(
            p => p.Add<MixedSource, MixedInit>(),
            cfg => cfg.CreateTypeConverter<string, DateTime>(s => DateTime.Parse(s, CultureInfo.InvariantCulture))).CreateMapper();
        var source = new MixedSource { Count = 3, Scores = new() { ["a"] = 1 }, Born = "2001-02-03" };

        var result = mapper.Map<MixedSource, MixedInit>(source);

        result.Count.Should().Be(3L);
        result.Scores.Should().Equal(new Dictionary<string, int> { ["a"] = 1 });
        result.Born.Should().Be(new DateTime(2001, 2, 3));
    }

    public class GetOnlyDest
    {
        public GetOnlyDest(int id, string name) { Id = id; Name = name; }
        public int Id { get; }
        public string Name { get; }
    }

    public class PersonSource { public int Id { get; set; } public string Name { get; set; } = ""; }

    [Fact]
    public void Map_GetOnlyClass_BuiltByConstructor()
    {
        var mapper = Config(p => p.Add<PersonSource, GetOnlyDest>()).CreateMapper();

        var result = mapper.Map<PersonSource, GetOnlyDest>(new PersonSource { Id = 4, Name = "g" });

        result.Id.Should().Be(4);
        result.Name.Should().Be("g");
    }

    public class FlatCustomerSource { public int Id { get; set; } public string CustomerName { get; set; } = ""; }
    public class CustomerCls { public string Name { get; set; } = ""; }
    public record UnflattenRec(int Id, CustomerCls? Customer);

    [Fact]
    public void Map_CtorParam_Unflattened()
    {
        var mapper = Config(p => p.Add<FlatCustomerSource, UnflattenRec>()).CreateMapper();

        var result = mapper.Map<FlatCustomerSource, UnflattenRec>(new FlatCustomerSource { Id = 5, CustomerName = "u" });

        result.Customer!.Name.Should().Be("u");
    }

    public class Address { public string City { get; set; } = ""; }
    public class LocatedSource { public Address Location { get; set; } = new(); }
    public class LocatedDest { public string Location { get; set; } = ""; }

    [Fact]
    public void Map_TypeConverter_ForClassSource_OnSettableProperty()
    {
        var mapper = Config(
            p => p.Add<LocatedSource, LocatedDest>(),
            cfg => cfg.CreateTypeConverter<Address, string>(a => a.City.ToUpperInvariant())).CreateMapper();

        var result = mapper.Map<LocatedSource, LocatedDest>(new LocatedSource { Location = new Address { City = "oslo" } });

        result.Location.Should().Be("OSLO");
    }

    public class FlatDest { public string CustomerName { get; set; } = "initial"; }

    [Fact]
    public void Map_Condition_OnFlattenedMember_IsHonoured()
    {
        var mapper = Config(p => p.Add<Order, FlatDest>()
            .ForMember(d => d.CustomerName, o => o.Condition(s => s.Id > 0))).CreateMapper();

        var skipped = mapper.Map<Order, FlatDest>(new Order { Id = 0, Customer = new Customer { Name = "n" } });
        var applied = mapper.Map<Order, FlatDest>(new Order { Id = 1, Customer = new Customer { Name = "n" } });

        skipped.CustomerName.Should().Be("initial");
        applied.CustomerName.Should().Be("n");
    }

    public class TextAgedCustomer { public string Age { get; set; } = "41"; }
    public class AgedOrder { public TextAgedCustomer? Customer { get; set; } = new(); }
    public record AgedOrderRec(int customerAge);

    [Fact]
    public void Map_FlattenedCtorParam_WithNoConversion_GetsItsFallback_AndValidationReportsIt()
    {
        var config = Config(p => p.Add<AgedOrder, AgedOrderRec>()
            .ForMember(d => d.customerAge, o => o.Condition(_ => true)));

        var result = config.CreateMapper().Map<AgedOrder, AgedOrderRec>(new AgedOrder());

        result.customerAge.Should().Be(0);
        var act = () => config.AssertConfigurationIsValid();
        act.Should().Throw<DeltaMapperException>().WithMessage("*Unmapped constructor parameter 'customerAge'*");
    }

    public class Unbuildable
    {
        public Unbuildable(int id, string missing) { Id = id; Missing = missing; }
        public int Id { get; }
        public string Missing { get; }
    }

    [Fact]
    public void Build_NoResolvableConstructor_Throws()
    {
        var act = () => Config(p => p.Add<PersonSource, Unbuildable>());

        act.Should().Throw<DeltaMapperException>().WithMessage("*'Unbuildable'*missing*");
    }

    // ── A replaced registration is not resolved ──────────────────────────────

    [Fact]
    public void Build_ReplacedRegistrationWithNoUsableConstructor_DoesNotThrow()
    {
        var mapper = Config(p =>
        {
            p.Add<PersonSource, Unbuildable>();
            p.Add<PersonSource, Unbuildable>().ConstructUsing(src => new Unbuildable(src.Id, "built"));
        }).CreateMapper();

        mapper.Map<PersonSource, Unbuildable>(new PersonSource { Id = 7 }).Missing.Should().Be("built");
    }

    [Fact]
    public void Build_LastRegistrationWithNoUsableConstructor_StillThrows()
    {
        var act = () => Config(p =>
        {
            p.Add<PersonSource, Unbuildable>().ConstructUsing(src => new Unbuildable(src.Id, "built"));
            p.Add<PersonSource, Unbuildable>();
        });

        act.Should().Throw<DeltaMapperException>().WithMessage("*'Unbuildable'*missing*");
    }

    // ── A cycle through constructor-built types ──────────────────────────────

    public class CycParent { public int Id { get; set; } public List<CycChild> Children { get; set; } = []; }
    public class CycChild { public int Id { get; set; } public CycParent? Parent { get; set; } }
    public record CycParentRec(int Id, List<CycChildRec> Children);
    public record CycChildRec(int Id, CycParentRec? Parent);

    [Fact]
    public void Cycle_ThroughConstructorTypes_ThrowsDeltaMapperException()
    {
        var mapper = Config(p => { p.Add<CycParent, CycParentRec>(); p.Add<CycChild, CycChildRec>(); }).CreateMapper();
        var parent = new CycParent { Id = 1 };
        parent.Children.Add(new CycChild { Id = 2, Parent = parent });

        var act = () => mapper.Map<CycParent, CycParentRec>(parent);

        act.Should().Throw<DeltaMapperException>().WithMessage("*CycParentRec*constructor*");
    }

    // ── Patch on constructor-built types ─────────────────────────────────────

    public class PatchSrc { public int Id { get; set; } = 1; public string Name { get; set; } = "new"; }
    public class CtorOnlyDst { public CtorOnlyDst(int id) { Id = id; } public int Id { get; set; } public string Name { get; set; } = ""; }
    public record PatchRec(int Id, string Name);

    [Fact]
    public void Patch_ConstructorOnlyClass_ReportsTheChangesAndReturnsTheNewInstance()
    {
        var mapper = Config(p => p.Add<PatchSrc, CtorOnlyDst>()).CreateMapper();

        var diff = mapper.Patch(new PatchSrc(), new CtorOnlyDst(1) { Name = "old" });

        diff.Result.Name.Should().Be("new");
        diff.HasChanges.Should().BeTrue();
        diff.Changes.Should().ContainSingle(c => c.PropertyName == "Name" && (string?)c.From == "old" && (string?)c.To == "new");
    }

    [Fact]
    public void Patch_Record_ReportsTheChangesAndReturnsTheNewInstance()
    {
        var mapper = Config(p => p.Add<PatchSrc, PatchRec>()).CreateMapper();

        var diff = mapper.Patch(new PatchSrc(), new PatchRec(1, "old"));

        diff.Result.Should().Be(new PatchRec(1, "new"));
        diff.Changes.Should().ContainSingle(c => c.PropertyName == "Name");
    }

    // ── A non-public parameterless constructor beside a public one with parameters ──

    public class PrivateCtorOrderDto { public int Id { get; set; } public string Name { get; set; } = ""; }

    public class PrivateCtorOrder
    {
        private PrivateCtorOrder() => BuiltThrough = "private()";
        public PrivateCtorOrder(int id, string name) { Id = id; Name = name; BuiltThrough = "public(int, string)"; }
        public string BuiltThrough { get; private set; }
        public int Id { get; set; }
        public string Name { get; set; } = "";
    }

    [Fact]
    public void Map_NonPublicParameterlessConstructor_IsUsedAndMembersAreAssigned()
    {
        var mapper = Config(p => p.Add<PrivateCtorOrderDto, PrivateCtorOrder>()).CreateMapper();

        var result = mapper.Map<PrivateCtorOrderDto, PrivateCtorOrder>(new PrivateCtorOrderDto { Id = 7, Name = "n" });

        result.BuiltThrough.Should().Be("private()");
        result.Id.Should().Be(7);
        result.Name.Should().Be("n");
    }

    [Fact]
    public void ProjectTo_NonPublicParameterlessConstructor_GivesTheSameValuesAsMap()
    {
        var mapper = Config(p => p.Add<PrivateCtorOrderDto, PrivateCtorOrder>()).CreateMapper();
        var query = new[] { new PrivateCtorOrderDto { Id = 7, Name = "n" } }.AsQueryable();

        var result = mapper.ProjectTo<PrivateCtorOrder>(query).Single();

        result.BuiltThrough.Should().Be("private()");
        result.Id.Should().Be(7);
        result.Name.Should().Be("n");
    }

    // ── A narrowing pair on a constructor parameter ──────────────────────────

    public class WideSource { public long Count { get; set; } }
    public class WideNullableSource { public long? Count { get; set; } }
    public record NarrowRec(int Count);

    [Fact]
    public void Map_LongIntoIntConstructorParameter_Throws()
    {
        var mapper = Config(p => p.Add<WideSource, NarrowRec>()).CreateMapper();

        var act = () => mapper.Map<WideSource, NarrowRec>(new WideSource { Count = 5 });

        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Map_NonNullNullableLongIntoIntConstructorParameter_Throws()
    {
        var mapper = Config(p => p.Add<WideNullableSource, NarrowRec>()).CreateMapper();

        var act = () => mapper.Map<WideNullableSource, NarrowRec>(new WideNullableSource { Count = 5 });

        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Map_NullNullableLongIntoIntConstructorParameter_GivesZero()
    {
        var mapper = Config(p => p.Add<WideNullableSource, NarrowRec>()).CreateMapper();

        var result = mapper.Map<WideNullableSource, NarrowRec>(new WideNullableSource { Count = null });

        result.Count.Should().Be(0);
    }
}
