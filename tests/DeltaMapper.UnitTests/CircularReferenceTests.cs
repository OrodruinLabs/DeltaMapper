using DeltaMapper.Runtime;
using DeltaMapper.UnitTests.TestModels;
using FluentAssertions;
using Xunit;
using static DeltaMapper.UnitTests.ListBounds;
using static DeltaMapper.UnitTests.TestMappers;

namespace DeltaMapper.UnitTests;

[Collection(TestCollections.SharedStatics)]
public class CircularReferenceTests : IDisposable
{
    private const string NodeName = "root";
    private const int TreeDepth = 5;
    private const int NodesPerLevel = 2;
    private const int RepeatedSourceIndex = 2;
    private const string ChildName = "child";

    public void Dispose() => GeneratedMapRegistry.Clear();

    private static void AddNodeMap(MapsProfile profile) => profile.Add<IdentityNode, IdentityNodeDto>();

    private static IMapper NodeMapper() => MapperFor(AddNodeMap);

    private static IMapper CountingNodeMapper() => CountingMapper(AddNodeMap);

    private static IdentityNode NodeHoldingItself()
    {
        var node = new IdentityNode();
        node.Children.Add(node);
        return node;
    }

    /// <summary>A root over two parents that both hold one child, so the child is reached twice.</summary>
    private static IdentityNode SharedChildUnderTwoParents()
    {
        var child = new IdentityNode();
        return new IdentityNode
        {
            Children = [new IdentityNode { Children = [child] }, new IdentityNode { Children = [child] }],
        };
    }

    private static IdentityNode BalancedTree(int depth)
        => new()
        {
            Children = depth == 0
                ? []
                : [.. Enumerable.Range(0, NodesPerLevel).Select(_ => BalancedTree(depth - 1))],
        };

    /// <summary>A root whose list repeats the child at one index at a later index.</summary>
    private static IdentityNode RootWithRepeatInChildren(int length, int repeatedIndex, int repeatIndex)
    {
        var children = Enumerable.Range(0, length).Select(_ => new IdentityNode()).ToList();
        children[repeatIndex] = children[repeatedIndex];
        return new IdentityNode { Children = children };
    }

    /// <summary>The recursion a generated delegate has: it fills each child itself, with no mapper call.</summary>
    private static void MapGeneratedNode(IdentityGeneratedNode source, IdentityGeneratedNodeDto destination)
    {
        destination.Name = source.Name;
        destination.Children = [.. source.Children.Select(child =>
        {
            var childDestination = new IdentityGeneratedNodeDto();
            MapGeneratedNode(child, childDestination);
            return childDestination;
        })];
    }

    private static void AssertChildSharedByBothParents(IdentityNodeDto root)
    {
        root.Children.Should().HaveCount(2);
        root.Children[1].Should().NotBeSameAs(root.Children[0]);
        root.Children[0].Children.Should().ContainSingle();
        root.Children[1].Children.Should().ContainSingle();
        root.Children[1].Children[0].Should().BeSameAs(root.Children[0].Children[0]);
    }

    // ── CR-01 ─────────────────────────────────────────────────────────────────
    private class CR01_ParentChildProfile : Profile
    {
        public CR01_ParentChildProfile()
        {
            CreateMap<Parent, ParentDto>();
            CreateMap<Child, ChildDto>();
        }
    }

    [Fact]
    public void Map_DirectCircularReference_DoesNotStackOverflow()
    {
        var config = MapperConfiguration.Create(cfg => cfg.AddProfile<CR01_ParentChildProfile>());
        var mapper = config.CreateMapper();

        var parent = new Parent { Name = "Alice" };
        var child = new Child { Name = "Bob", Parent = parent };
        parent.Child = child;

        FluentActions.Invoking(() => mapper.Map<Parent, ParentDto>(parent))
            .Should().NotThrow();
    }

    // ── CR-02 ─────────────────────────────────────────────────────────────────
    private class CR02_ParentChildProfile : Profile
    {
        public CR02_ParentChildProfile()
        {
            CreateMap<Parent, ParentDto>();
            CreateMap<Child, ChildDto>();
        }
    }

