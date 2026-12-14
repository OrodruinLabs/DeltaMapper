using System.Reflection;
using FluentAssertions;
using Xunit;
using static DeltaMapper.UnitTests.TestMappers;

namespace DeltaMapper.UnitTests;

/// <summary>Pins the results of a constructor-built map that any change to how it is compiled keeps.</summary>
public class ConstructorPathCharacterizationTests
{
    private static readonly InvalidOperationException Thrown = new("thrown on purpose");

    private static int ThrowThrown() => throw Thrown;

    public class Named { public string Name { get; set; } = ""; }

    // ── An exception thrown by the destination ───────────────────────────────

    public record ThrowingRecord
    {
        public ThrowingRecord(string name) => throw Thrown;
        public string Name { get; init; } = "";
    }

    [Fact]
    public void Map_ConstructorThrows_ThrowsTargetInvocationExceptionAroundTheSameInstance()
    {
        var mapper = MapperFor(p => p.Add<Named, ThrowingRecord>());

        var act = () => mapper.Map<Named, ThrowingRecord>(new Named { Name = "a" });

        act.Should().Throw<TargetInvocationException>().Which.InnerException.Should().BeSameAs(Thrown);
    }

    public class ThrowingSetter(int id)
    {
        public int Id { get; } = id;
        public string Name { get => ""; init => throw Thrown; }
    }

    public class IdentifiedName { public int Id { get; set; } public string Name { get; set; } = ""; }

    [Fact]
    public void Map_InitSetterThrows_ThrowsTargetInvocationExceptionAroundTheSameInstance()
    {
        var mapper = MapperFor(p => p.Add<IdentifiedName, ThrowingSetter>());

        var act = () => mapper.Map<IdentifiedName, ThrowingSetter>(new IdentifiedName { Id = 1, Name = "a" });

        act.Should().Throw<TargetInvocationException>().Which.InnerException.Should().BeSameAs(Thrown);
    }

    // ── An exception thrown while a value is read ────────────────────────────

    public record IdRecord(int Id);

    public class IdInitDestination(string name)
    {
        public string Name { get; } = name;
        public int Id { get; init; }
    }

    [Fact]
    public void Map_ResolverThrowsForAConstructorArgument_ThrowsItUnwrapped()
    {
        var mapper = MapperFor(p => p.Add<IdentifiedName, IdRecord>()
            .ForMember(d => d.Id, o => o.MapFrom(_ => ThrowThrown())));

        var act = () => mapper.Map<IdentifiedName, IdRecord>(new IdentifiedName());

        act.Should().Throw<InvalidOperationException>().Which.Should().BeSameAs(Thrown);
    }

    [Fact]
    public void Map_ResolverThrowsForAnInitProperty_ThrowsItUnwrapped()
    {
        var mapper = MapperFor(p => p.Add<IdentifiedName, IdInitDestination>()
            .ForMember(d => d.Id, o => o.MapFrom(_ => ThrowThrown())));

        var act = () => mapper.Map<IdentifiedName, IdInitDestination>(new IdentifiedName());

        act.Should().Throw<InvalidOperationException>().Which.Should().BeSameAs(Thrown);
    }

    public class ThrowingGetterSource { public string Name => throw Thrown; }

    public record NameRecord(string Name);

    [Fact]
    public void Map_SourceGetterThrowsForAConstructorArgument_ThrowsItUnwrapped()
    {
        var mapper = MapperFor(p => p.Add<ThrowingGetterSource, NameRecord>());

        var act = () => mapper.Map<ThrowingGetterSource, NameRecord>(new ThrowingGetterSource());

        act.Should().Throw<InvalidOperationException>().Which.Should().BeSameAs(Thrown);
    }

    // ── A value whose type is not the parameter's or property's own ──────────

    public record LongRecord(long Count);

    public class CountInitDestination(string name)
    {
        public string Name { get; } = name;
        public long Count { get; init; }
    }

    public class IntInitDestination(string name)
    {
        public string Name { get; } = name;
        public int Count { get; init; }
    }

    public class NamedCount { public string Name { get; set; } = ""; public int Count { get; set; } }

    [Fact]
    public void Map_NullableNullIntoAnIntConstructorParameter_GivesZero()
    {
        var mapper = MapperFor(p => p.Add<IdentifiedName, IdRecord>()
            .ForMember(d => d.Id, o => o.MapFrom(_ => (int?)null)));

        mapper.Map<IdentifiedName, IdRecord>(new IdentifiedName { Id = 9 }).Id.Should().Be(0);
    }

    [Fact]
    public void Map_IntFromMapFromIntoALongConstructorParameter_Widens()
    {
        var mapper = MapperFor(p => p.Add<NamedCount, LongRecord>()
            .ForMember(d => d.Count, o => o.MapFrom(s => s.Count)));

        mapper.Map<NamedCount, LongRecord>(new NamedCount { Count = 5 }).Count.Should().Be(5L);
    }

