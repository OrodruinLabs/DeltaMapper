using DeltaMapper.Configuration;
using DeltaMapper.Planning;
using DeltaMapper.Runtime;
using FluentAssertions;
using Xunit;

namespace DeltaMapper.UnitTests.Planning;

public class MemberPlanResolverTests
{
    // ── Helpers ──────────────────────────────────────────────────────────────

    private sealed class Inline<TSrc, TDst> : Profile
    {
        public Inline(Action<IMappingExpression<TSrc, TDst>>? configure)
        {
            var map = CreateMap<TSrc, TDst>();
            configure?.Invoke(map);
        }
    }

    private static readonly Dictionary<(Type, Type), TypeConverterEntry> NoConverters = new();

    private static TypeMapPlan Plan<TSrc, TDst>(
        Action<IMappingExpression<TSrc, TDst>>? configure = null,
        Dictionary<(Type, Type), TypeConverterEntry>? converters = null,
        (Type, Type)[]? registeredPairs = null)
        => MemberPlanResolver.Resolve(
            new Inline<TSrc, TDst>(configure).TypeMaps[0], converters ?? NoConverters, registeredPairs ?? [], [], skipsNullByDefault: false, convertsSimpleTypes: false);

    private static MemberPlan Member(TypeMapPlan plan, string name)
        => plan.Members.Single(m => m.Name.Equals(name, StringComparison.OrdinalIgnoreCase));

    // ── Models ───────────────────────────────────────────────────────────────

    public enum EA { X = 1, Y = 2 }
    public enum EB { Y = 1, X = 2 }

    public class Customer { public string Name { get; set; } = ""; public int Age { get; set; } }
    public class Order { public int Id { get; set; } public Customer? Customer { get; set; } }
    public class Address { public string City { get; set; } = ""; }
    public class AddressDto { public string City { get; set; } = ""; }
    public class Item { public int Id { get; set; } }
    public class ItemDto { public int Id { get; set; } }
    public class Holder<T> { public T Value { get; set; } = default!; }

    public interface ILocated { string City { get; } }
    public class Located : ILocated { public string City { get; set; } = ""; }
    public class LocatedDto { public string City { get; set; } = ""; }
    public class OtherDto { public string City { get; set; } = ""; }

    public class PersonSrc { public int Id { get; set; } public string Name { get; set; } = ""; }
    public class PersonDto { public int Id { get; set; } public string Name { get; set; } = ""; }
    public record PersonRec(int Id, string Name);

    // ── Convention rules ─────────────────────────────────────────────────────

    [Fact]
    public void NameMatch_IsSourceMember_Direct()
    {
        var plan = Plan<PersonSrc, PersonDto>();

        var id = Member(plan, "Id");
        id.Kind.Should().Be(MemberMapKind.SourceMember);
        id.Source!.ToString().Should().Be("Id");
        id.Conversion.Should().Be(ConversionKind.Direct);
        id.IsMapped.Should().BeTrue();
        plan.Constructor.Should().BeNull();
        plan.ConstructorParameters.Should().BeEmpty();
    }

    public class UpperSrc { public int ID { get; set; } }
    public class LowerDst { public int Id { get; set; } }

    [Fact]
    public void NameMatch_IgnoresCase()
    {
        var id = Member(Plan<UpperSrc, LowerDst>(), "Id");

        id.Kind.Should().Be(MemberMapKind.SourceMember);
        id.Source!.ToString().Should().Be("ID");
    }

