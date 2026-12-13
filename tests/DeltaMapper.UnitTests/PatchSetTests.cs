using FluentAssertions;
using Xunit;
using static DeltaMapper.UnitTests.PatchTestKit;

namespace DeltaMapper.UnitTests;

public class PatchSetTests
{
    [Fact]
    public void Patch_SetElementSwappedAtEqualCount_ReportsOneRemovedAndOneAdded()
    {
        var diff = Patch(
            new Tagged { Tags = ["x"] },
            new Tagged { Tags = ["y"] });

        diff.Changes.Should().Equal(
            new PropertyChange("Tags", "y", null, ChangeKind.Removed),
            new PropertyChange("Tags", null, "x", ChangeKind.Added));
    }

    [Fact]
    public void Patch_SetGrows_ReportsAddedElementAndNoCountRow()
    {
        var diff = Patch(
            new Tagged { Tags = ["x", "y"] },
            new Tagged { Tags = ["x"] });

        diff.Changes.Should().ContainSingle()
            .Which.Should().Be(new PropertyChange("Tags", null, "y", ChangeKind.Added));
    }

    [Fact]
    public void Patch_SetShrinks_ReportsRemovedElementAndNoCountRow()
    {
        var diff = Patch(
            new Tagged { Tags = ["x"] },
            new Tagged { Tags = ["x", "y"] });

        diff.Changes.Should().ContainSingle()
            .Which.Should().Be(new PropertyChange("Tags", "y", null, ChangeKind.Removed));
    }

    [Fact]
    public void Patch_SetWithSameElementsInAnotherOrder_ReportsNothing()
    {
        var diff = Patch(
            new Tagged { Tags = ["x", "y", "z"] },
            new Tagged { Tags = ["z", "x", "y"] });

        diff.HasChanges.Should().BeFalse();
    }

    [Fact]
    public void Patch_SortedSetElementChanged_ReportsRemovedAndAdded()
    {
        var diff = Patch(
            new Ranked { Scores = new SortedSet<int> { 1, 3 } },
            new Ranked { Scores = new SortedSet<int> { 1, 2 } });

        diff.Changes.Should().Equal(
            new PropertyChange("Scores", 2, null, ChangeKind.Removed),
            new PropertyChange("Scores", null, 3, ChangeKind.Added));
    }

    [Fact]
    public void Patch_SetOfClassWithoutEquals_ReportsEachInstanceAsRemovedAndAdded()
    {
        var before = new Item { Name = "a" };
        var after = new Item { Name = "a" };

        var diff = Patch(
            new Shelf { Items = [after] },
            new Shelf { Items = [before] });

        diff.Changes.Should().Equal(
            new PropertyChange("Items", before, null, ChangeKind.Removed),
            new PropertyChange("Items", null, after, ChangeKind.Added));
    }

    [Fact]
    public void Patch_SetBecomesNull_ReportsOneModifiedRowForTheMember()
    {
        var destinationTags = new HashSet<string> { "x" };

        var diff = Patch(
            new MaybeTagged { Tags = null },
            new MaybeTagged { Tags = destinationTags });

        diff.Changes.Should().Equal(new PropertyChange("Tags", destinationTags, null, ChangeKind.Modified));
    }

    [Fact]
    public void Patch_SetBecomesNonNull_ReportsOneModifiedRowForTheMember()
    {
        var diff = Patch(
            new MaybeTagged { Tags = ["x"] },
            new MaybeTagged { Tags = null });

        var change = diff.Changes.Should().ContainSingle().Which;
        change.PropertyName.Should().Be("Tags");
        change.From.Should().BeNull();
        change.To.Should().BeEquivalentTo(new[] { "x" });
        change.Kind.Should().Be(ChangeKind.Modified);
    }

    [Fact]
    public void Patch_InterfaceMemberSetBecomesList_ReportsOneModifiedRow()
    {
        var destinationItems = new HashSet<string> { "x" };

        var diff = Patch(
            new Shown { Items = new List<string> { "x" } },
            new Shown { Items = destinationItems });

        var change = diff.Changes.Should().ContainSingle().Which;
        change.PropertyName.Should().Be("Items");
        change.From.Should().BeSameAs(destinationItems);
        change.To.Should().BeAssignableTo<List<string>>();
        change.Kind.Should().Be(ChangeKind.Modified);
    }