    [Fact]
    public void Map_CircularReference_ReturnsPreviouslyMappedInstance()
    {
        var config = MapperConfiguration.Create(cfg => cfg.AddProfile<CR02_ParentChildProfile>());
        var mapper = config.CreateMapper();

        var parent = new Parent { Name = "Alice" };
        var child = new Child { Name = "Bob", Parent = parent };
        parent.Child = child;

        var mappedParent = mapper.Map<Parent, ParentDto>(parent);

        mappedParent.Child.Should().NotBeNull();
        mappedParent.Child!.Parent.Should().BeSameAs(mappedParent);
    }

    // ── CR-03 ─────────────────────────────────────────────────────────────────
    private class CR03_TreeNodeProfile : Profile
    {
        public CR03_TreeNodeProfile()
        {
            CreateMap<TreeNode, TreeNodeDto>();
        }
    }

    [Fact]
    public void Map_SelfReferencing_DoesNotStackOverflow()
    {
        var config = MapperConfiguration.Create(cfg => cfg.AddProfile<CR03_TreeNodeProfile>());
        var mapper = config.CreateMapper();

        var root = new TreeNode { Value = 1 };
        var left = new TreeNode { Value = 2, Left = root };
        root.Left = left;

        FluentActions.Invoking(() => mapper.Map<TreeNode, TreeNodeDto>(root))
            .Should().NotThrow();
    }

    // ── CR-04 ─────────────────────────────────────────────────────────────────
    private class CR04_ParentChildProfile : Profile
    {
        public CR04_ParentChildProfile()
        {
            CreateMap<Parent, ParentDto>();
            CreateMap<Child, ChildDto>();
        }
    }

    [Fact]
    public void Map_DeepCircularChain_A_B_C_A_Resolves()
    {
        var config = MapperConfiguration.Create(cfg => cfg.AddProfile<CR04_ParentChildProfile>());
        var mapper = config.CreateMapper();

        // Cycle: parentA -> child1 -> parentA, with child1.Parent set to parentA
        var parentA = new Parent { Name = "ParentA" };
        var child1 = new Child { Name = "Child1" };
        var parentB = new Parent { Name = "ParentB" };
        var child2 = new Child { Name = "Child2", Parent = parentA };
        parentB.Child = child2;
        child1.Parent = parentB;
        parentA.Child = child1;

        FluentActions.Invoking(() => mapper.Map<Parent, ParentDto>(parentA))
            .Should().NotThrow();

        var result = mapper.Map<Parent, ParentDto>(parentA);

        result.Name.Should().Be("ParentA");
        result.Child.Should().NotBeNull();
        result.Child!.Name.Should().Be("Child1");
        result.Child.Parent.Should().NotBeNull();
        result.Child.Parent!.Name.Should().Be("ParentB");
    }

    // ── Recursive trees: what a self-referencing list gives ───────────────────

    [Fact]
    public void Map_NodeWhoseChildrenHoldItself_ListElementIsTheResult()
    {
        var result = NodeMapper().Map<IdentityNode, IdentityNodeDto>(NodeHoldingItself());

        result.Children.Should().ContainSingle().Which.Should().BeSameAs(result);
    }

    [Fact]
    public void Map_OneChildInTwoParentsLists_GivesOneDestinationInstanceForTheChild()
    {
        var result = NodeMapper().Map<IdentityNode, IdentityNodeDto>(SharedChildUnderTwoParents());

        AssertChildSharedByBothParents(result);
        result.Children[0].Children[0].Children.Should().BeEmpty();
    }

