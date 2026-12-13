using System.Globalization;
using System.Linq.Expressions;
using DeltaMapper.Configuration;
using FluentAssertions;
using Xunit;
using static DeltaMapper.UnitTests.TestMappers;

namespace DeltaMapper.UnitTests;

/// <summary>GetProjection builds projections from the member plan; run here through LINQ to objects.</summary>
public class ProjectionTests
{
    private static List<TDst> Project<TSrc, TDst>(MapperConfiguration config, params TSrc[] items)
        => items.AsQueryable().Select(config.GetProjection<TSrc, TDst>()).ToList();

    private static bool Contains<T>(Expression expression) where T : Expression
    {
        var finder = new Finder<T>();
        finder.Visit(expression);
        return finder.Found;
    }

    private sealed class Finder<T> : ExpressionVisitor where T : Expression
    {
        public bool Found { get; private set; }
        public override Expression? Visit(Expression? node)
        {
            if (node is T) Found = true;
            return base.Visit(node);
        }
    }

    // ── Models ───────────────────────────────────────────────────────────────

    public class Customer { public int Id { get; set; } public string Name { get; set; } = ""; }
    public class Item { public int Id { get; set; } public string Sku { get; set; } = ""; }

    public class Order
    {
        public int Id { get; set; }
        public string? Note { get; set; }
        public int? Rank { get; set; }
        public Customer? Customer { get; set; }
        public List<Item> Items { get; set; } = [];
    }

    public record PosRec(int Id, string? Note);
    public record ExtraRec(int Id) { public string? Note { get; init; } }
    public class OrderDto { public int Id { get; set; } public string? Note { get; set; } }

    public class GetOnly
    {
        public GetOnly(int id, string? note) { Id = id; Note = note; }
        public int Id { get; }
        public string? Note { get; }
    }

    // ── Cache and entry points ───────────────────────────────────────────────

    [Fact]
    public void GetProjection_IsCached()
    {
        var config = ConfigurationFor(p => p.Add<Order, OrderDto>());

        config.GetProjection<Order, OrderDto>().Should().BeSameAs(config.GetProjection<Order, OrderDto>());
    }

    [Fact]
    public void GetProjection_NonGeneric_MatchesGeneric()
    {
        var config = ConfigurationFor(p => p.Add<Order, OrderDto>());

        var nonGeneric = config.GetProjection(typeof(Order), typeof(OrderDto));

        nonGeneric.Should().BeSameAs(config.GetProjection<Order, OrderDto>());
        nonGeneric.ReturnType.Should().Be(typeof(OrderDto));
    }

    [Fact]
    public void GetProjection_MissingMap_Throws()
    {
        var config = ConfigurationFor(p => p.Add<Order, OrderDto>());

        var act = () => config.GetProjection<Order, PosRec>();

        act.Should().Throw<DeltaMapperException>().WithMessage("*No mapping configuration found for*");
    }

    public class StatusSource { public string Status { get; set; } = ""; }
    public class StatusDest { public int Status { get; set; } }

    [Fact]
    public void GetProjection_FailedBuild_IsNotCached()
    {
        var config = ConfigurationFor(p => p.Add<StatusSource, StatusDest>());

        var first = () => config.GetProjection<StatusSource, StatusDest>();
        var second = () => config.GetProjection<StatusSource, StatusDest>();

        first.Should().Throw<DeltaMapperException>();
        second.Should().Throw<DeltaMapperException>();
    }

    [Fact]
    public void GetProjection_ConcurrentFirstCalls_AllSucceed()
    {
        var config = ConfigurationFor(p => p.Add<Order, PosRec>());

        var results = Enumerable.Range(0, 32).AsParallel().WithDegreeOfParallelism(8)
            .Select(_ => config.GetProjection<Order, PosRec>().Compile()(new Order { Id = 3, Note = "n" }))
            .ToList();

        results.Should().OnlyContain(r => r == new PosRec(3, "n"));
    }

    // ── Construction shapes ──────────────────────────────────────────────────

    [Fact]
    public void PositionalRecord_IsNewWithMembers()
    {
        var config = ConfigurationFor(p => p.Add<Order, PosRec>());

        var projection = config.GetProjection<Order, PosRec>();

        var body = projection.Body.Should().BeAssignableTo<NewExpression>().Subject;
        body.Members.Should().NotBeNull().And.HaveCount(2);
        Project<Order, PosRec>(config, new Order { Id = 1, Note = "a" }).Single().Should().Be(new PosRec(1, "a"));
    }

    [Fact]
    public void RecordWithExtraInitProperty_IsMemberInitOverNew()
    {
        var config = ConfigurationFor(p => p.Add<Order, ExtraRec>());

        config.GetProjection<Order, ExtraRec>().Body.Should().BeAssignableTo<MemberInitExpression>();
        var result = Project<Order, ExtraRec>(config, new Order { Id = 2, Note = "b" }).Single();
        result.Id.Should().Be(2);
        result.Note.Should().Be("b");
    }

    [Fact]
    public void SettableClass_IsMemberInit()
    {
        var config = ConfigurationFor(p => p.Add<Order, OrderDto>());

        config.GetProjection<Order, OrderDto>().Body.Should().BeAssignableTo<MemberInitExpression>();
        Project<Order, OrderDto>(config, new Order { Id = 2, Note = "b" }).Single().Note.Should().Be("b");
    }

    [Fact]
    public void GetOnlyCtorClass_Projects()
    {
        var config = ConfigurationFor(p => p.Add<Order, GetOnly>());

        var result = Project<Order, GetOnly>(config, new Order { Id = 4, Note = "c" }).Single();

        result.Id.Should().Be(4);
        result.Note.Should().Be("c");
    }

    public class Odd
    {
        public Odd(int id) { Id = id; }
        public long Id { get; }
    }

    [Fact]
    public void CtorParameterWithoutMatchingProperty_BuildsWithoutMembers()
    {
        var config = ConfigurationFor(p => p.Add<Order, Odd>());

        var body = (NewExpression)config.GetProjection<Order, Odd>().Body;

        body.Members.Should().BeNull();
        Project<Order, Odd>(config, new Order { Id = 9 }).Single().Id.Should().Be(9L);
    }

