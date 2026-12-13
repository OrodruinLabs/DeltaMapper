using System.Dynamic;
using FluentAssertions;
using Xunit;
using static DeltaMapper.UnitTests.PatchTestKit;

namespace DeltaMapper.UnitTests;

public class PatchEnumerableTests
{
    [Fact]
    public void Patch_QueueElementChanged_ReportsModifiedEntryAtPosition()
    {
        var diff = Patch(
            new Pending { Q = new Queue<int>([7, 2]) },
            new Pending { Q = new Queue<int>([1, 2]) });

        diff.Changes.Should().ContainSingle()
            .Which.Should().Be(new PropertyChange("Q[0]", 1, 7, ChangeKind.Modified));
    }

    [Fact]
    public void Patch_QueueGrows_ReportsAddedEntryAtPosition()
    {
        var diff = Patch(
            new Pending { Q = new Queue<int>([1, 2]) },
            new Pending { Q = new Queue<int>([1]) });

        diff.Changes.Should().ContainSingle()
            .Which.Should().Be(new PropertyChange("Q[1]", null, 2, ChangeKind.Added));
    }

    [Fact]
    public void Patch_StackGrows_ReportsPositionsInEnumerationOrderAndNoCountRow()
    {
        var diff = Patch(
            new Pile { S = new Stack<int>([1, 2, 3]) },
            new Pile { S = new Stack<int>([1, 2]) });

        diff.Changes.Should().Equal(
            new PropertyChange("S[0]", 2, 3, ChangeKind.Modified),
            new PropertyChange("S[1]", 1, 2, ChangeKind.Modified),
            new PropertyChange("S[2]", null, 1, ChangeKind.Added));
    }

    [Fact]
    public void Patch_KeyCollectionGrows_ReportsAddedEntryAtPosition()
    {
        var diff = Patch(
            new KeyHolder { Keys = new Dictionary<string, int> { ["a"] = 1, ["b"] = 2 }.Keys },
            new KeyHolder { Keys = new Dictionary<string, int> { ["a"] = 1 }.Keys });

        diff.Changes.Should().ContainSingle()
            .Which.Should().Be(new PropertyChange("Keys[1]", null, "b", ChangeKind.Added));
    }

    [Fact]
    public void Patch_LazySequenceMember_IsNotEnumeratedAndReportsNothing()
    {
        var enumerations = new Counter();

        var diff = Patch(
            new Lazy { Numbers = Counted(enumerations, 1, 2, 3) },
            new Lazy { Numbers = Counted(enumerations, 1, 2) });

        enumerations.Count.Should().Be(0);
        diff.HasChanges.Should().BeFalse();
    }

    [Fact]
    public void Patch_CustomCollectionChanged_EnumeratesEachSideOnceAndReportsPosition()
    {
        var source = new CountedCollection(1, 7);
        var destination = new CountedCollection(1, 2);

        var diff = Patch(new Custom { C = source }, new Custom { C = destination });

        diff.Changes.Should().Equal(new PropertyChange("C[1]", 2, 7, ChangeKind.Modified));
        source.Enumerations.Should().Be(1);
        destination.Enumerations.Should().Be(1);
    }

    [Fact]
    public void Patch_SameCollectionInstanceOnBothSides_IsNotEnumerated()
    {
        var shared = new CountedCollection(1, 2);
        var cfg = MapperConfiguration.Create(c => c.AddProfile<IgnoreCollectionProfile>());

        var diff = cfg.CreateMapper().Patch(new Custom { C = new CountedCollection(9) }, new Custom { C = shared });

        diff.HasChanges.Should().BeFalse();
        shared.Enumerations.Should().Be(0);
    }

    [Fact]
    public void Patch_QueueSubclassWithOwnProperty_ComparesEntriesOnly()
    {
        var diff = Patch(
            new LabelledHolder { Q = new LabelledQueue([2]) { Label = "new" } },
            new LabelledHolder { Q = new LabelledQueue([1]) { Label = "old" } });

        diff.Changes.Should().Equal(new PropertyChange("Q[0]", 1, 2, ChangeKind.Modified));
    }

