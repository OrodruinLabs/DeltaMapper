using System.Collections;
using System.Globalization;
using FluentAssertions;
using Xunit;

namespace DeltaMapper.UnitTests;

public class PatchDictionaryTests
{
    private static MappingDiff<T> Patch<T>(T source, T destination)
        where T : class
        => MapperConfiguration.Create(cfg => cfg.AddProfile<SelfProfile<T>>()).CreateMapper().Patch(source, destination);

    [Fact]
    public void Patch_DictionaryValueChanged_ReportsModifiedEntryAtKey()
    {
        var diff = Patch(
            new Scoreboard { Scores = new() { ["a"] = 2, ["b"] = 5 } },
            new Scoreboard { Scores = new() { ["a"] = 1, ["b"] = 5 } });

        diff.Changes.Should().ContainSingle()
            .Which.Should().Be(new PropertyChange("Scores[a]", 1, 2, ChangeKind.Modified));
    }

    [Fact]
    public void Patch_DictionaryKeyAddedAndRemoved_ReportsEntriesAndNoCountRows()
    {
        var added = Patch(
            new Scoreboard { Scores = new() { ["a"] = 1, ["b"] = 2 } },
            new Scoreboard { Scores = new() { ["a"] = 1 } });
        var removed = Patch(
            new Scoreboard { Scores = new() { ["a"] = 1 } },
            new Scoreboard { Scores = new() { ["a"] = 1, ["b"] = 2 } });

        added.Changes.Should().ContainSingle()
            .Which.Should().Be(new PropertyChange("Scores[b]", null, 2, ChangeKind.Added));
        removed.Changes.Should().ContainSingle()
            .Which.Should().Be(new PropertyChange("Scores[b]", 2, null, ChangeKind.Removed));
    }

    [Fact]
    public void Patch_DictionaryKeySwappedAtEqualCount_ReportsOneRemovedAndOneAdded()
    {
        var diff = Patch(
            new Scoreboard { Scores = new() { ["b"] = 1 } },
            new Scoreboard { Scores = new() { ["a"] = 1 } });

        diff.Changes.Should().BeEquivalentTo(new[]
        {
            new PropertyChange("Scores[a]", 1, null, ChangeKind.Removed),
            new PropertyChange("Scores[b]", null, 1, ChangeKind.Added),
        });
    }

    [Fact]
    public void Patch_DictionaryEqualEntries_ReportsNothing()
    {
        var diff = Patch(
            new Scoreboard { Scores = new() { ["a"] = 1, ["b"] = 2 } },
            new Scoreboard { Scores = new() { ["b"] = 2, ["a"] = 1 } });

        diff.HasChanges.Should().BeFalse();
    }

    [Fact]
    public void Patch_DictionaryComplexValueChanged_RecursesIntoValueProperties()
    {
        var diff = Patch(
            new Catalog { ByKey = new() { ["k"] = new Item { Name = "New", Price = 3 } } },
            new Catalog { ByKey = new() { ["k"] = new Item { Name = "Old", Price = 3 } } });

        diff.Changes.Should().ContainSingle()
            .Which.Should().Be(new PropertyChange("ByKey[k].Name", "Old", "New", ChangeKind.Modified));
    }

    [Fact]
    public void Patch_DecimalKeyUnderCommaCulture_FormatsKeyInvariantly()
    {
        var original = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = new CultureInfo("de-DE");
        try
        {
            var diff = Patch(
                new PriceList { Prices = new() { [1.5m] = 20 } },
                new PriceList { Prices = new() { [1.5m] = 10 } });

            diff.Changes.Should().ContainSingle().Which.PropertyName.Should().Be("Prices[1.5]");
        }
        finally
        {
            CultureInfo.CurrentCulture = original;
        }
    }

    [Fact]
    public void Patch_NestedDictionaryValueChanged_ReportsModifiedAtBothKeys()
    {
        var diff = Patch(
            new Nested { M = new() { ["k"] = new() { ["x"] = 2 } } },
            new Nested { M = new() { ["k"] = new() { ["x"] = 1 } } });

        diff.Changes.Should().ContainSingle()
            .Which.Should().Be(new PropertyChange("M[k][x]", 1, 2, ChangeKind.Modified));
    }

    [Fact]
    public void Patch_NestedDictionaryKeyAdded_ReportsAddedAtBothKeysAndNoCountRows()
    {
        var diff = Patch(
            new Nested { M = new() { ["k"] = new() { ["x"] = 1, ["y"] = 5 } } },
            new Nested { M = new() { ["k"] = new() { ["x"] = 1 } } });

        diff.Changes.Should().ContainSingle()
            .Which.Should().Be(new PropertyChange("M[k][y]", null, 5, ChangeKind.Added));
    }