    public class Paged
    {
        public Paged(int id, int page = 1) { Id = id; Page = page; }
        public int Id { get; }
        public int Page { get; }
    }

    [Fact]
    public void IgnoredCtorParameter_UsesDeclaredDefault()
    {
        var config = ConfigurationFor(p => p.Add<Order, Paged>().ForMember(d => d.Page, o => o.Ignore()));

        Project<Order, Paged>(config, new Order { Id = 1 }).Single().Page.Should().Be(1);
    }

    // ── Bindings ─────────────────────────────────────────────────────────────

    public record FlatRec(int Id, string? CustomerName);

    [Fact]
    public void Flattened_IntoCtorParameter()
    {
        var config = ConfigurationFor(p => p.Add<Order, FlatRec>());

        Project<Order, FlatRec>(config, new Order { Id = 1, Customer = new Customer { Name = "x" } })
            .Single().Should().Be(new FlatRec(1, "x"));
    }

    public record CustomerRec(string Name);
    public record NestedRec(int Id, CustomerRec? Customer);

    [Fact]
    public void NestedMember_UsesNestedMap()
    {
        var config = ConfigurationFor(p => { p.Add<Customer, CustomerRec>(); p.Add<Order, NestedRec>(); });

        Project<Order, NestedRec>(config, new Order { Id = 1, Customer = new Customer { Name = "x" } })
            .Single().Should().Be(new NestedRec(1, new CustomerRec("x")));
    }

    [Fact]
    public void NestedMember_NullSource_GivesNull()
    {
        var config = ConfigurationFor(p => { p.Add<Customer, CustomerRec>(); p.Add<Order, NestedRec>(); });

        Project<Order, NestedRec>(config, new Order { Id = 1, Customer = null })
            .Single().Should().Be(new NestedRec(1, null));
    }

    public record ItemRec(string Sku);
    public record ListRec(int Id, List<ItemRec> Items);
    public record ReadOnlyListRec(int Id, IReadOnlyList<ItemRec> Items);
    public record ArrayRec(int Id, ItemRec[] Items);
    public class ListCls { public int Id { get; set; } public List<ItemRec> Items { get; set; } = []; }

    [Fact]
    public void Collections_ListReadOnlyListArrayAndSettable()
    {
        var config = ConfigurationFor(p =>
        {
            p.Add<Item, ItemRec>();
            p.Add<Order, ListRec>();
            p.Add<Order, ReadOnlyListRec>();
            p.Add<Order, ArrayRec>();
            p.Add<Order, ListCls>();
        });
        var order = new Order { Id = 1, Items = [new Item { Sku = "a" }, new Item { Sku = "b" }] };
        var expected = new[] { new ItemRec("a"), new ItemRec("b") };

        Project<Order, ListRec>(config, order).Single().Items.Should().Equal(expected);
        Project<Order, ReadOnlyListRec>(config, order).Single().Items.Should().Equal(expected);
        Project<Order, ArrayRec>(config, order).Single().Items.Should().Equal(expected);
        Project<Order, ListCls>(config, order).Single().Items.Should().Equal(expected);
    }

    public class FlatCustomer { public int Id { get; set; } public string CustomerName { get; set; } = ""; }
    public class CustomerCls { public string Name { get; set; } = ""; }
    public class UnflatDto { public int Id { get; set; } public CustomerCls? Customer { get; set; } }

    [Fact]
    public void Unflattened_Member_IsProjected()
    {
        var config = ConfigurationFor(p => p.Add<FlatCustomer, UnflatDto>());

        Project<FlatCustomer, UnflatDto>(config, new FlatCustomer { Id = 1, CustomerName = "u" })
            .Single().Customer!.Name.Should().Be("u");
    }

    public class RankDto { public int Rank { get; set; } }

    [Fact]
    public void NullableToValue_Coalesces()
    {
        var config = ConfigurationFor(p => p.Add<Order, RankDto>());

        Project<Order, RankDto>(config, new Order { Rank = null }, new Order { Rank = 5 })
            .Select(r => r.Rank).Should().Equal(0, 5);
    }

    public record LabelRec(int Id, string Label);

    [Fact]
    public void MapFrom_IntoCtorParameter()
    {
        var config = ConfigurationFor(p => p.Add<Order, LabelRec>().ForMember(d => d.Label, o => o.MapFrom(s => "#" + s.Id)));

        Project<Order, LabelRec>(config, new Order { Id = 7 }).Single().Label.Should().Be("#7");
    }

    public record BuyerRec(CustomerRec? Buyer);

    [Fact]
    public void MapFrom_ComplexType_UsesNestedMap()
    {
        var config = ConfigurationFor(p =>
        {
            p.Add<Customer, CustomerRec>();
            p.Add<Order, BuyerRec>().ForMember(d => d.Buyer, o => o.MapFrom(s => s.Customer));
        });

        Project<Order, BuyerRec>(config, new Order { Customer = new Customer { Name = "b" } })
            .Single().Buyer.Should().Be(new CustomerRec("b"));
    }

    // ── Enums ────────────────────────────────────────────────────────────────

    public enum EA { X = 1, Y = 2 }
    public enum EB { Y = 1, X = 2 }
    public enum EC { X = 1, Y = 2 }
    public enum ED { X = 1, Y = 2, Z = 3 }
    public enum EMissing { X = 1 }

    [Flags] public enum FA { None = 0, Read = 1, Write = 2 }
    [Flags] public enum FB { None = 0, Read = 2, Write = 1 }

    public class KindSrc<T> { public T Kind { get; set; } = default!; }
    public record KindDst<T>(T Kind);

    [Fact]
    public void Enum_ByName_DifferentNumbering()
    {
        var config = ConfigurationFor(p => p.Add<KindSrc<EA>, KindDst<EB>>());

        Project<KindSrc<EA>, KindDst<EB>>(config, new() { Kind = EA.X }, new() { Kind = EA.Y })
            .Select(r => r.Kind).Should().Equal(EB.X, EB.Y);
    }