    [Fact]
    public void Patch_ListOfListsGrows_ReportsAddedEntryAtBothPositions()
    {
        var diff = Patch(
            new Rows { M = [[1, 2, 3]] },
            new Rows { M = [[1, 2]] });

        diff.Changes.Should().ContainSingle()
            .Which.Should().Be(new PropertyChange("M[0][2]", null, 3, ChangeKind.Added));
    }

    [Fact]
    public void Patch_ListOfListsElementChanged_ReportsModifiedAtBothPositions()
    {
        var diff = Patch(
            new Rows { M = [[1, 3]] },
            new Rows { M = [[1, 2]] });

        diff.Changes.Should().ContainSingle()
            .Which.Should().Be(new PropertyChange("M[0][1]", 2, 3, ChangeKind.Modified));
    }

    [Fact]
    public void Patch_ListOfDictionariesValueChanged_ReportsModifiedAtPositionAndKey()
    {
        var diff = Patch(
            new Maps { M = [new() { ["x"] = 2 }] },
            new Maps { M = [new() { ["x"] = 1 }] });

        diff.Changes.Should().ContainSingle()
            .Which.Should().Be(new PropertyChange("M[0][x]", 1, 2, ChangeKind.Modified));
    }

    [Fact]
    public void Patch_TypeImplementingOnlyReadOnlyCollection_ReportsModifiedEntryAtPosition()
    {
        var diff = Patch(
            new Snapshot { Items = new ReadOnlyOnly(1, 7) },
            new Snapshot { Items = new ReadOnlyOnly(1, 2) });

        diff.Changes.Should().Equal(new PropertyChange("Items[1]", 2, 7, ChangeKind.Modified));
    }

    [Fact]
    public void Patch_QueueAndListOnOneSequenceMember_ComparesThemByPosition()
    {
        var diff = Patch(
            new Lazy { Numbers = new Queue<int>([7, 2]) },
            new Lazy { Numbers = new List<int> { 1, 2 } });

        diff.Changes.Should().Equal(new PropertyChange("Numbers[0]", 1, 7, ChangeKind.Modified));
    }

    [Fact]
    public void Patch_ListBecomesDictionaryOnObjectMember_ReportsOneModifiedRowForTheMember()
    {
        var before = new List<int> { 1 };
        var after = new Dictionary<string, int> { ["a"] = 1 };

        var diff = Patch(new Boxed { Value = after }, new Boxed { Value = before });

        diff.Changes.Should().Equal(new PropertyChange("Value", before, after, ChangeKind.Modified));
    }

    [Fact]
    public void Patch_ListBecomesObjectOnObjectMember_ReportsOneModifiedRowForTheMember()
    {
        var before = new List<int> { 1 };
        var after = new Item { Name = "a" };

        var diff = Patch(new Boxed { Value = after }, new Boxed { Value = before });

        diff.Changes.Should().Equal(new PropertyChange("Value", before, after, ChangeKind.Modified));
    }

    [Fact]
    public void Patch_ReadOnlyDictionaryOnlyMember_ComparesItsPropertiesAsIn131()
    {
        var diff = Patch(
            new Lookup { Map = new ReadOnlyMap(("a", 1), ("b", 2)) },
            new Lookup { Map = new ReadOnlyMap(("a", 1)) });

        diff.Changes.Select(change => change.PropertyName).Should()
            .Contain("Map.Count").And.NotContain(name => name.StartsWith("Map["));
    }

    [Fact]
    public void Patch_GenericDictionaryOnlyMember_ComparesItsPropertiesAsIn131()
    {
        dynamic source = new ExpandoObject();
        source.Name = "new";
        dynamic destination = new ExpandoObject();
        destination.Name = "old";

        var diff = Patch(new Dynamic { Bag = source }, new Dynamic { Bag = destination });

        diff.HasChanges.Should().BeFalse();
    }