    [Fact]
    public void ExplicitConfiguration_BeatsNameMatch()
    {
        var mapFrom = Plan<PersonSrc, PersonDto>(m => m.ForMember(d => d.Name, o => o.MapFrom(s => s.Name + "!")));
        var ignore = Plan<PersonSrc, PersonDto>(m => m.ForMember(d => d.Name, o => o.Ignore()));
        var substitute = Plan<PersonSrc, PersonDto>(m => m.ForMember(d => d.Name, o => o.NullSubstitute("x")));

        Member(mapFrom, "Name").Kind.Should().Be(MemberMapKind.Explicit);
        Member(mapFrom, "Name").Source.Should().BeNull();
        Member(mapFrom, "Name").SourceValueType.Should().Be(typeof(string));
        Member(ignore, "Name").Kind.Should().Be(MemberMapKind.Ignored);
        Member(ignore, "Name").IsMapped.Should().BeTrue();
        Member(substitute, "Name").Kind.Should().Be(MemberMapKind.NullSubstitute);
        Member(substitute, "Name").Source!.ToString().Should().Be("Name");
    }

    public class OrderFlatDto { public int Id { get; set; } public string CustomerName { get; set; } = ""; }

    [Fact]
    public void OwnFlattening_IsFlattened()
    {
        var member = Member(Plan<Order, OrderFlatDto>(), "CustomerName");

        member.Kind.Should().Be(MemberMapKind.Flattened);
        member.Source!.ToString().Should().Be("Customer.Name");
        member.Source.LeafType.Should().Be(typeof(string));
        member.Conversion.Should().Be(ConversionKind.Direct);
        member.IsMapped.Should().BeTrue();
    }

    public class BothSrc { public string CustomerName { get; set; } = ""; public Customer? Customer { get; set; } }
    public class BothDst { public string CustomerName { get; set; } = ""; }

    [Fact]
    public void NameMatch_BeatsFlattening()
    {
        var member = Member(Plan<BothSrc, BothDst>(), "CustomerName");

        member.Kind.Should().Be(MemberMapKind.SourceMember);
        member.Source!.ToString().Should().Be("CustomerName");
    }

    public class OrderWideDto { public long CustomerAge { get; set; } }

    [Fact]
    public void FlattenedLeafNeedingWidening_IsIncompatible()
    {
        var member = Member(Plan<Order, OrderWideDto>(), "CustomerAge");

        member.Kind.Should().Be(MemberMapKind.Flattened);
        member.Conversion.Should().Be(ConversionKind.Incompatible);
        member.IsMapped.Should().BeFalse();
    }

    public class FlatSrc { public int Id { get; set; } public string CustomerName { get; set; } = ""; public string CustomerEmail { get; set; } = ""; }
    public class CustomerDst { public string Name { get; set; } = ""; public string Email { get; set; } = ""; }
    public class NestedDst { public int Id { get; set; } public CustomerDst? Customer { get; set; } }

    [Fact]
    public void Unflattening_ListsParts()
    {
        var member = Member(Plan<FlatSrc, NestedDst>(), "Customer");

        member.Kind.Should().Be(MemberMapKind.Unflattened);
        member.IsMapped.Should().BeTrue();
        member.UnflattenParts.Select(p => (p.Source.Name, p.NestedDestination.Name))
            .Should().BeEquivalentTo([("CustomerName", "Name"), ("CustomerEmail", "Email")]);
    }

    public class ExtraDst { public int Id { get; set; } public string Nothing { get; set; } = ""; }

    [Fact]
    public void NoSource_IsUnmapped()
    {
        var member = Member(Plan<PersonSrc, ExtraDst>(), "Nothing");

        member.Kind.Should().Be(MemberMapKind.Unmapped);
        member.IsMapped.Should().BeFalse();
        member.Source.Should().BeNull();
    }

    public class OddSource
    {
        public string this[int index] => "x";
        public string Code { set { } }
    }

    public class OddDest { public string Item { get; set; } = ""; public string Code { get; set; } = ""; }

    [Fact]
    public void SourceIndexerAndWriteOnlyProperty_AreNotCandidates()
    {
        var plan = Plan<OddSource, OddDest>();

        Member(plan, "Item").Kind.Should().Be(MemberMapKind.Unmapped);
        Member(plan, "Code").Kind.Should().Be(MemberMapKind.Unmapped);
    }

    public class ConditionDst { public int Id { get; set; } public string Name { get; set; } = ""; }