    [Fact]
    public void Map_TreeDeeperThanAFewLevels_GivesEmptyListsAtTheLeaves()
    {
        var result = NodeMapper().Map<IdentityNode, IdentityNodeDto>(BalancedTree(TreeDepth));

        var level = new List<IdentityNodeDto> { result };
        var expectedLeaves = 1;
        for (var depth = 0; depth < TreeDepth; depth++)
        {
            expectedLeaves *= NodesPerLevel;
            level.Should().OnlyContain(n => n.Children.Count == NodesPerLevel);
            level = [.. level.SelectMany(n => n.Children)];
        }

        level.Should().HaveCount(expectedLeaves)
            .And.OnlyContain(leaf => leaf.Children != null && leaf.Children.Count == 0);
        level.Distinct().Should().HaveCount(level.Count, "no leaf is a repeat of another");
    }

    [Fact]
    public void Map_NullChildren_GivesNullChildrenOnTheDestination()
    {
        var result = NodeMapper().Map<IdentityNode, IdentityNodeDto>(new IdentityNode { Children = null! });

        result.Children.Should().BeNull();
    }

    [Fact]
    public void Map_ChildrenListHoldingOneNodeTwice_GivesOneInstanceForBothElements()
    {
        var shared = new IdentityNode();

        var result = NodeMapper().Map<IdentityNode, IdentityNodeDto>(new IdentityNode { Children = [shared, shared] });

        result.Children.Should().HaveCount(2);
        result.Children[1].Should().BeSameAs(result.Children[0]);
    }

    [Fact]
    public void Map_ChildrenListLongerThanTheInListBoundWithARepeatPastIt_GivesOneInstanceForTheRepeat()
    {
        var source = RootWithRepeatInChildren(AboveInListBoundLength, RepeatedSourceIndex, RepeatPastTheBoundIndex);

        var result = NodeMapper().Map<IdentityNode, IdentityNodeDto>(source);

        result.Children.Should().HaveCount(AboveInListBoundLength);
        result.Children[RepeatPastTheBoundIndex].Should().BeSameAs(result.Children[RepeatedSourceIndex]);
        result.Children.Distinct().Should().HaveCount(AboveInListBoundLength - 1, "only the repeat is shared");
    }

    [Fact]
    public void Map_NestedNodeWithNullChildren_GivesNullChildrenOnThatDestinationNode()
    {
        var source = new IdentityNode { Children = [new IdentityNode { Children = null! }] };

        var result = NodeMapper().Map<IdentityNode, IdentityNodeDto>(source);

        result.Children.Should().ContainSingle().Which.Children.Should().BeNull();
    }

    [Fact]
    public void Map_ChildrenListHoldingANullElement_KeepsTheNullAtItsPosition()
    {
        var source = new IdentityNode { Children = [new IdentityNode(), null!] };

        var result = NodeMapper().Map<IdentityNode, IdentityNodeDto>(source);

        result.Children.Should().HaveCount(2);
        result.Children[1].Should().BeNull();
    }

    public static TheoryData<string, MapOntoExisting<IdentityNode, IdentityNodeDto>>
        NodeExistingDestinationOverloads => new()
    {
        { "Map<TSource, TDestination>(source, destination)", (m, s, d) => m.Map<IdentityNode, IdentityNodeDto>(s, d) },
        { "Map<TDestination>(object, destination)", (m, s, d) => m.Map<IdentityNodeDto>((object)s, d) },
        { "Map(object, object)", (m, s, d) => (IdentityNodeDto)m.Map((object)s, (object)d) },
    };

    [Theory]
    [MemberData(nameof(NodeExistingDestinationOverloads))]
    public void Map_TreeOntoExistingDestination_GivesOneInstanceForTheSharedChild(
        string overload, MapOntoExisting<IdentityNode, IdentityNodeDto> map)
    {
        var sentinel = new IdentityNodeDto();
        var existing = new IdentityNodeDto { Children = [sentinel] };
        var existingList = existing.Children;

        var result = map(NodeMapper(), SharedChildUnderTwoParents(), existing);

        result.Should().BeSameAs(existing, overload);
        result.Children.Should().NotContain(sentinel, "the mapped list replaces the destination's own");
        result.Children.Should().NotBeSameAs(existingList, "the mapped list is a new list, not the old one refilled");
        AssertChildSharedByBothParents(result);
    }