    [Fact]
    public void Patch_DictionaryOfListsElementChangedAtEqualCount_ReportsModifiedAtPosition()
    {
        var diff = Patch(
            new Grouped { M = new() { ["k"] = [1, 3] } },
            new Grouped { M = new() { ["k"] = [1, 2] } });

        diff.Changes.Should().ContainSingle()
            .Which.Should().Be(new PropertyChange("M[k][1]", 2, 3, ChangeKind.Modified));
    }

    [Fact]
    public void Patch_DictionaryOfListsGrows_ReportsAddedAtPositionAndNoCountRow()
    {
        var diff = Patch(
            new Grouped { M = new() { ["k"] = [1, 2, 3] } },
            new Grouped { M = new() { ["k"] = [1, 2] } });

        diff.Changes.Should().ContainSingle()
            .Which.Should().Be(new PropertyChange("M[k][2]", null, 3, ChangeKind.Added));
    }

    [Fact]
    public void Patch_DictionaryValueIsCustomEnumerable_ReportsItsOwnProperty()
    {
        var diff = Patch(
            new Shelves { M = new() { ["k"] = new Bag { Label = "new" } } },
            new Shelves { M = new() { ["k"] = new Bag { Label = "old" } } });

        diff.Changes.Should().ContainSingle()
            .Which.Should().Be(new PropertyChange("M[k].Label", "old", "new", ChangeKind.Modified));
    }

    [Fact]
    public void Patch_DictionariesWithDifferentComparers_ReportsOneRemovedAndOneAddedForTheKey()
    {
        var diff = Patch(
            new Scoreboard { Scores = new(StringComparer.OrdinalIgnoreCase) { ["a"] = 1 } },
            new Scoreboard { Scores = new(StringComparer.Ordinal) { ["A"] = 2 } });

        diff.Changes.Should().BeEquivalentTo(new[]
        {
            new PropertyChange("Scores[A]", 2, null, ChangeKind.Removed),
            new PropertyChange("Scores[a]", null, 1, ChangeKind.Added),
        });
    }

    [Fact]
    public void Patch_DictionaryBecomesNull_ReportsOneModifiedRowForTheMember()
    {
        var diff = Patch(
            new MaybeScoreboard { Scores = null },
            new MaybeScoreboard { Scores = new() { ["a"] = 1 } });

        var change = diff.Changes.Should().ContainSingle().Which;
        change.PropertyName.Should().Be("Scores");
        change.Kind.Should().Be(ChangeKind.Modified);
        change.From.Should().BeOfType<Dictionary<string, int>>();
        change.To.Should().BeNull();
    }

    [Fact]
    public void Patch_DictionaryFromNull_ReportsOneModifiedRowForTheMember()
    {
        var diff = Patch(
            new MaybeScoreboard { Scores = new() { ["a"] = 1 } },
            new MaybeScoreboard { Scores = null });

        var change = diff.Changes.Should().ContainSingle().Which;
        change.PropertyName.Should().Be("Scores");
        change.Kind.Should().Be(ChangeKind.Modified);
        change.From.Should().BeNull();
        change.To.Should().BeOfType<Dictionary<string, int>>();
    }

    [Fact]
    public void Patch_DictionaryEntryValueBecomesNull_ReportsModifiedAtKey()
    {
        var diff = Patch(
            new Notes { M = new() { ["k"] = null } },
            new Notes { M = new() { ["k"] = "x" } });

        diff.Changes.Should().ContainSingle()
            .Which.Should().Be(new PropertyChange("M[k]", "x", null, ChangeKind.Modified));
    }

    [Fact]
    public void Patch_DictionaryEntryValueNullOnBothSides_ReportsNothing()
    {
        var diff = Patch(
            new Notes { M = new() { ["k"] = null } },
            new Notes { M = new() { ["k"] = null } });

        diff.HasChanges.Should().BeFalse();
    }

    [Fact]
    public void Patch_DictionaryOnNestedMember_ReportsPathThroughTheMember()
    {
        var diff = Patch(
            new Outer { A = new Scoreboard { Scores = new() { ["a"] = 2 } } },
            new Outer { A = new Scoreboard { Scores = new() { ["a"] = 1 } } });

        diff.Changes.Should().ContainSingle()
            .Which.Should().Be(new PropertyChange("A.Scores[a]", 1, 2, ChangeKind.Modified));
    }

    [Fact]
    public void Patch_HashtableValueChanged_ReportsModifiedAtKey()
    {
        var diff = Patch(
            new Legacy { M = new Hashtable { ["a"] = 2 } },
            new Legacy { M = new Hashtable { ["a"] = 1 } });

        diff.Changes.Should().ContainSingle()
            .Which.Should().Be(new PropertyChange("M[a]", 1, 2, ChangeKind.Modified));
    }