    private sealed class Snapshot
    {
        public ReadOnlyOnly Items { get; set; } = new();
    }

    private sealed class ReadOnlyOnly(params int[] items) : IReadOnlyCollection<int>
    {
        public int Count => items.Length;

        public IEnumerator<int> GetEnumerator() => ((IEnumerable<int>)items).GetEnumerator();

        System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => GetEnumerator();
    }

    private sealed class Boxed
    {
        public object? Value { get; set; }
    }

    private sealed class Item
    {
        public string Name { get; set; } = "";
    }

    private sealed class Lookup
    {
        public ReadOnlyMap Map { get; set; } = new();
    }

    private sealed class ReadOnlyMap(params (string Key, int Value)[] entries) : IReadOnlyDictionary<string, int>
    {
        private readonly Dictionary<string, int> _entries = entries.ToDictionary(e => e.Key, e => e.Value);

        public int Count => _entries.Count;

        public IEnumerable<string> Keys => _entries.Keys;

        public IEnumerable<int> Values => _entries.Values;

        public int this[string key] => _entries[key];

        public bool ContainsKey(string key) => _entries.ContainsKey(key);

        public bool TryGetValue(string key, out int value) => _entries.TryGetValue(key, out value);

        public IEnumerator<KeyValuePair<string, int>> GetEnumerator() => _entries.GetEnumerator();

        System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => GetEnumerator();
    }

    private sealed class Dynamic
    {
        public ExpandoObject Bag { get; set; } = new();
    }

    private sealed class Pending
    {
        public Queue<int> Q { get; set; } = new();
    }

    private sealed class Pile
    {
        public Stack<int> S { get; set; } = new();
    }

    private sealed class KeyHolder
    {
        public Dictionary<string, int>.KeyCollection Keys { get; set; } = new Dictionary<string, int>().Keys;
    }

    private sealed class Lazy
    {
        public IEnumerable<int> Numbers { get; set; } = [];
    }

    private sealed class LabelledQueue : Queue<int>
    {
        public LabelledQueue()
        {
        }

        public LabelledQueue(IEnumerable<int> items)
            : base(items)
        {
        }

        public string Label { get; set; } = "";
    }

    private sealed class LabelledHolder
    {
        public LabelledQueue Q { get; set; } = new();
    }

    private sealed class Rows
    {
        public List<List<int>> M { get; set; } = new();
    }

    private sealed class Maps
    {
        public List<Dictionary<string, int>> M { get; set; } = new();
    }

    private static IEnumerable<int> Counted(Counter enumerations, params int[] items)
    {
        enumerations.Count++;
        foreach (var item in items)
            yield return item;
    }

    private sealed class Counter
    {
        public int Count { get; set; }
    }

    private sealed class CountedCollection(params int[] items) : ICollection<int>
    {
        private readonly List<int> _items = [.. items];

        public int Enumerations { get; private set; }

        public int Count => _items.Count;

        public bool IsReadOnly => true;

        public IEnumerator<int> GetEnumerator()
        {
            Enumerations++;
            return _items.GetEnumerator();
        }

        System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => GetEnumerator();

        public void Add(int item) => _items.Add(item);

        public void Clear() => _items.Clear();

        public bool Contains(int item) => _items.Contains(item);

        public void CopyTo(int[] array, int arrayIndex) => _items.CopyTo(array, arrayIndex);

        public bool Remove(int item) => _items.Remove(item);
    }

    private sealed class Custom
    {
        public CountedCollection C { get; set; } = new();
    }

    private sealed class IgnoreCollectionProfile : Profile
    {
        public IgnoreCollectionProfile() => CreateMap<Custom, Custom>().ForMember(d => d.C, o => o.Ignore());
    }
}
