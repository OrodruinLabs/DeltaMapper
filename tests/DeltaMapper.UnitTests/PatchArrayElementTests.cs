using FluentAssertions;
using Xunit;
using static DeltaMapper.UnitTests.PatchTestKit;

namespace DeltaMapper.UnitTests;

public class PatchArrayElementTests
{
    [Fact]
    public void Patch_ListOfArraysElementChanged_ReportsSyncRootEntryAsIn131()
    {
        var source = new Lists { M = [new[] { 1, 5 }] };
        var destination = new Lists { M = [new[] { 1, 2 }] };

        var diff = Patch(source, destination);

        diff.Changes.Should().Equal(new PropertyChange("M[0].SyncRoot[1]", 2, 5, ChangeKind.Modified));
    }

    [Fact]
    public void Patch_JaggedArrayElementChanged_ReportsSyncRootEntryAsIn131()
    {
        var source = new Jagged { M = [new[] { 1, 5 }] };
        var destination = new Jagged { M = [new[] { 1, 2 }] };

        var diff = Patch(source, destination);

        diff.Changes.Should().Equal(new PropertyChange("M[0].SyncRoot[1]", 2, 5, ChangeKind.Modified));
    }

    [Fact]
    public void Patch_ListOfArraysElementGrows_ReportsTheThreeRowsOf131()
    {
        var source = new Lists { M = [new[] { 1, 2, 3 }] };
        var destination = new Lists { M = [new[] { 1, 2 }] };

        var diff = Patch(source, destination);

        diff.Changes.Should().HaveCount(3).And.Contain(
        [
            new PropertyChange("M[0].Length", 2, 3, ChangeKind.Modified),
            new PropertyChange("M[0].LongLength", 2L, 3L, ChangeKind.Modified),
            new PropertyChange("M[0].SyncRoot[2]", null, 3, ChangeKind.Added),
        ]);
    }

    [Fact]
    public void Patch_ListElementArrayHoldingItself_ReportsTheChangedEntryOnce()
    {
        var source = new ObjectArrays { M = [SelfHoldingArray(5)] };
        var destination = new ObjectArrays { M = [SelfHoldingArray(2)] };

        var diff = Patch(source, destination);

        diff.Changes.Should().Equal(new PropertyChange("M[0].SyncRoot[1]", 2, 5, ChangeKind.Modified));
    }

    [Fact]
    public void Patch_ArrayMemberHoldingItself_ReportsTheChangedEntryOnce()
    {
        var source = new ObjectArray { A = SelfHoldingArray(5) };
        var destination = new ObjectArray { A = SelfHoldingArray(2) };

        var diff = Patch(source, destination);

        diff.Changes.Should().Equal(new PropertyChange("A[1]", 2, 5, ChangeKind.Modified));
    }

    [Fact]
    public void Patch_DictionaryHoldingItself_ReportsTheChangedKeyOnce()
    {
        var source = new Registry { D = SelfHoldingDictionary(5) };
        var destination = new Registry { D = SelfHoldingDictionary(2) };

        var diff = Patch(source, destination);

        diff.Changes.Should().Equal(new PropertyChange("D[k]", 2, 5, ChangeKind.Modified));
    }

    private static object[] SelfHoldingArray(int second)
    {
        var array = new object[2];
        array[0] = array;
        array[1] = second;
        return array;
    }

    private static Dictionary<string, object> SelfHoldingDictionary(int value)
    {
        var dictionary = new Dictionary<string, object> { ["k"] = value };
        dictionary["self"] = dictionary;
        return dictionary;
    }

    private sealed class Lists
    {
        public List<int[]> M { get; set; } = new();
    }

    private sealed class ObjectArrays
    {
        public List<object[]> M { get; set; } = new();
    }

    private sealed class Jagged
    {
        public int[][] M { get; set; } = [];
    }

    private sealed class ObjectArray
    {
        public object[] A { get; set; } = [];
    }

    private sealed class Registry
    {
        public Dictionary<string, object> D { get; set; } = new();
    }
}