    [Fact]
    public void Map_IntFromMapFromIntoALongInitProperty_Widens()
    {
        var mapper = MapperFor(p => p.Add<NamedCount, CountInitDestination>()
            .ForMember(d => d.Count, o => o.MapFrom(s => s.Count)));

        mapper.Map<NamedCount, CountInitDestination>(new NamedCount { Name = "a", Count = 5 }).Count.Should().Be(5L);
    }

    [Fact]
    public void Map_LongFromMapFromIntoAnIntInitProperty_Throws()
    {
        var mapper = MapperFor(p => p.Add<NamedCount, IntInitDestination>()
            .ForMember(d => d.Count, o => o.MapFrom(_ => 5L)));

        var act = () => mapper.Map<NamedCount, IntInitDestination>(new NamedCount { Name = "a" });

        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Map_NullableNullFromMapFromIntoAnIntInitProperty_GivesZero()
    {
        var mapper = MapperFor(p => p.Add<NamedCount, IntInitDestination>()
            .ForMember(d => d.Count, o => o.MapFrom(_ => (int?)null)));

        mapper.Map<NamedCount, IntInitDestination>(new NamedCount { Name = "a", Count = 7 }).Count.Should().Be(0);
    }

    // ── An existing destination ──────────────────────────────────────────────

    [Fact]
    public void Map_WithAnExistingRecord_ReturnsANewInstanceAndLeavesTheExistingOne()
    {
        var mapper = MapperFor(p => p.Add<Named, NameRecord>());
        var existing = new NameRecord("old");

        var mapped = mapper.Map(new Named { Name = "new" }, existing);

        mapped.Should().NotBeSameAs(existing);
        mapped.Name.Should().Be("new");
        existing.Name.Should().Be("old");
    }

    // ── Identity ─────────────────────────────────────────────────────────────

    public class NamedList { public List<Named> Items { get; set; } = []; }

    public record NameRecordList(List<NameRecord> Items);

    [Fact]
    public void Map_OneSourceListedTwice_MapsToOneRecordInstance()
    {
        var mapper = MapperFor(p => { p.Add<Named, NameRecord>(); p.Add<NamedList, NameRecordList>(); });
        var shared = new Named { Name = "shared" };

        var mapped = mapper.Map<NamedList, NameRecordList>(new NamedList { Items = [shared, shared] });

        mapped.Items[0].Should().BeSameAs(mapped.Items[1]);
    }

    // ── BeforeMap and AfterMap ───────────────────────────────────────────────

    public class SeenDestination(int id)
    {
        public int Id { get; } = id;
        public string Name { get; init; } = "unset";
    }

    [Fact]
    public void BeforeMap_OnAConstructorBuiltType_SeesTheArgumentsSetAndThePropertiesUnset()
    {
        (int Id, string Name)? seen = null;
        var mapper = MapperFor(p => p.Add<IdentifiedName, SeenDestination>()
            .BeforeMap((_, destination) => seen = (destination.Id, destination.Name)));

        mapper.Map<IdentifiedName, SeenDestination>(new IdentifiedName { Id = 4, Name = "a" });

        seen.Should().Be((4, "unset"));
    }

    [Fact]
    public void AfterMap_OnAConstructorBuiltType_SeesTheArgumentsAndThePropertiesSet()
    {
        (int Id, string Name)? seen = null;
        var mapper = MapperFor(p => p.Add<IdentifiedName, SeenDestination>()
            .AfterMap((_, destination) => seen = (destination.Id, destination.Name)));

        mapper.Map<IdentifiedName, SeenDestination>(new IdentifiedName { Id = 4, Name = "a" });

        seen.Should().Be((4, "a"));
    }

    // ── A cycle through constructor-built types ──────────────────────────────

    public class CycleA { public CycleB? B { get; set; } }
    public class CycleB { public CycleA? Back { get; set; } }
    public record CycleARecord(CycleBClass? B);
    public class CycleBClass { public CycleARecord? Back { get; set; } }

    [Fact]
    public void Map_ConstructorTypeCycleThroughAPropertyPathType_ThrowsDeltaMapperException()
    {
        var mapper = MapperFor(p => { p.Add<CycleA, CycleARecord>(); p.Add<CycleB, CycleBClass>(); });
        var a = new CycleA();
        a.B = new CycleB { Back = a };

        var act = () => mapper.Map<CycleA, CycleARecord>(a);

        act.Should().Throw<DeltaMapperException>().WithMessage("*CycleARecord*constructor*");
    }

    public class Node { public List<Node> Children { get; set; } = []; }
    public record NodeRecord(List<NodeRecord> Children);

    [Fact]
    public void Map_ConstructorTypeListingItselfInAListArgument_ThrowsDeltaMapperException()
    {
        var mapper = MapperFor(p => p.Add<Node, NodeRecord>());
        var node = new Node();
        node.Children.Add(node);

        var act = () => mapper.Map<Node, NodeRecord>(node);

        act.Should().Throw<DeltaMapperException>().WithMessage("*NodeRecord*constructor*");
    }

    public class ByRefParameter
    {
        public ByRefParameter(in int id) => Id = id;
        public int Id { get; }
    }

    [Fact]
    public void Map_InParameterConstructor_Maps()
    {
        var mapper = MapperFor(p => p.Add<IdentifiedName, ByRefParameter>());

        mapper.Map<IdentifiedName, ByRefParameter>(new IdentifiedName { Id = 3 }).Id.Should().Be(3);
    }

    // ── An abstract destination ──────────────────────────────────────────────

    public abstract class AbstractDestination
    {
        public AbstractDestination(string name) => Name = name;
        public string Name { get; }
    }

    [Fact]
    public void Create_AbstractDestinationWithAPublicConstructor_BuildsAndFailsOnlyWhenThatPairIsMapped()
    {
        var configuration = ConfigurationFor(p =>
        {
            p.Add<Named, AbstractDestination>();
            p.Add<Named, NameRecord>();
        });
        var mapper = configuration.CreateMapper();

        mapper.Map<Named, NameRecord>(new Named { Name = "z" }).Name.Should().Be("z");
        var act = () => mapper.Map<Named, AbstractDestination>(new Named { Name = "z" });
        act.Should().Throw<MemberAccessException>();
    }

    // ── A value that does not fit the parameter or property type ─────────────

    public readonly struct InitStruct
    {
        public InitStruct(int id) => Id = id;
        public int Id { get; }
        public string Name { get; init; } = "";
    }

    [Fact]
    public void Map_ReadonlyStructWithAnInitString_SetsTheConstructorArgumentAndTheInitProperty()
    {
        var mapper = MapperFor(p => p.Add<IdentifiedName, InitStruct>());

        var mapped = mapper.Map<IdentifiedName, InitStruct>(new IdentifiedName { Id = 4, Name = "n" });

        mapped.Id.Should().Be(4);
        mapped.Name.Should().Be("n");
    }

    public enum Shade { Light, Dark }

    public class ShadeInitDestination(string name)
    {
        public string Name { get; } = name;
        public Shade Shade { get; init; }
    }

    [Fact]
    public void Map_IntFromMapFromIntoAnEnumInitProperty_SetsTheEnumMember()
    {
        var mapper = MapperFor(p => p.Add<NamedCount, ShadeInitDestination>()
            .ForMember(d => d.Shade, o => o.MapFrom(s => s.Count)));

        var mapped = mapper.Map<NamedCount, ShadeInitDestination>(new NamedCount { Name = "a", Count = 1 });

        mapped.Shade.Should().Be(Shade.Dark);
    }

    public class Animal;

    public class Dog : Animal;

    public record AnimalHolder(Animal Pet);

    [Fact]
    public void Map_DerivedInstanceFromMapFromIntoABaseTypedConstructorParameter_PassesTheInstance()
    {
        var dog = new Dog();
        var mapper = MapperFor(p => p.Add<Named, AnimalHolder>()
            .ForMember(d => d.Pet, o => o.MapFrom(_ => dog)));

        mapper.Map<Named, AnimalHolder>(new Named()).Pet.Should().BeSameAs(dog);
    }

    // ── A nested object or a list written into an init-only member ───────────

    public class Leaf { public int Value { get; set; } }

    public class LeafCopy { public int Value { get; set; } }

    public class Tree
    {
        public string Name { get; set; } = "";
        public Leaf? Inner { get; set; }
        public List<Leaf> Items { get; set; } = [];
    }

    public record TreeCopy(string Name)
    {
        public LeafCopy? Inner { get; init; }
        public List<LeafCopy> Items { get; init; } = [];
    }

    private static IMapper TreeMapper() => MapperFor(p =>
    {
        p.Add<Leaf, LeafCopy>();
        p.Add<Tree, TreeCopy>();
    });

    [Fact]
    public void Map_NestedObjectAndListIntoInitOnlyRecordMembers_MapsEachThroughItsChildMap()
    {
        var tree = new Tree
        {
            Name = "t",
            Inner = new Leaf { Value = 1 },
            Items = [new Leaf { Value = 2 }, new Leaf { Value = 3 }],
        };

        var mapped = TreeMapper().Map<Tree, TreeCopy>(tree);

        mapped.Inner!.Value.Should().Be(1);
        mapped.Items.Select(i => i.Value).Should().Equal(2, 3);
    }

    [Fact]
    public void Map_NullNestedObjectIntoAnInitOnlyRecordMember_LeavesItNull()
    {
        var mapped = TreeMapper().Map<Tree, TreeCopy>(new Tree { Name = "t" });

        mapped.Inner.Should().BeNull();
    }

    // ── A by-ref-like property on a constructor-built type ───────────────────

    public class SpanSource
    {
        private readonly int[] _numbers = [1, 2];
        public string Name { get; set; } = "";
        public Span<int> Numbers => _numbers;
    }

    public class SpanDestination(string name)
    {
        public string Name { get; } = name;
        public int[] Stored { get; private set; } = [];
        public Span<int> Numbers { get => Stored; set => Stored = value.ToArray(); }
    }

    [Fact]
    public void Map_SpanPropertyOntoAConstructorBuiltType_CopiesTheElements()
    {
        var mapper = MapperFor(p => p.Add<SpanSource, SpanDestination>());

        var mapped = mapper.Map<SpanSource, SpanDestination>(new SpanSource { Name = "a" });

        mapped.Stored.Should().Equal(1, 2);
    }
}