    [Fact]
    public void Enum_SameNumbering_IsPlainConvert()
    {
        var config = ConfigurationFor(p => p.Add<KindSrc<EA>, KindDst<EC>>());

        Contains<ConditionalExpression>(config.GetProjection<KindSrc<EA>, KindDst<EC>>().Body).Should().BeFalse();
        Project<KindSrc<EA>, KindDst<EC>>(config, new KindSrc<EA> { Kind = EA.Y }).Single().Kind.Should().Be(EC.Y);
    }

    [Fact]
    public void Enum_DestinationWithExtraMembers_UndefinedValueIsNotARealMember()
    {
        var config = ConfigurationFor(p => p.Add<KindSrc<EA>, KindDst<ED>>());

        var result = Project<KindSrc<EA>, KindDst<ED>>(config, new() { Kind = EA.X }, new() { Kind = (EA)3 });

        result[0].Kind.Should().Be(ED.X);
        Enum.IsDefined(result[1].Kind).Should().BeFalse();
    }

    [Fact]
    public void Enum_MissingName_GivesNullOrTheUndefinedMarker_ForThatValueOnly()
    {
        var plain = ConfigurationFor(p => p.Add<KindSrc<EA>, KindDst<EMissing>>());
        var nullable = ConfigurationFor(p => p.Add<KindSrc<EA>, KindDst<EMissing?>>());

        var plainKinds = Project<KindSrc<EA>, KindDst<EMissing>>(plain, new() { Kind = EA.X }, new() { Kind = EA.Y })
            .Select(r => r.Kind).ToList();
        var nullableKinds = Project<KindSrc<EA>, KindDst<EMissing?>>(nullable, new() { Kind = EA.X }, new() { Kind = EA.Y })
            .Select(r => r.Kind).ToList();

        plainKinds[0].Should().Be(EMissing.X);
        Enum.IsDefined(plainKinds[1]).Should().BeFalse();
        nullableKinds.Should().Equal(EMissing.X, null);
    }

    [Fact]
    public void Enum_Flags_DifferentValues_FallsBackToTheNumericCast()
    {
        var config = ConfigurationFor(p => p.Add<KindSrc<FA>, KindDst<FB>>());

        // FA.Read is 1, which FB numbers as Write: the by-name chain cannot express [Flags]; the cast is 1.2.0's result
        Project<KindSrc<FA>, KindDst<FB>>(config, new() { Kind = FA.Read }, new() { Kind = FA.Read | FA.Write })
            .Select(r => r.Kind).Should().Equal(FB.Write, FB.Read | FB.Write);
    }

    [Fact]
    public void Enum_Nullable_NullGivesNull()
    {
        var config = ConfigurationFor(p => p.Add<KindSrc<EA?>, KindDst<EB?>>());

        Project<KindSrc<EA?>, KindDst<EB?>>(config, new() { Kind = null }, new() { Kind = EA.X })
            .Select(r => r.Kind).Should().Equal(null, EB.X);
    }