    [Fact]
    public void Patch_ReadOnlySetOnlyMember_SwapReportsRemovedAndAdded()
    {
        var diff = Patch(
            new Frozen { Tags = new ReadOnlyOnlySet("x") },
            new Frozen { Tags = new ReadOnlyOnlySet("y") });

        diff.Changes.Should().Equal(
            new PropertyChange("Tags", "y", null, ChangeKind.Removed),
            new PropertyChange("Tags", null, "x", ChangeKind.Added));
    }

    [Fact]
    public void Patch_IgnoreCaseSetElementRecased_ReportsRemovedAndAdded()
    {
        var diff = Patch(
            new CaseInsensitive { Tags = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "a" } },
            new CaseInsensitive { Tags = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "A" } });

        diff.Changes.Should().Equal(
            new PropertyChange("Tags", "A", null, ChangeKind.Removed),
            new PropertyChange("Tags", null, "a", ChangeKind.Added));
    }

    [Fact]
    public void Patch_NestedSetGrows_ReportsAddedAtNestedPath()
    {
        var diff = Patch(
            new Cart { Items = [new Tagged { Tags = ["x", "y"] }] },
            new Cart { Items = [new Tagged { Tags = ["x"] }] });

        diff.Changes.Should().Equal(new PropertyChange("Items[0].Tags", null, "y", ChangeKind.Added));
    }

    [Fact]
    public void Patch_SetSubclassWithOwnProperty_ComparesElementsOnly()
    {
        var diff = Patch(
            new Labelled { Tags = new LabelledSet("x", "y") { Label = "new" } },
            new Labelled { Tags = new LabelledSet("x") { Label = "old" } });

        diff.Changes.Should().Equal(new PropertyChange("Tags", null, "y", ChangeKind.Added));
    }

    private sealed class Tagged
    {
        public HashSet<string> Tags { get; set; } = new();
    }

    private sealed class MaybeTagged
    {
        public HashSet<string>? Tags { get; set; }
    }

    private sealed class Ranked
    {
        public SortedSet<int> Scores { get; set; } = new();
    }

    private sealed class Item
    {
        public string Name { get; set; } = "";
    }

    private sealed class Shelf
    {
        public HashSet<Item> Items { get; set; } = new();
    }

    private sealed class Shown
    {
        public IEnumerable<string> Items { get; set; } = [];
    }

    private sealed class ReadOnlyOnlySet(params string[] items) : IReadOnlySet<string>
    {
        private readonly HashSet<string> _items = new(items);

        public int Count => _items.Count;

        public bool Contains(string item) => _items.Contains(item);

        public bool IsProperSubsetOf(IEnumerable<string> other) => _items.IsProperSubsetOf(other);

        public bool IsProperSupersetOf(IEnumerable<string> other) => _items.IsProperSupersetOf(other);

        public bool IsSubsetOf(IEnumerable<string> other) => _items.IsSubsetOf(other);

        public bool IsSupersetOf(IEnumerable<string> other) => _items.IsSupersetOf(other);

        public bool Overlaps(IEnumerable<string> other) => _items.Overlaps(other);

        public bool SetEquals(IEnumerable<string> other) => _items.SetEquals(other);

        public IEnumerator<string> GetEnumerator() => _items.GetEnumerator();

        System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => GetEnumerator();
    }

    private sealed class Frozen
    {
        public ReadOnlyOnlySet Tags { get; set; } = new();
    }

    private sealed class CaseInsensitive
    {
        public HashSet<string> Tags { get; set; } = new();
    }

    private sealed class Cart
    {
        public List<Tagged> Items { get; set; } = new();
    }

    private sealed class LabelledSet : HashSet<string>
    {
        public LabelledSet()
        {
        }

        public LabelledSet(params string[] items)
            : base(items)
        {
        }

        public string Label { get; set; } = "";
    }

    private sealed class Labelled
    {
        public LabelledSet Tags { get; set; } = new();
    }
}