    [Fact]
    public void Patch_QueueGrows_StillReportsTheCountRow()
    {
        var diff = Patch(
            new Pending { Q = new Queue<int>([1, 2]) },
            new Pending { Q = new Queue<int>([1]) });

        diff.Changes.Should().Contain(new PropertyChange("Q.Count", 1, 2, ChangeKind.Modified));
    }

    [Fact]
    public void Patch_CustomEnumerableWithOwnProperty_ReportsThatProperty()
    {
        var diff = Patch(
            new BagHolder { M = new Bag { Label = "new" } },
            new BagHolder { M = new Bag { Label = "old" } });

        diff.Changes.Should().ContainSingle()
            .Which.Should().Be(new PropertyChange("M.Label", "old", "new", ChangeKind.Modified));
    }

    [Fact]
    public void Patch_HashSetGrows_StillReportsTheCountRow()
    {
        var diff = Patch(
            new Tagged { Tags = ["x", "y"] },
            new Tagged { Tags = ["x"] });

        diff.Changes.Should().ContainSingle()
            .Which.Should().Be(new PropertyChange("Tags.Count", 1, 2, ChangeKind.Modified));
    }

    [Fact]
    public void Patch_ValueIsBothDictionaryAndList_ReportsByPositionAsInTheListPath()
    {
        var changed = Patch(
            new Ranked { M = new RankedList { 1, 3 } },
            new Ranked { M = new RankedList { 1, 2 } });
        var grown = Patch(
            new Ranked { M = new RankedList { 1, 2, 3 } },
            new Ranked { M = new RankedList { 1, 2 } });

        changed.Changes.Should().ContainSingle()
            .Which.Should().Be(new PropertyChange("M[1]", 2, 3, ChangeKind.Modified));
        grown.Changes.Should().ContainSingle()
            .Which.Should().Be(new PropertyChange("M[2]", null, 3, ChangeKind.Added));
    }

    private sealed class SelfProfile<T> : Profile
    {
        public SelfProfile() => CreateMap<T, T>();
    }

    private sealed class Scoreboard
    {
        public Dictionary<string, int> Scores { get; set; } = new();
    }

    private sealed class Item
    {
        public string Name { get; set; } = "";

        public int Price { get; set; }
    }

    private sealed class Catalog
    {
        public Dictionary<string, Item> ByKey { get; set; } = new();
    }

    private sealed class PriceList
    {
        public Dictionary<decimal, int> Prices { get; set; } = new();
    }

    private sealed class Pending
    {
        public Queue<int> Q { get; set; } = new();
    }

    private sealed class Nested
    {
        public Dictionary<string, Dictionary<string, int>> M { get; set; } = new();
    }

    private sealed class Grouped
    {
        public Dictionary<string, List<int>> M { get; set; } = new();
    }

    private sealed class Bag : IEnumerable<int>
    {
        public string Label { get; set; } = "";

        public List<int> Items { get; set; } = new();

        public IEnumerator<int> GetEnumerator() => Items.GetEnumerator();

        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
    }

    private sealed class Shelves
    {
        public Dictionary<string, Bag> M { get; set; } = new();
    }

    private sealed class BagHolder
    {
        public Bag M { get; set; } = new();
    }

    private sealed class MaybeScoreboard
    {
        public Dictionary<string, int>? Scores { get; set; }
    }

    private sealed class Notes
    {
        public Dictionary<string, string?> M { get; set; } = new();
    }

    private sealed class Outer
    {
        public Scoreboard A { get; set; } = new();
    }

    private sealed class Legacy
    {
        public Hashtable M { get; set; } = new();
    }

    private sealed class Tagged
    {
        public HashSet<string> Tags { get; set; } = new();
    }

    private sealed class Ranked
    {
        public RankedList M { get; set; } = new();
    }

    private sealed class RankedList : List<int>, IDictionary
    {
        bool IDictionary.IsFixedSize => true;

        bool IDictionary.IsReadOnly => true;

        ICollection IDictionary.Keys => Array.Empty<object>();

        ICollection IDictionary.Values => Array.Empty<object>();

        object? IDictionary.this[object key]
        {
            get => null;
            set => throw new NotSupportedException();
        }

        void IDictionary.Add(object key, object? value) => throw new NotSupportedException();

        bool IDictionary.Contains(object key) => false;

        IDictionaryEnumerator IDictionary.GetEnumerator() => new Hashtable().GetEnumerator();

        void IDictionary.Remove(object key) => throw new NotSupportedException();
    }
}
