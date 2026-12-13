using DeltaMapper.Planning;
using FluentAssertions;
using Xunit;

namespace DeltaMapper.UnitTests.Planning;

public class CycleFinderTests
{
    private const int LongChainLength = 100_000;

    private static HashSet<int> NodesOnCycles(params (int From, int To)[] edges)
    {
        var graph = edges
            .SelectMany(edge => new[] { edge.From, edge.To })
            .Distinct()
            .ToDictionary(node => node, _ => new List<int>());
        foreach (var (from, to) in edges)
            graph[from].Add(to);
        return CycleFinder.NodesOnCycles(graph);
    }

    [Fact]
    public void NodesOnCycles_LongChainEndingInACycle_FindsOnlyTheCycle()
    {
        var chain = Enumerable.Range(0, LongChainLength).Select(node => (node, node + 1));
        var lastNode = LongChainLength;

        var onCycles = NodesOnCycles(chain.Append((lastNode, lastNode + 1)).Append((lastNode + 1, lastNode)).ToArray());

        onCycles.Should().BeEquivalentTo([lastNode, lastNode + 1]);
    }

    [Fact]
    public void NodesOnCycles_SelfLoopAmongOtherEdges_FindsOnlyTheLoopingNode()
    {
        var onCycles = NodesOnCycles((1, 2), (2, 2), (2, 3), (1, 3));

        onCycles.Should().BeEquivalentTo([2]);
    }

    [Fact]
    public void NodesOnCycles_TwoCyclesJoinedByABridge_FindsBothCyclesButNotTheBridge()
    {
        var onCycles = NodesOnCycles((1, 2), (2, 1), (2, 3), (3, 4), (4, 5), (5, 4));

        onCycles.Should().BeEquivalentTo([1, 2, 4, 5]);
    }

    [Fact]
    public void NodesOnCycles_GraphWithoutACycle_FindsNone()
    {
        NodesOnCycles((1, 2), (1, 3), (2, 4), (3, 4)).Should().BeEmpty();
    }
}
