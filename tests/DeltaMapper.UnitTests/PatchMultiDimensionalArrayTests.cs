using FluentAssertions;
using Xunit;
using static DeltaMapper.UnitTests.PatchTestKit;

namespace DeltaMapper.UnitTests;

public class PatchMultiDimensionalArrayTests
{
    [Fact]
    public void Patch_TwoDimensionalArrayElementChanged_ReportsEntryAtBothIndices()
    {
        var diff = Patch(
            new Grid { G = new[,] { { 1, 2 }, { 3, 4 } } },
            new Grid { G = new[,] { { 1, 1 }, { 3, 4 } } });

        diff.Changes.Should().ContainSingle()
            .Which.Should().Be(new PropertyChange("G[0,1]", 1, 2, ChangeKind.Modified));
    }

    [Fact]
    public void Patch_NonSquareArrayElementChanged_ReportsEntryAtItsOwnRowAndColumn()
    {
        var diff = Patch(
            new Grid { G = new[,] { { 1, 2, 3 }, { 4, 5, 9 } } },
            new Grid { G = new[,] { { 1, 2, 3 }, { 4, 5, 6 } } });

        diff.Changes.Should().ContainSingle()
            .Which.Should().Be(new PropertyChange("G[1,2]", 6, 9, ChangeKind.Modified));
    }

    [Fact]
    public void Patch_ThreeDimensionalArrayElementChanged_ReportsEntryAtAllIndices()
    {
        var diff = Patch(
            new Cube { C = new int[2, 2, 2] { { { 0, 0 }, { 0, 0 } }, { { 0, 0 }, { 0, 7 } } } },
            new Cube { C = new int[2, 2, 2] });

        diff.Changes.Should().ContainSingle()
            .Which.Should().Be(new PropertyChange("C[1,1,1]", 0, 7, ChangeKind.Modified));
    }

    [Fact]
    public void Patch_ArrayOfObjectsElementPropertyChanged_ReportsPropertyAtTheEntryPath()
    {
        var diff = Patch(
            new Board { B = new[,] { { new Cell("a"), new Cell("b") } } },
            new Board { B = new[,] { { new Cell("a"), new Cell("c") } } });

        diff.Changes.Should().ContainSingle()
            .Which.Should().Be(new PropertyChange("B[0,1].Name", "c", "b", ChangeKind.Modified));
    }

    [Fact]
    public void Patch_ListOfTwoDimensionalArraysElementChanged_ReportsSyncRootEntryAtBothIndices()
    {
        var diff = Patch(
            new Grids { M = [new[,] { { 1, 2 }, { 3, 4 } }] },
            new Grids { M = [new[,] { { 1, 1 }, { 3, 4 } }] });

        diff.Changes.Should().Equal(new PropertyChange("M[0].SyncRoot[0,1]", 1, 2, ChangeKind.Modified));
    }

    [Fact]
    public void Patch_SameElementCountWithOtherDimensions_ReportsTheWholeMemberModified()
    {
        var source = new[,] { { 1, 2 }, { 3, 4 }, { 5, 6 } };
        var destination = new[,] { { 1, 2, 3 }, { 4, 5, 6 } };

        var diff = Patch(new Grid { G = source }, new Grid { G = destination });

        diff.Changes.Should().ContainSingle()
            .Which.Should().Be(new PropertyChange("G", destination, source, ChangeKind.Modified));
    }

    [Fact]
    public void Patch_TwoDimensionalArrayShapeChanged_ReportsTheWholeMemberModified()
    {
        var source = new[,] { { 1, 2 }, { 3, 4 } };
        var destination = new[,] { { 1, 2, 3 } };

        var diff = Patch(new Grid { G = source }, new Grid { G = destination });

        diff.Changes.Should().ContainSingle()
            .Which.Should().Be(new PropertyChange("G", destination, source, ChangeKind.Modified));
    }

    [Fact]
    public void Patch_TwoDimensionalArrayAgainstOneDimensionalArray_ReportsTheWholeMemberModified()
    {
        var source = new[,] { { 1 }, { 2 } };
        var destination = new[] { 1, 2 };

        var diff = Patch(new Untyped { Value = source }, new Untyped { Value = destination });

        diff.Changes.Should().ContainSingle()
            .Which.Should().Be(new PropertyChange("Value", destination, source, ChangeKind.Modified));
    }

    [Fact]
    public void Patch_TwoDimensionalArrayAgainstList_ReportsTheWholeMemberModified()
    {
        var source = new[,] { { 1, 2 } };
        var destination = new List<int> { 1, 2 };

        var diff = Patch(new Untyped { Value = source }, new Untyped { Value = destination });

        diff.Changes.Should().ContainSingle()
            .Which.Should().Be(new PropertyChange("Value", destination, source, ChangeKind.Modified));
    }

    private sealed class Grid
    {
        public int[,] G { get; set; } = new int[0, 0];
    }

    private sealed class Cube
    {
        public int[,,] C { get; set; } = new int[0, 0, 0];
    }

    private sealed class Board
    {
        public Cell[,] B { get; set; } = new Cell[0, 0];
    }

    private sealed class Grids
    {
        public List<int[,]> M { get; set; } = [];
    }

    private sealed class Untyped
    {
        public object? Value { get; set; }
    }

    private sealed class Cell(string name)
    {
        public string Name { get; set; } = name;
    }
}