    [Fact]
    public void ConditionOnlyConfiguration_DoesNotStopConventionMatching()
    {
        var member = Member(
            Plan<PersonSrc, ConditionDst>(m => m.ForMember(d => d.Name, o => o.Condition(s => s.Id > 0))), "Name");

        member.Kind.Should().Be(MemberMapKind.SourceMember);
        member.Configuration!.ConditionPredicate.Should().NotBeNull();
    }

    // ── Conversion classification ────────────────────────────────────────────

    public static IEnumerable<object[]> ConversionCases() =>
    [
        [typeof(int), typeof(long), false, "NumericWidening"],
        [typeof(int), typeof(int?), false, "Direct"],
        [typeof(int?), typeof(int), false, "NullableToValue"],
        [typeof(EA?), typeof(EA), false, "SameEnumNullability"],
        [typeof(EA), typeof(EB), false, "EnumByName"],
        [typeof(string), typeof(DateTime), true, "TypeConverter"],
        [typeof(Address), typeof(string), true, "TypeConverter"],
        [typeof(string), typeof(string), true, "Direct"],
        [typeof(Dictionary<string, int>), typeof(IDictionary<string, long>), false, "Dictionary"],
        [typeof(List<Item>), typeof(IReadOnlyList<ItemDto>), false, "Collection"],
        [typeof(Address), typeof(AddressDto), false, "NestedMap"],
        [typeof(string), typeof(int), false, "Incompatible"],
    ];

    [Theory]
    [MemberData(nameof(ConversionCases))]
    public void Conversion_Classification(Type source, Type destination, bool withConverter, string expected)
    {
        var profileType = typeof(Inline<,>).MakeGenericType(
            typeof(Holder<>).MakeGenericType(source), typeof(Holder<>).MakeGenericType(destination));
        var profile = (Profile)Activator.CreateInstance(profileType, [null])!;
        var converters = new Dictionary<(Type, Type), TypeConverterEntry>();
        if (withConverter)
            converters[(source, destination)] = TypeConverterEntry.OfFunc<object?, object?>(value => value);

        var member = MemberPlanResolver.Resolve(profile.TypeMaps[0], converters, [], [], skipsNullByDefault: false, convertsSimpleTypes: false).Members.Single();

        member.Kind.Should().Be(MemberMapKind.SourceMember);
        member.Conversion.Should().Be(Enum.Parse<ConversionKind>(expected));
        member.SourceValueType.Should().Be(source);
    }

    [Fact]
    public void InterfaceMember_WithAnImplementationMap_PlansANestedMapByInstance()
    {
        var member = Plan<Holder<ILocated>, Holder<LocatedDto>>(registeredPairs: [(typeof(Located), typeof(LocatedDto))])
            .Members.Single();

        member.Conversion.Should().Be(ConversionKind.NestedMap);
        member.NestedSource.Should().Be(NestedSource.ByInstance);
        member.ProjectionConversion.Should().Be(ConversionKind.Incompatible);
    }

    [Fact]
    public void InterfaceMember_WithAMapForTheInterface_PlansANestedMapByTheDeclaredType()
    {
        var member = Plan<Holder<ILocated>, Holder<LocatedDto>>(
            registeredPairs: [(typeof(ILocated), typeof(LocatedDto)), (typeof(Located), typeof(LocatedDto))])
            .Members.Single();

        member.Conversion.Should().Be(ConversionKind.NestedMap);
        member.NestedSource.Should().Be(NestedSource.Declared);
        member.ProjectionConversion.Should().Be(ConversionKind.Incompatible);
    }

    [Fact]
    public void InterfaceMember_WithNoMapForAnImplementationOrTheInterface_StaysIncompatible()
    {
        var member = Plan<Holder<ILocated>, Holder<LocatedDto>>(registeredPairs: [(typeof(Located), typeof(OtherDto))])
            .Members.Single();

        member.Conversion.Should().Be(ConversionKind.Incompatible);
        member.IsMapped.Should().BeFalse();
    }

