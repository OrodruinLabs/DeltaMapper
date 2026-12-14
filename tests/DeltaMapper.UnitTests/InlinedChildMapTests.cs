using FluentAssertions;
using Xunit;
using static DeltaMapper.UnitTests.ListBounds;
using static DeltaMapper.UnitTests.TestMappers;

namespace DeltaMapper.UnitTests;

/// <summary>A leaf child map keeps the sharing, repeats and nulls it has when a parent calls it as a map.</summary>
public class InlinedChildMapTests
{
    private const string LeafLabel = "leaf";
    private const string PartName = "part";

    private sealed class Leaf
    {
        public string Label { get; set; } = "";
        public List<string> Tags { get; set; } = [];
    }

    private sealed class LeafDto
    {
        public string Label { get; set; } = "";
        public List<string> Tags { get; set; } = [];
    }

    private sealed class Pair
    {
        public Leaf? Left { get; set; }
        public Leaf? Right { get; set; }
    }

    private sealed class PairDto
    {
        public LeafDto? Left { get; set; }
        public LeafDto? Right { get; set; }
    }

    private sealed class Row
    {
        public List<Leaf?> Leaves { get; set; } = [];
    }

    private sealed class RowDto
    {
        public List<LeafDto?> Leaves { get; set; } = [];
    }

    private sealed class Part
    {
        public string Name { get; set; } = "";
    }

    private sealed class PartRecord(string name)
    {
        public string Name { get; } = name;
    }

    private sealed class Assembly
    {
        public Part? Front { get; set; }
        public Part? Back { get; set; }
    }

    private sealed class AssemblyDto
    {
        public PartRecord? Front { get; set; }
        public PartRecord? Back { get; set; }
    }

    private static IMapper PairMapper() => MapperFor(maps =>
    {
        maps.Add<Leaf, LeafDto>();
        maps.Add<Pair, PairDto>();
    });

    private static IMapper RowMapper() => MapperFor(maps =>
    {
        maps.Add<Leaf, LeafDto>();
        maps.Add<Row, RowDto>();
    });

    private static Leaf NewLeaf(string label = LeafLabel) => new() { Label = label, Tags = ["a", "b"] };

    private static Row RowRepeatingItsFirstLeaf(int length)
    {
        var leaves = Enumerable.Range(0, length).Select(i => (Leaf?)NewLeaf(LeafLabel + i)).ToList();
        leaves[^1] = leaves[0];
        return new Row { Leaves = leaves };
    }

    [Fact]
    public void Map_ChildReachedByTwoMembers_GivesOneDestinationInstance()
    {
        var leaf = NewLeaf();

        var result = PairMapper().Map<Pair, PairDto>(new Pair { Left = leaf, Right = leaf });

        result.Right.Should().BeSameAs(result.Left);
        result.Left!.Label.Should().Be(LeafLabel);
        result.Left.Tags.Should().Equal("a", "b");
    }

    [Fact]
    public void Map_ChildReachedByMembersOfTwoRootsInOneCall_GivesOneDestinationInstance()
    {
        var leaf = NewLeaf();
        var roots = new[] { new Pair { Left = leaf }, new Pair { Right = leaf } };

        var result = PairMapper().Map<Pair, PairDto>(roots);

        result[1].Right.Should().BeSameAs(result[0].Left);
    }

    [Fact]
    public void Map_DistinctChildrenWithEqualValues_GiveTwoDestinationInstances()
    {
        var result = PairMapper().Map<Pair, PairDto>(new Pair { Left = NewLeaf(), Right = NewLeaf() });

        result.Right.Should().NotBeSameAs(result.Left);
    }

    [Fact]
    public void Map_NullChildMembers_StayNull()
    {
        var result = PairMapper().Map<Pair, PairDto>(new Pair());

        result.Left.Should().BeNull();
        result.Right.Should().BeNull();
    }

    [Theory]
    [InlineData(BelowInListBoundLength)]
    [InlineData(AboveInListBoundLength)]
    public void Map_ChildRepeatedInAList_GivesOneDestinationInstance(int length)
    {
        var result = RowMapper().Map<Row, RowDto>(RowRepeatingItsFirstLeaf(length));

        result.Leaves.Should().HaveCount(length);
        result.Leaves[^1].Should().BeSameAs(result.Leaves[0]);
        result.Leaves.Distinct().Should().HaveCount(length - 1, "only the repeated element is shared");
    }

    [Theory]
    [InlineData(BelowInListBoundLength)]
    [InlineData(AboveInListBoundLength)]
    public void Map_ChildRepeatedInAListWhenOneContextServesManyRoots_GivesOneDestinationInstance(int length)
    {
        var rows = new[] { RowRepeatingItsFirstLeaf(length), RowRepeatingItsFirstLeaf(length) };

        var result = RowMapper().Map<Row, RowDto>(rows);

        result[0].Leaves[^1].Should().BeSameAs(result[0].Leaves[0]);
        result[1].Leaves[^1].Should().BeSameAs(result[1].Leaves[0]);
        result[1].Leaves[0].Should().NotBeSameAs(result[0].Leaves[0], "the rows hold different source objects");
    }

    [Fact]
    public void Map_NullElementInAList_StaysNullBesideMappedElements()
    {
        var row = new Row { Leaves = [NewLeaf(), null, NewLeaf()] };

        var result = RowMapper().Map<Row, RowDto>(row);

        result.Leaves.Should().HaveCount(3);
        result.Leaves[1].Should().BeNull();
        result.Leaves[2]!.Label.Should().Be(LeafLabel);
    }

    [Fact]
    public void Map_ConstructorBuiltChildReachedByTwoMembers_GivesOneDestinationInstance()
    {
        var mapper = MapperFor(maps =>
        {
            maps.Add<Part, PartRecord>();
            maps.Add<Assembly, AssemblyDto>();
        });
        var part = new Part { Name = PartName };

        var result = mapper.Map<Assembly, AssemblyDto>(new Assembly { Front = part, Back = part });

        result.Back.Should().BeSameAs(result.Front);
        result.Front!.Name.Should().Be(PartName);
    }
}
