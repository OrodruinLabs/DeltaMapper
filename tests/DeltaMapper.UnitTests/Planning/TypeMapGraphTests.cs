using DeltaMapper.Planning;
using DeltaMapper.UnitTests.TestModels;
using FluentAssertions;
using Xunit;

namespace DeltaMapper.UnitTests.Planning;

public class TypeMapGraphTests
{
    private static HashSet<(Type, Type)> PairsOnCycles(Action<MapsProfile> maps)
        => TypeMapGraph.PairsOnCycles(PlansFor.Maps(maps));

    [Fact]
    public void PairsOnCycles_PairThatMapsItselfThroughAMember_IsOnACycle()
    {
        var onCycle = PairsOnCycles(p => p.Add<TreeNode, TreeNodeDto>());

        onCycle.Should().Equal((typeof(TreeNode), typeof(TreeNodeDto)));
    }

    [Fact]
    public void PairsOnCycles_TwoPairsThatMapEachOther_AreBothOnACycle()
    {
        var onCycle = PairsOnCycles(p => { p.Add<Parent, ParentDto>(); p.Add<Child, ChildDto>(); });

        onCycle.Should().BeEquivalentTo([(typeof(Parent), typeof(ParentDto)), (typeof(Child), typeof(ChildDto))]);
    }

    [Fact]
    public void PairsOnCycles_PairThatMapsItselfThroughAListElement_IsOnACycle()
    {
        var onCycle = PairsOnCycles(p => p.Add<IdentityNode, IdentityStructNode>());

        onCycle.Should().Equal((typeof(IdentityNode), typeof(IdentityStructNode)));
    }

    [Fact]
    public void PairsOnCycles_ParentAndChildWithoutAWayBack_AreOnNoCycle()
    {
        var onCycle = PairsOnCycles(p => { p.Add<IdentityItem, IdentityItemDto>(); p.Add<IdentityBundle, IdentityBundleDto>(); });

        onCycle.Should().BeEmpty();
    }

    [Fact]
    public void PairsOnCycles_PairThatMapsItselfThroughADictionaryValue_IsOnACycle()
    {
        var onCycle = PairsOnCycles(p => p.Add<DictionaryNode, DictionaryNodeDto>());

        onCycle.Should().Equal((typeof(DictionaryNode), typeof(DictionaryNodeDto)));
    }

    [Fact]
    public void PairsOnCycles_PairThatMapsItselfThroughAMapFromMember_IsOnACycle()
    {
        var onCycle = PairsOnCycles(p => p.Add<ChainLink, ChainLinkDto>().ForMember(d => d.Next, o => o.MapFrom(s => s.Following)));

        onCycle.Should().Equal((typeof(ChainLink), typeof(ChainLinkDto)));
    }

    [Fact]
    public void PairsOnCycles_PairsLeadingIntoOrOutOfACycle_AreNotOnIt()
    {
        var onCycle = PairsOnCycles(p =>
        {
            p.Add<LoopEntry, LoopEntryDto>();
            p.Add<LoopX, LoopXDto>();
            p.Add<LoopY, LoopYDto>();
            p.Add<LoopExit, LoopExitDto>();
        });

        onCycle.Should().BeEquivalentTo([(typeof(LoopX), typeof(LoopXDto)), (typeof(LoopY), typeof(LoopYDto))]);
    }

    private sealed class LoopEntry { public LoopX? Loop { get; set; } }

    private sealed class LoopEntryDto { public LoopXDto? Loop { get; set; } }

    private sealed class LoopX { public LoopY? Y { get; set; } public LoopExit? Exit { get; set; } }

    private sealed class LoopXDto { public LoopYDto? Y { get; set; } public LoopExitDto? Exit { get; set; } }

    private sealed class LoopY { public LoopX? X { get; set; } }

    private sealed class LoopYDto { public LoopXDto? X { get; set; } }

    private sealed class LoopExit { public string Name { get; set; } = ""; }

    private sealed class LoopExitDto { public string Name { get; set; } = ""; }

    private sealed class DictionaryNode { public Dictionary<string, DictionaryNode> Children { get; set; } = []; }

    private sealed class DictionaryNodeDto { public Dictionary<string, DictionaryNodeDto> Children { get; set; } = []; }

    private sealed class ChainLink { public ChainLink? Following { get; set; } }

    private sealed class ChainLinkDto { public ChainLinkDto? Next { get; set; } }
}