    [Fact]
    public void InterfaceMember_WithATypeConverter_PlansTheConverter()
    {
        var converters = new Dictionary<(Type, Type), TypeConverterEntry> { [(typeof(ILocated), typeof(LocatedDto))] = TypeConverterEntry.OfFunc<object?, object?>(v => v) };

        var member = Plan<Holder<ILocated>, Holder<LocatedDto>>(
            converters: converters, registeredPairs: [(typeof(Located), typeof(LocatedDto))]).Members.Single();

        member.Conversion.Should().Be(ConversionKind.TypeConverter);
    }

    [Fact]
    public void Conversion_Collection_RecordsElementTypes()
    {
        var member = Plan<Holder<List<Item>>, Holder<IReadOnlyList<ItemDto>>>().Members.Single();

        member.SourceElementType.Should().Be(typeof(Item));
        member.DestinationElementType.Should().Be(typeof(ItemDto));
    }

    [Fact]
    public void Property_WithIncompatibleNameMatch_IsNotMapped()
    {
        var member = Plan<Holder<string>, Holder<int>>().Members.Single();

        member.IsMapped.Should().BeFalse();
    }

    // ── Constructors ─────────────────────────────────────────────────────────

    [Fact]
    public void PositionalRecord_UsesItsConstructor()
    {
        var plan = Plan<PersonSrc, PersonRec>();

        plan.Constructor.Should().NotBeNull();
        plan.ConstructorParameters.Select(p => p.Name).Should().Equal("Id", "Name");
        plan.ConstructorParameters.Should().OnlyContain(p => p.Parameter != null && p.Property != null);
        plan.Properties.Should().BeEmpty();
        plan.Members.Should().HaveCount(2);
    }

    public record OrderFlatRec(int Id, string CustomerName);

    [Fact]
    public void Constructor_FlattenedParameter_Resolves()
    {
        var plan = Plan<Order, OrderFlatRec>();

        plan.ConstructorParameters.Should().HaveCount(2);
        plan.ConstructorParameters[1].Kind.Should().Be(MemberMapKind.Flattened);
        plan.ConstructorParameters[1].Source!.ToString().Should().Be("Customer.Name");
    }

    public class MultiCtor
    {
        public MultiCtor(int id) { Id = id; }
        public MultiCtor(int id, string name) { Id = id; Name = name; }
        public MultiCtor(int id, string name, string missing) { Id = id; Name = name; Missing = missing; }
        public int Id { get; }
        public string Name { get; } = "";
        public string Missing { get; } = "";
    }

    [Fact]
    public void Constructor_LargestResolvableWins()
    {
        var plan = Plan<PersonSrc, MultiCtor>();

        plan.ConstructorParameters.Select(p => p.Name).Should().Equal("id", "name");
    }

    public class PagedCtor
    {
        public PagedCtor(int id) { Id = id; }
        public PagedCtor(int id, int page = 1) { Id = id; Page = page; }
        public int Id { get; }
        public int Page { get; }
    }

    [Fact]
    public void Constructor_DeclaredDefault_DoesNotResolveByItself()
    {
        var plan = Plan<PersonSrc, PagedCtor>();

        plan.ConstructorParameters.Select(p => p.Name).Should().Equal("id");
    }

    public class NoDefaultCtor
    {
        public NoDefaultCtor(int id, int extra) { Id = id; Extra = extra; }
        public int Id { get; }
        public int Extra { get; }
    }

    [Fact]
    public void Constructor_IgnoredParameter_HasFallback()
    {
        var withDefault = Plan<PersonSrc, PagedCtor>(m => m.ForMember(d => d.Page, o => o.Ignore()));
        var withoutDefault = Plan<PersonSrc, NoDefaultCtor>(m => m.ForMember(d => d.Extra, o => o.Ignore()));

        withDefault.ConstructorParameters.Should().HaveCount(2);
        withDefault.ConstructorParameters[1].Kind.Should().Be(MemberMapKind.Ignored);
        withDefault.ConstructorParameters[1].Fallback.Should().Be(1);
        withoutDefault.ConstructorParameters[1].Fallback.Should().Be(0);
    }