    [Theory]
    [MemberData(nameof(NodeExistingDestinationOverloads))]
    public void Map_NodeHoldingItselfOntoExistingDestination_ListElementIsTheExistingDestination(
        string overload, MapOntoExisting<IdentityNode, IdentityNodeDto> map)
    {
        var sentinel = new IdentityNodeDto();
        var existing = new IdentityNodeDto { Children = [sentinel] };
        var existingList = existing.Children;

        var result = map(NodeMapper(), NodeHoldingItself(), existing);

        result.Should().BeSameAs(existing, overload);
        result.Children.Should().NotContain(sentinel, "the mapped list replaces the destination's own");
        result.Children.Should().NotBeSameAs(existingList, "the mapped list is a new list, not the old one refilled");
        result.Children.Should().ContainSingle().Which.Should().BeSameAs(result);
    }

    [Fact]
    public void Map_TreeWithMiddleware_StillGivesOneInstanceForTheSharedChildAndRunsForEveryNode()
    {
        var mapper = CountingNodeMapper();
        const int rootParentsAndTheChildReachedTwice = 5;
        CountingMiddleware.Reset();

        var result = mapper.Map<IdentityNode, IdentityNodeDto>(SharedChildUnderTwoParents());

        AssertChildSharedByBothParents(result);
        CountingMiddleware.Calls.Should().Be(
            rootParentsAndTheChildReachedTwice, "a repeated source still passes through the pipeline");
    }

    [Fact]
    public void Map_NodeHoldingItselfWithMiddleware_ListElementIsTheResult()
    {
        const int rootAndItsOwnElement = 2;
        CountingMiddleware.Reset();

        var result = CountingNodeMapper().Map<IdentityNode, IdentityNodeDto>(NodeHoldingItself());

        result.Children.Should().ContainSingle().Which.Should().BeSameAs(result);
        CountingMiddleware.Calls.Should().Be(
            rootAndItsOwnElement, "the self-reference still passes through the pipeline");
    }

    [Fact]
    public void Map_RecursiveNodePairServedOnlyByGeneratedRegistry_RecursesInsideAndSharesInsideRuntimeParent()
    {
        var generatedRuns = 0;
        GeneratedMapRegistry.Register<IdentityGeneratedNode, IdentityGeneratedNodeDto>((s, d) =>
        {
            generatedRuns++;
            MapGeneratedNode(s, d);
        });
        var mapper = MapperFor(p => p.Add<IdentityGeneratedNodeHolder, IdentityGeneratedNodeHolderDto>());
        var node = new IdentityGeneratedNode
        {
            Name = NodeName,
            Children = [new IdentityGeneratedNode { Name = ChildName }],
        };

        var result = mapper.Map<IdentityGeneratedNodeHolder, IdentityGeneratedNodeHolderDto>(
            new IdentityGeneratedNodeHolder { Main = node, Nodes = [node, node] });

        result.Main.Children.Should().ContainSingle().Which.Name.Should().Be(ChildName);
        result.Nodes.Should().HaveCount(2).And.OnlyContain(n => ReferenceEquals(n, result.Main));
        generatedRuns.Should().Be(1, "the node is reached three times and mapped once");
    }

    [Fact]
    public void Map_NodeHoldingItselfAsADictionaryValue_Terminates_AndTheValueIsTheResult()
    {
        const string key = "self";
        var mapper = MapperFor(p => p.Add<KeyedNode, KeyedNodeDto>());
        var node = new KeyedNode();
        node.Children[key] = node;

        var result = mapper.Map<KeyedNode, KeyedNodeDto>(node);

        result.Children.Should().ContainKey(key).WhoseValue.Should().BeSameAs(result);
    }

    private sealed class KeyedNode { public Dictionary<string, KeyedNode> Children { get; set; } = []; }

    private sealed class KeyedNodeDto { public Dictionary<string, KeyedNodeDto> Children { get; set; } = []; }
}