    [Fact]
    public void Enum_NullIntoNonNullable_ThrowsOnExecution()
    {
        var config = ConfigurationFor(p => p.Add<KindSrc<EA?>, KindDst<EB>>());

        var act = () => Project<KindSrc<EA?>, KindDst<EB>>(config, new KindSrc<EA?> { Kind = null });

        act.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void Enum_UndefinedValue_IsNeverARealMember()
    {
        var nonNullable = ConfigurationFor(p => p.Add<KindSrc<EA>, KindDst<EB>>());
        var nullable = ConfigurationFor(p => p.Add<KindSrc<EA>, KindDst<EB?>>());

        var value = Project<KindSrc<EA>, KindDst<EB>>(nonNullable, new KindSrc<EA> { Kind = (EA)99 }).Single().Kind;
        var nullableValue = Project<KindSrc<EA>, KindDst<EB?>>(nullable, new KindSrc<EA> { Kind = (EA)99 }).Single().Kind;

        Enum.IsDefined(value).Should().BeFalse();
        nullableValue.Should().BeNull();
    }

    public enum Aliased { One = 1, Uno = 1, Two = 2 }
    public enum AliasedTarget { One = 10, Uno = 10, Two = 20 }

    [Fact]
    public void Enum_AliasedSourceValue_MatchesMap()
    {
        var config = ConfigurationFor(p => p.Add<KindSrc<Aliased>, KindDst<AliasedTarget>>());
        var mapper = config.CreateMapper();
        var sources = new[] { new KindSrc<Aliased> { Kind = Aliased.One }, new KindSrc<Aliased> { Kind = Aliased.Two } };

        var projected = Project<KindSrc<Aliased>, KindDst<AliasedTarget>>(config, sources).Select(r => r.Kind);
        var mapped = sources.Select(s => mapper.Map<KindSrc<Aliased>, KindDst<AliasedTarget>>(s).Kind);

        projected.Should().Equal(mapped);
    }

    // ── Refusals: no matched member is silently dropped ──────────────────────

    public class ItemCls { public string Sku { get; set; } = ""; }
    public class ItemsDto { public int Id { get; set; } public List<ItemCls> Items { get; set; } = []; }

    [Fact]
    public void Throws_For_MissingElementMap()
    {
        var config = ConfigurationFor(p => p.Add<Order, ItemsDto>());

        var act = () => config.GetProjection<Order, ItemsDto>();

        act.Should().Throw<DeltaMapperException>().WithMessage("*'Items'*Item*ItemCls*not registered*");
    }

    [Fact]
    public void Throws_For_MissingNestedMap()
    {
        var config = ConfigurationFor(p => p.Add<Order, NestedRec>());

        var act = () => config.GetProjection<Order, NestedRec>();

        act.Should().Throw<DeltaMapperException>().WithMessage("*'Customer'*not registered*");
    }

    public class BornSrc { public string Born { get; set; } = ""; }
    public class BornDst { public DateTime Born { get; set; } }

    [Fact]
    public void Throws_For_TypeConverterPair()
    {
        var config = ConfigurationFor(p => p.Add<BornSrc, BornDst>(),
            cfg => cfg.CreateTypeConverter<string, DateTime>(s => DateTime.Parse(s, CultureInfo.InvariantCulture)));

        var act = () => config.GetProjection<BornSrc, BornDst>();

        act.Should().Throw<DeltaMapperException>().WithMessage("*'Born'*type converter*");
    }

    [Fact]
    public void Throws_For_IncompatibleTypes()
    {
        var config = ConfigurationFor(p => p.Add<StatusSource, StatusDest>());

        var act = () => config.GetProjection<StatusSource, StatusDest>();

        act.Should().Throw<DeltaMapperException>().WithMessage("*'Status'*no conversion*");
    }

    public class ScoresSrc { public Dictionary<string, int> Scores { get; set; } = new(); }
    public class ScoresDst { public Dictionary<string, long> Scores { get; set; } = new(); }

    [Fact]
    public void Throws_For_DictionaryConversion()
    {
        var config = ConfigurationFor(p => p.Add<ScoresSrc, ScoresDst>());

        var act = () => config.GetProjection<ScoresSrc, ScoresDst>();

        act.Should().Throw<DeltaMapperException>().WithMessage("*'Scores'*dictionary*");
    }

    public class Node { public int Id { get; set; } public List<Node> Children { get; set; } = []; }
    public class NodeDto { public int Id { get; set; } public List<NodeDto> Children { get; set; } = []; }

    [Fact]
    public void SelfReferentialMember_IsSkipped()
    {
        var config = ConfigurationFor(p => p.Add<Node, NodeDto>());

        var result = Project<Node, NodeDto>(config, new Node { Id = 1, Children = [new Node { Id = 2 }] }).Single();

        result.Id.Should().Be(1);
        result.Children.Should().BeEmpty();
    }

    [Fact]
    public void Throws_For_Hooks_And_Condition()
    {
        var before = ConfigurationFor(p => p.Add<Order, OrderDto>().BeforeMap((_, _) => { }));
        var condition = ConfigurationFor(p => p.Add<Order, OrderDto>().ForMember(d => d.Note, o => o.Condition(s => s.Id > 0)));

        ((Action)(() => before.GetProjection<Order, OrderDto>())).Should().Throw<DeltaMapperException>().WithMessage("*BeforeMap*");
        ((Action)(() => condition.GetProjection<Order, OrderDto>())).Should().Throw<DeltaMapperException>().WithMessage("*Condition*");
    }

    // ── Init-only types with a parameterless constructor ─────────────────────

    public class InitOrder { public int Id { get; set; } public string Name { get; set; } = ""; public decimal Total { get; set; } }

    public class InitBothCtors
    {
        public InitBothCtors() { }
        public InitBothCtors(int id, string name) { Id = id; Name = name; }
        public int Id { get; init; }
        public string Name { get; init; } = "";
        public decimal Total { get; init; }
    }

    [Fact]
    public void InitOnlyType_WithParameterlessConstructor_ProjectsAsMemberInitializer()
    {
        var config = ConfigurationFor(p => p.Add<InitOrder, InitBothCtors>());

        var body = config.GetProjection<InitOrder, InitBothCtors>().Body;

        body.Should().BeAssignableTo<MemberInitExpression>()
            .Which.NewExpression.Arguments.Should().BeEmpty("1.2.0 projected new Dto { ... }, which LINQ providers compose on");
        Project<InitOrder, InitBothCtors>(config, new InitOrder { Id = 3, Name = "n", Total = 2m }).Single()
            .Should().BeEquivalentTo(new { Id = 3, Name = "n", Total = 2m });
    }

    // ── [Flags] enum into a superset with the same values ─────────────────────

    [Flags] public enum FSub { Read = 1, Write = 2 }
    public class FlagsSubSrc { public FSub Perm { get; set; } }
    public class FlagsSupDst { public FA Perm { get; set; } }

    [Fact]
    public void Enum_Flags_DestinationSupersetWithSameValues_Projects()
    {
        var config = ConfigurationFor(p => p.Add<FlagsSubSrc, FlagsSupDst>());

        Project<FlagsSubSrc, FlagsSupDst>(config, new FlagsSubSrc { Perm = FSub.Read | FSub.Write }).Single().Perm
            .Should().Be(FA.Read | FA.Write);
    }

    // ── Ignored struct constructor parameter declared `= default` ────────────

    public class TagSrc { public int Id { get; set; } }
    public record TaggedRec(int Id, Guid Tag = default, DateTime When = default);

    [Fact]
    public void IgnoredStructParameter_DeclaredDefault_ProjectsTheDefault()
    {
        var config = ConfigurationFor(p => p.Add<TagSrc, TaggedRec>()
            .ForMember(d => d.Tag, o => o.Ignore())
            .ForMember(d => d.When, o => o.Ignore()));

        Project<TagSrc, TaggedRec>(config, new TagSrc { Id = 4 }).Single().Should().Be(new TaggedRec(4));
        config.CreateMapper().Map<TagSrc, TaggedRec>(new TagSrc { Id = 4 }).Should().Be(new TaggedRec(4));
    }

    // ── Numeric and enum pairs Map does not convert are cast, as in 1.2.0 ─────

    public class WideSrc { public long Big { get; set; } = 5; }
    public class NarrowDst { public int Big { get; set; } }

    [Fact]
    public void NarrowingPair_ProjectsWithTheCast_ThatAMapFromCastGives()
    {
        var plain = ConfigurationFor(p => p.Add<WideSrc, NarrowDst>());
        var cast = ConfigurationFor(p => p.Add<WideSrc, NarrowDst>().ForMember(d => d.Big, o => o.MapFrom(s => (int)s.Big)));

        Project<WideSrc, NarrowDst>(plain, new WideSrc()).Single().Big.Should().Be(5);
        Project<WideSrc, NarrowDst>(cast, new WideSrc()).Single().Big.Should().Be(5);
    }

    public enum Level { Low = 1, High = 2 }
    public class LevelSrc { public Level Level { get; set; } = Level.High; public int Code { get; set; } = 1; }
    public class LevelDst { public int Level { get; set; } public Level Code { get; set; } }
    public class MoneySrc { public decimal Price { get; set; } = 2.5m; public long? Count { get; set; } = 7; }
    public class MoneyDst { public double Price { get; set; } public int? Count { get; set; } }

    [Fact]
    public void EnumAndNumericPairs_AreCast_NullableSidesIncluded()
    {
        var levels = ConfigurationFor(p => p.Add<LevelSrc, LevelDst>());
        var money = ConfigurationFor(p => p.Add<MoneySrc, MoneyDst>());

        var level = Project<LevelSrc, LevelDst>(levels, new LevelSrc()).Single();
        var price = Project<MoneySrc, MoneyDst>(money, new MoneySrc()).Single();

        (level.Level, level.Code).Should().Be((2, Level.Low));
        (price.Price, price.Count).Should().Be((2.5d, 7));
    }

    public class AgeHolder { public int Age { get; set; } = 41; }
    public class AgeSrc { public AgeHolder Person { get; set; } = new(); }
    public class AgeDst { public long PersonAge { get; set; } }

    [Fact]
    public void FlattenedPair_Map_DoesNotConvert_IsCast()
    {
        var config = ConfigurationFor(p => p.Add<AgeSrc, AgeDst>());

        Project<AgeSrc, AgeDst>(config, new AgeSrc()).Single().PersonAge.Should().Be(41);
    }

    public record NarrowRec(short Big);

    [Fact]
    public void NarrowingPair_OnAConstructorParameter_IsCast()
    {
        var config = ConfigurationFor(p => p.Add<WideSrc, NarrowRec>());

        Project<WideSrc, NarrowRec>(config, new WideSrc()).Single().Big.Should().Be(5);
    }

    public class TextSrc { public bool Flag { get; set; } }
    public class TextDst { public decimal Flag { get; set; } }

    [Fact]
    public void PairsWithNoConversion_AreStillRefused()
    {
        var config = ConfigurationFor(p => p.Add<TextSrc, TextDst>());

        var act = () => config.GetProjection<TextSrc, TextDst>();

        act.Should().Throw<DeltaMapperException>().WithMessage("*'Flag'*no conversion*Boolean*Decimal*");
    }

    // 1.2.0 cast these pairs, so ProjectTo keeps the cast and Map and ProjectTo can differ on them.
    public class PrimitiveSrc
    {
        public bool Flag { get; set; } = true;
        public char Letter { get; set; } = 'A';
        public nint Handle { get; set; } = 7;
        public int Count { get; set; } = 66;
    }

    public class PrimitiveDst
    {
        public int Flag { get; set; }
        public int Letter { get; set; }
        public int Handle { get; set; }
        public nint Count { get; set; }
    }

    public class CodeDst { public char Count { get; set; } }

    [Fact]
    public void BoolCharAndNativeIntMembers_AreCast_AsIn120()
    {
        var config = ConfigurationFor(p => p.Add<PrimitiveSrc, PrimitiveDst>());

        var projected = Project<PrimitiveSrc, PrimitiveDst>(config, new PrimitiveSrc()).Single();

        (projected.Flag, projected.Letter, projected.Handle, projected.Count).Should().Be((1, 65, 7, (nint)66));
    }

    [Fact]
    public void IntIntoChar_IsCast_AsIn120()
    {
        var config = ConfigurationFor(p => p.Add<PrimitiveSrc, CodeDst>());

        Project<PrimitiveSrc, CodeDst>(config, new PrimitiveSrc()).Single().Count.Should().Be('B');
    }

    // ── A struct pair with a registered map projects as nested ───────────────

    public struct Price { public int Amount { get; set; } }
    public struct PriceDto { public int Amount { get; set; } }
    public class PricedSrc { public Price Price { get; set; } }
    public class PricedDst { public PriceDto Price { get; set; } }

    [Fact]
    public void StructPair_WithARegisteredMap_ProjectsAsNested()
    {
        var config = ConfigurationFor(p =>
        {
            p.Add<Price, PriceDto>();
            p.Add<PricedSrc, PricedDst>();
        });

        Project<PricedSrc, PricedDst>(config, new PricedSrc { Price = new Price { Amount = 5 } })
            .Single().Price.Amount.Should().Be(5);
    }

    public class PriceView { public int Amount { get; set; } }
    public class PricedViewDst { public PriceView Price { get; set; } = new(); }

    [Fact]
    public void StructSource_ToAClassDestination_WithARegisteredMap_ProjectsAsNestedWithoutANullGuard()
    {
        var config = ConfigurationFor(p =>
        {
            p.Add<Price, PriceView>();
            p.Add<PricedSrc, PricedViewDst>();
        });

        var projection = config.GetProjection<PricedSrc, PricedViewDst>();

        projection.Compile()(new PricedSrc { Price = new Price { Amount = 5 } }).Price.Amount.Should().Be(5);
        var outerInit = projection.Body.Should().BeAssignableTo<MemberInitExpression>().Subject;
        var priceBinding = outerInit.Bindings.Should().ContainSingle().Subject;
        var priceAssignment = priceBinding.Should().BeAssignableTo<MemberAssignment>().Subject;
        priceAssignment.Expression.Should().BeAssignableTo<MemberInitExpression>();
        Contains<ConditionalExpression>(projection.Body).Should().BeFalse();
    }

    [Fact]
    public void StructPair_WithoutARegisteredMap_IsRefused()
    {
        var config = ConfigurationFor(p => p.Add<PricedSrc, PricedDst>());

        var act = () => config.GetProjection<PricedSrc, PricedDst>();

        act.Should().Throw<DeltaMapperException>().WithMessage("*'Price'*no conversion*");
    }

    // ── Pairs only a cast converts (operators, downcasts) project with the cast, as in 1.2.0 ──

    public class Celsius { public double Degrees { get; set; } public static explicit operator Fahrenheit(Celsius c) => new() { Degrees = c.Degrees * 9 / 5 + 32 }; }
    public class ImplicitCelsius { public double Degrees { get; set; } public static implicit operator Fahrenheit(ImplicitCelsius c) => new() { Degrees = c.Degrees * 9 / 5 + 32 }; }
    public class Fahrenheit { public double Degrees { get; set; } }

    public struct ExplicitCents { public long Value { get; set; } public static explicit operator Euros(ExplicitCents c) => new() { Value = c.Value / 100m }; public static explicit operator int(ExplicitCents c) => (int)c.Value; }
    public struct ImplicitCents { public long Value { get; set; } public static implicit operator Euros(ImplicitCents c) => new() { Value = c.Value / 100m }; public static implicit operator int(ImplicitCents c) => (int)c.Value; }
    public struct Euros { public decimal Value { get; set; } }

    public class ReadingSrc { public Celsius Temperature { get; set; } = new() { Degrees = 100 }; }
    public class ImplicitReadingSrc { public ImplicitCelsius Temperature { get; set; } = new() { Degrees = 100 }; }
    public class ReadingDst { public Fahrenheit? Temperature { get; set; } }

    public class PriceExplicitSrc { public ExplicitCents Amount { get; set; } = new() { Value = 250 }; }
    public class PriceImplicitSrc { public ImplicitCents Amount { get; set; } = new() { Value = 250 }; }
    public class EurosDst { public Euros Amount { get; set; } }
    public class WholeDst { public int Amount { get; set; } }
    public class LongDst { public long Amount { get; set; } }

    [Fact]
    public void ExplicitOperator_ClassToClass_ProjectsTheOperatorResult()
    {
        var config = ConfigurationFor(p => p.Add<ReadingSrc, ReadingDst>());

        Project<ReadingSrc, ReadingDst>(config, new ReadingSrc()).Single().Temperature!.Degrees.Should().Be(212);
    }

    [Fact]
    public void ImplicitOperator_ClassToClass_ProjectsTheOperatorResult()
    {
        var config = ConfigurationFor(p => p.Add<ImplicitReadingSrc, ReadingDst>());

        Project<ImplicitReadingSrc, ReadingDst>(config, new ImplicitReadingSrc()).Single().Temperature!.Degrees.Should().Be(212);
    }

    [Fact]
    public void ExplicitOperator_StructToStruct_ProjectsTheOperatorResult()
    {
        var config = ConfigurationFor(p => p.Add<PriceExplicitSrc, EurosDst>());

        Project<PriceExplicitSrc, EurosDst>(config, new PriceExplicitSrc()).Single().Amount.Value.Should().Be(2.5m);
    }

    [Fact]
    public void ImplicitOperator_StructToStruct_ProjectsTheOperatorResult()
    {
        var config = ConfigurationFor(p => p.Add<PriceImplicitSrc, EurosDst>());

        Project<PriceImplicitSrc, EurosDst>(config, new PriceImplicitSrc()).Single().Amount.Value.Should().Be(2.5m);
    }

    [Fact]
    public void ExplicitOperator_StructToPrimitive_ProjectsTheOperatorResult()
    {
        var config = ConfigurationFor(p => p.Add<PriceExplicitSrc, WholeDst>());

        Project<PriceExplicitSrc, WholeDst>(config, new PriceExplicitSrc()).Single().Amount.Should().Be(250);
    }

    [Fact]
    public void ImplicitOperator_StructToPrimitive_ProjectsTheOperatorResult()
    {
        var config = ConfigurationFor(p => p.Add<PriceImplicitSrc, WholeDst>());

        Project<PriceImplicitSrc, WholeDst>(config, new PriceImplicitSrc()).Single().Amount.Should().Be(250);
    }

    [Fact]
    public void OperatorToAnotherNumericType_IsStillRefused()
    {
        var config = ConfigurationFor(p => p.Add<PriceImplicitSrc, LongDst>());

        var act = () => config.GetProjection<PriceImplicitSrc, LongDst>();

        act.Should().Throw<DeltaMapperException>().WithMessage("*'Amount'*no conversion*");
    }

    public class ReadingFromSrc { public Celsius Raw { get; set; } = new() { Degrees = 100 }; }

    [Fact]
    public void MapFrom_ReturningAnOperatorClass_ProjectsTheOperatorResult()
    {
        var config = ConfigurationFor(p => p.Add<ReadingFromSrc, ReadingDst>()
            .ForMember(d => d.Temperature, o => o.MapFrom(s => s.Raw)));

        Project<ReadingFromSrc, ReadingDst>(config, new ReadingFromSrc()).Single().Temperature!.Degrees.Should().Be(212);
    }

    public class CentsHolder { public ExplicitCents Amount { get; set; } = new() { Value = 250 }; }
    public class FlatCentsSrc { public CentsHolder Price { get; set; } = new(); }
    public class FlatCentsDst { public int PriceAmount { get; set; } }

    [Fact]
    public void FlattenedLeaf_WithAnOperator_ProjectsTheOperatorResult()
    {
        var config = ConfigurationFor(p => p.Add<FlatCentsSrc, FlatCentsDst>());

        Project<FlatCentsSrc, FlatCentsDst>(config, new FlatCentsSrc()).Single().PriceAmount.Should().Be(250);
    }

    public class CelsiusRegisteredDst { public Fahrenheit Temperature { get; set; } = new(); }

    [Fact]
    public void RegisteredMap_WinsOverAnOperator()
    {
        var config = ConfigurationFor(p =>
        {
            p.Add<Celsius, Fahrenheit>().ForMember(d => d.Degrees, o => o.MapFrom(s => -1.0));
            p.Add<ReadingSrc, CelsiusRegisteredDst>();
        });

        Project<ReadingSrc, CelsiusRegisteredDst>(config, new ReadingSrc()).Single().Temperature.Degrees.Should().Be(-1);
    }

    public interface IPet { string Name { get; } }
    public class Pet : IPet { public string Name { get; set; } = ""; }
    public class Dog : Pet { }
    public class PetSrc { public Pet Companion { get; set; } = new Dog { Name = "Rex" }; }
    public class ObjectSrc { public object Companion { get; set; } = new Dog { Name = "Rex" }; }
    public class InterfaceSrc { public IPet Companion { get; set; } = new Dog { Name = "Rex" }; }
    public class DogDst { public Dog? Companion { get; set; } }

    [Fact]
    public void Downcast_BaseClassToDerived_ProjectsTheSameInstance()
    {
        var config = ConfigurationFor(p => p.Add<PetSrc, DogDst>());
        var source = new PetSrc();

        Project<PetSrc, DogDst>(config, source).Single().Companion.Should().BeSameAs(source.Companion);
    }

    [Fact]
    public void Downcast_ObjectToConcrete_ProjectsTheSameInstance()
    {
        var config = ConfigurationFor(p => p.Add<ObjectSrc, DogDst>());
        var source = new ObjectSrc();

        Project<ObjectSrc, DogDst>(config, source).Single().Companion.Should().BeSameAs(source.Companion);
    }

    [Fact]
    public void Downcast_InterfaceToConcrete_ProjectsTheSameInstance()
    {
        var config = ConfigurationFor(p => p.Add<InterfaceSrc, DogDst>());
        var source = new InterfaceSrc();

        Project<InterfaceSrc, DogDst>(config, source).Single().Companion.Should().BeSameAs(source.Companion);
    }

    [Fact]
    public void Downcast_OfAnInstanceThatIsOnlyTheBase_ThrowsInvalidCastWhenEnumerated()
    {
        var config = ConfigurationFor(p => p.Add<PetSrc, DogDst>());
        var projection = config.GetProjection<PetSrc, DogDst>();

        var act = () => new[] { new PetSrc { Companion = new Pet { Name = "Tom" } } }.AsQueryable().Select(projection).ToList();

        act.Should().Throw<InvalidCastException>();
    }

    public class ReadingsSrc { public List<Celsius> Temperature { get; set; } = []; }
    public class ReadingsDst { public List<Fahrenheit> Temperature { get; set; } = []; }

    [Fact]
    public void CollectionElement_WithAnOperatorButNoMap_IsStillRefused()
    {
        var config = ConfigurationFor(p => p.Add<ReadingsSrc, ReadingsDst>());

        var act = () => config.GetProjection<ReadingsSrc, ReadingsDst>();

        act.Should().Throw<DeltaMapperException>().WithMessage("*'Temperature'*Celsius*Fahrenheit*not registered*");
    }

    public record ReadingRec(Fahrenheit? Temperature);
    public record WholeRec(int Amount);

    [Fact]
    public void ConstructorParameters_WithAnOperator_ProjectTheOperatorResult()
    {
        var classes = ConfigurationFor(p => p.Add<ReadingSrc, ReadingRec>());
        var structs = ConfigurationFor(p => p.Add<PriceExplicitSrc, WholeRec>());

        Project<ReadingSrc, ReadingRec>(classes, new ReadingSrc()).Single().Temperature!.Degrees.Should().Be(212);
        Project<PriceExplicitSrc, WholeRec>(structs, new PriceExplicitSrc()).Single().Amount.Should().Be(250);
    }

    // ── A member a type converter covers projects as it would without the converter ──

    public class ShelfSrc { public List<Item> Items { get; set; } = []; public Customer Owner { get; set; } = new(); }
    public class ShelfDst { public List<ItemDto> Items { get; set; } = []; public CustomerRec Owner { get; set; } = new("");  }
    public record ItemDto(string Sku);

    [Fact]
    public void ConverterMember_ProjectsAsCollectionAndNested_ButMapRunsTheConverter()
    {
        var config = ConfigurationFor(
            p =>
            {
                p.Add<Item, ItemDto>();
                p.Add<Customer, CustomerRec>();
                p.Add<ShelfSrc, ShelfDst>();
            },
            cfg =>
            {
                cfg.CreateTypeConverter<List<Item>, List<ItemDto>>(items => [new ItemDto("converted")]);
                cfg.CreateTypeConverter<Customer, CustomerRec>(c => new CustomerRec("converted"));
            });
        var shelf = new ShelfSrc { Items = [new Item { Sku = "a" }], Owner = new Customer { Name = "Ann" } };

        var projected = Project<ShelfSrc, ShelfDst>(config, shelf).Single();
        var mapped = config.CreateMapper().Map<ShelfSrc, ShelfDst>(shelf);

        projected.Items.Should().Equal(new ItemDto("a"));
        projected.Owner.Should().Be(new CustomerRec("Ann"));
        mapped.Items.Should().Equal(new ItemDto("converted"));
        mapped.Owner.Should().Be(new CustomerRec("converted"));
    }

    [Fact]
    public void ConverterMember_WithNoConversionOtherwise_IsRefused_NamingTheConverter()
    {
        var config = ConfigurationFor(p => p.Add<TextSrc, TextDst>(),
            cfg => cfg.CreateTypeConverter<bool, decimal>(b => b ? 1m : 0m));

        var act = () => config.GetProjection<TextSrc, TextDst>();

        act.Should().Throw<DeltaMapperException>().WithMessage("*'Flag'*type converter*");
    }

    [Fact]
    public void ConverterMember_OnANumericPair_IsCast()
    {
        var config = ConfigurationFor(p => p.Add<WideSrc, NarrowDst>(),
            cfg => cfg.CreateTypeConverter<long, int>(l => -1));

        Project<WideSrc, NarrowDst>(config, new WideSrc()).Single().Big.Should().Be(5);
    }

    [Fact]
    public void ConverterMember_OnABoolPair_IsCast()
    {
        var config = ConfigurationFor(p => p.Add<PrimitiveSrc, PrimitiveDst>(),
            cfg => cfg.CreateTypeConverter<bool, int>(b => -1));

        Project<PrimitiveSrc, PrimitiveDst>(config, new PrimitiveSrc()).Single().Flag.Should().Be(1);
    }

    [Fact]
    public void ConverterMember_OnAnOperatorPair_ProjectsTheOperatorResult()
    {
        var config = ConfigurationFor(p => p.Add<PriceExplicitSrc, WholeDst>(),
            cfg => cfg.CreateTypeConverter<ExplicitCents, int>(c => -1));

        Project<PriceExplicitSrc, WholeDst>(config, new PriceExplicitSrc()).Single().Amount.Should().Be(250);
    }

    // ── A null nullable own or included leaf into a non-nullable value type gives default ──

    public class RankWide { public long Rank { get; set; } }
    public class TotalNarrow { public int Total { get; set; } }
    public class TotalSrc { public long? Total { get; set; } }
    public class LevelCodeSrc { public Level? Level { get; set; } public int? Code { get; set; } }
    public class LevelSameDst { public Level Level { get; set; } }
    public class OptionalCountBody { public int? Count { get; set; } }
    public class OptionalCountHolder { public OptionalCountBody Body { get; set; } = new(); }
    public class CountWide { public long Count { get; set; } }
    public class DeepScore { public int? Score { get; set; } }
    public class DeepBody { public DeepScore Deep { get; set; } = new(); }
    public class DeepHolder { public DeepBody Body { get; set; } = new(); }
    public class DeepScoreDst { public int DeepScore { get; set; } }
    public class DeepScoreWideDst { public long DeepScore { get; set; } }

    [Fact]
    public void NullableWidening_NullGivesDefault_AndAValueIsKept()
    {
        var config = ConfigurationFor(p => p.Add<Order, RankWide>());

        Project<Order, RankWide>(config, new Order { Rank = null }, new Order { Rank = 5 })
            .Select(r => r.Rank).Should().Equal(0L, 5L);
    }

    [Fact]
    public void NullableNarrowing_NullGivesDefault_AndAValueIsCast()
    {
        var config = ConfigurationFor(p => p.Add<TotalSrc, TotalNarrow>());

        Project<TotalSrc, TotalNarrow>(config, new TotalSrc { Total = null }, new TotalSrc { Total = 9 })
            .Select(r => r.Total).Should().Equal(0, 9);
    }

    [Fact]
    public void NullableEnumAndNumericCasts_NullGiveDefault_AndAValueIsCast()
    {
        var config = ConfigurationFor(p => p.Add<LevelCodeSrc, LevelDst>());

        var rows = Project<LevelCodeSrc, LevelDst>(config,
            new LevelCodeSrc { Level = null, Code = null }, new LevelCodeSrc { Level = Level.High, Code = 2 });

        rows.Select(r => (r.Level, r.Code)).Should().Equal((0, default(Level)), (2, Level.High));
    }

    [Fact]
    public void NullableEnum_IntoTheSameEnum_NullStillFails()
    {
        var config = ConfigurationFor(p => p.Add<LevelCodeSrc, LevelSameDst>());

        var act = () => Project<LevelCodeSrc, LevelSameDst>(config, new LevelCodeSrc { Level = null });

        act.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void IncludedMember_NullableWidening_NullGivesDefault()
    {
        var config = ConfigurationFor(p => p.Add<OptionalCountHolder, CountWide>().IncludeMembers(s => s.Body));

        Project<OptionalCountHolder, CountWide>(config, new OptionalCountHolder()).Single().Count.Should().Be(0);
    }

    public class NullableCountHolder { public OptionalCountBody? Body { get; set; } }

    [Fact]
    public void IncludedMember_ThatIsNull_NullableWidening_FailsInMemory()
    {
        var config = ConfigurationFor(p => p.Add<NullableCountHolder, CountWide>().IncludeMembers(s => s.Body!));

        var act = () => Project<NullableCountHolder, CountWide>(config, new NullableCountHolder { Body = null });

        act.Should().Throw<NullReferenceException>();
    }

    [Fact]
    public void FlattenedThroughAnIncludedMember_NullLeaf_StillFails()
    {
        var config = ConfigurationFor(p => p.Add<DeepHolder, DeepScoreDst>().IncludeMembers(s => s.Body));

        var act = () => Project<DeepHolder, DeepScoreDst>(config, new DeepHolder());

        act.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void FlattenedThroughAnIncludedMember_NullLeafIntoAWiderType_StillFails()
    {
        var config = ConfigurationFor(p => p.Add<DeepHolder, DeepScoreWideDst>().IncludeMembers(s => s.Body));

        var act = () => Project<DeepHolder, DeepScoreWideDst>(config, new DeepHolder());

        act.Should().Throw<InvalidOperationException>();
    }

    public class CastOnlySrc { public bool? Flag { get; set; } public char? Grade { get; set; } public nint? Handle { get; set; } }
    public class CastOnlyDst { public int Flag { get; set; } public int Grade { get; set; } public int Handle { get; set; } }

    [Fact]
    public void NullableBoolCharAndNint_IntoInt_NullGivesDefault_AndAValueIsCast()
    {
        var config = ConfigurationFor(p => p.Add<CastOnlySrc, CastOnlyDst>());

        var rows = Project<CastOnlySrc, CastOnlyDst>(config,
            new CastOnlySrc(), new CastOnlySrc { Flag = true, Grade = 'A', Handle = 7 });

        rows.Select(r => (r.Flag, r.Grade, r.Handle)).Should().Equal((0, 0, 0), (1, 65, 7));
    }

    public struct Shifted
    {
        public int Value { get; set; }
        public static explicit operator int(Shifted s) => s.Value + 100;
    }

    public class ShiftedSrc { public Shifted? Amount { get; set; } }

    [Fact]
    public void NullableStructWithAnOperator_NullGivesDefault_NotTheOperatorOfDefault()
    {
        var config = ConfigurationFor(p => p.Add<ShiftedSrc, WholeDst>());

        Project<ShiftedSrc, WholeDst>(config, new ShiftedSrc(), new ShiftedSrc { Amount = new Shifted { Value = 5 } })
            .Select(r => r.Amount).Should().Equal(0, 105);
    }

    public class FlagBody { public bool? Flag { get; set; } }
    public class FlagHolder { public FlagBody Body { get; set; } = new(); }
    public class BodyFlagDst { public int BodyFlag { get; set; } }

    [Fact]
    public void FlattenedNullableBool_NullLeafIntoInt_StillFails()
    {
        var config = ConfigurationFor(p => p.Add<FlagHolder, BodyFlagDst>());

        var act = () => Project<FlagHolder, BodyFlagDst>(config, new FlagHolder());

        act.Should().Throw<InvalidOperationException>();
    }

    public class ViewedPriceSrc { public PriceView? Price { get; set; } }

    [Fact]
    public void NullClassIntoStruct_Fails()
    {
        var config = ConfigurationFor(p =>
        {
            p.Add<PriceView, PriceDto>();
            p.Add<ViewedPriceSrc, PricedDst>();
        });

        var act = () => Project<ViewedPriceSrc, PricedDst>(config, new ViewedPriceSrc { Price = null });

        act.Should().Throw<NullReferenceException>();
    }
}