    public class IdOnlySrc { public int Id { get; set; } }
    public record ExtraParamRec(int Id, string? Extra);

    [Fact]
    public void Constructor_ConditionOnlyConfig_CountsAsResolved()
    {
        var plan = Plan<IdOnlySrc, ExtraParamRec>(m => m.ForMember(d => d.Extra, o => o.Condition(_ => true)));

        plan.ConstructorParameters.Should().HaveCount(2);
        plan.ConstructorParameters[1].Kind.Should().Be(MemberMapKind.Unmapped);
        plan.ConstructorParameters[1].Fallback.Should().BeNull();
    }

    public class Target
    {
        public Target(int id, string missing) { Id = id; Missing = missing; }
        public int Id { get; }
        public string Missing { get; }
    }

    [Fact]
    public void Constructor_NoneResolves_Throws()
    {
        var act = () => Plan<PersonSrc, Target>();

        act.Should().Throw<DeltaMapperException>().WithMessage("*No constructor of 'Target'*missing*");
    }

    public class PrivateCtorDst
    {
        private PrivateCtorDst() { }
        public PrivateCtorDst(int id) { Id = id; }
        public int Id { get; set; }
        public string Name { get; set; } = "";
    }

    [Fact]
    public void NonPublicParameterlessCtor_StaysOnPropertyPath()
    {
        var plan = Plan<PersonSrc, PrivateCtorDst>();

        plan.Constructor.Should().BeNull();
        plan.Properties.Select(p => p.Name).Should().BeEquivalentTo("Id", "Name");
    }

    public class GetOnly
    {
        public GetOnly(int id, string name) { Id = id; Name = name; }
        public int Id { get; }
        public string Name { get; }
    }

    [Fact]
    public void GetOnlyClassWithoutParameterlessCtor_UsesConstructor()
    {
        var plan = Plan<PersonSrc, GetOnly>();

        plan.Constructor.Should().NotBeNull();
        plan.ConstructorParameters.Should().HaveCount(2);
        plan.Properties.Should().BeEmpty();
    }

    public class InitOnly { public int Id { get; init; } public string Name { get; init; } = ""; }

    [Fact]
    public void InitOnlyType_FallsBackToParameterlessCtor()
    {
        var plan = Plan<PersonSrc, InitOnly>();

        plan.Constructor.Should().NotBeNull();
        plan.Constructor!.GetParameters().Should().BeEmpty();
        plan.ConstructorParameters.Should().BeEmpty();
        plan.Properties.Select(p => p.Name).Should().BeEquivalentTo("Id", "Name");
    }

    [Fact]
    public void CustomFactory_SkipsConstructorSelection()
    {
        var plan = Plan<PersonSrc, PersonRec>(m => m.ConstructUsing(s => new PersonRec(s.Id, s.Name)));

        plan.Constructor.Should().BeNull();
        plan.Properties.Select(p => p.Name).Should().BeEquivalentTo("Id", "Name");
    }

    public class NameSrc { public string Name { get; set; } = ""; }
    public record ExtraRec(string Name) { public string Extra { get; init; } = ""; }

    [Fact]
    public void ExtraInitProperty_IsAProperty_CoveredOnesAreNot()
    {
        var plan = Plan<NameSrc, ExtraRec>();

        plan.ConstructorParameters.Select(p => p.Name).Should().Equal("Name");
        plan.Properties.Select(p => p.Name).Should().Equal("Extra");
    }

    public record NestedRec(int Id, AddressDto Address);
    public class NestedSrc { public int Id { get; set; } public Address? Address { get; set; } }

    [Fact]
    public void ConstructorParameter_GetsTheSameConversionsAsAProperty()
    {
        var plan = Plan<NestedSrc, NestedRec>();

        plan.ConstructorParameters[1].Conversion.Should().Be(ConversionKind.NestedMap);
        plan.ConstructorParameters[1].IsMapped.Should().BeTrue();
    }
}
