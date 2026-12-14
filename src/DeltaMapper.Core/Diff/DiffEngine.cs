using System.Collections;
using System.Collections.Frozen;
using System.Diagnostics;
using System.Globalization;
using DeltaMapper.Planning;
using DeltaMapper.Runtime;

namespace DeltaMapper.Diff;

/// <summary>Compares before and after property snapshots, recursing into complex values by dot-notation key.</summary>
internal static class DiffEngine
{
    private static readonly FrozenSet<Type> ValueComparedTypes = new[]
    {
        typeof(string),
        typeof(decimal),
        typeof(Int128),
        typeof(UInt128),
        typeof(Half),
        typeof(DateTime),
        typeof(DateTimeOffset),
        typeof(TimeSpan),
        typeof(DateOnly),
        typeof(TimeOnly),
        typeof(Guid),
    }.ToFrozenSet();

    /// <summary>Value-compared: primitives, enums and the types in <see cref="ValueComparedTypes"/>.</summary>
    internal static bool IsSimpleType(Type type)
    {
        var t = Nullable.GetUnderlyingType(type) ?? type;
        return t.IsPrimitive || t.IsEnum || ValueComparedTypes.Contains(t);
    }

    /// <summary>Compares two root snapshots and emits a <see cref="PropertyChange"/> for each difference.</summary>
    /// <param name="before">The snapshot of the root before the patch.</param>
    /// <param name="after">The snapshot of the root after the patch.</param>
    /// <param name="beforeRoot">The root object before the patch; it is not compared again by its properties.</param>
    /// <param name="afterRoot">The root object after the patch; it is not compared again by its properties.</param>
    /// <remarks>Properties that are null in both are skipped; complex values are compared recursively.</remarks>
    internal static List<PropertyChange> Compare(Snapshot before, Snapshot after, object beforeRoot, object afterRoot)
    {
        var run = new DiffRun(beforeRoot, afterRoot);
        CompareMembers(before, after, string.Empty, run);
        return run.Changes;
    }

    /// <summary>Compares the members of two snapshots, by position for one layout and by name otherwise.</summary>
    private static void CompareMembers(Snapshot before, Snapshot after, string prefix, DiffRun run)
    {
        var sameLayout = before.SharesLayoutWith(after);

        for (var position = 0; position < before.Count; position++)
        {
            var name = before.NameAt(position);
            var afterValue = sameLayout ? after.ValueAt(position) : after.ValueOf(name);
            var declared = sameLayout ? before.SimplicityAt(position) : DeclaredSimplicity.Undecided;
            CompareValue(prefix + name, before.ValueAt(position), afterValue, run, declared);
        }
    }

    /// <summary>Compares one value present on both sides and adds its changes, recursing by its kind.</summary>
    /// <param name="path">The path of the value in the diff.</param>
    /// <param name="before">The value before the patch.</param>
    /// <param name="after">The value after the patch.</param>
    /// <param name="run">The changes found so far and the object pairs being compared above this value.</param>
    /// <param name="declared">What the declared type says; undecided for a collection entry.</param>
    private static void CompareValue(
        string path,
        object? before,
        object? after,
        DiffRun run,
        DeclaredSimplicity declared)
    {
        if (before is null && after is null)
            return;

        if (before is null || after is null)
        {
            run.Changes.Add(new PropertyChange(path, before, after, ChangeKind.Modified));
            return;
        }

        if (ReferenceEquals(before, after))
            return;

        if (IsSimpleValue(before, declared))
        {
            if (!Equals(before, after))
                run.Changes.Add(new PropertyChange(path, before, after, ChangeKind.Modified));
            return;
        }

        var kind = CollectionKinds.Of(before);
        if (kind != CollectionKinds.Of(after))
        {
            run.Changes.Add(new PropertyChange(path, before, after, ChangeKind.Modified));
            return;
        }

        if (!run.Enter(before, after, kind, path))
            return;

        CompareComplexValue(path, before, after, kind, run);
        run.Leave();
    }

    /// <summary>Tells whether the value is compared by <c>Equals</c>, asking its runtime type only if needed.</summary>
    private static bool IsSimpleValue(object value, DeclaredSimplicity declared) => declared switch
    {
        DeclaredSimplicity.Simple => true,
        DeclaredSimplicity.Complex => false,
        _ => IsSimpleType(value.GetType()),
    };

    /// <summary>Compares a non-null, non-simple pair of one kind in the way of that kind.</summary>
    private static void CompareComplexValue(string path, object before, object after, CollectionKind kind, DiffRun run)
    {
        switch (kind)
        {
            case CollectionKind.MultiDimensional:
                CompareMultiDimensionalArrays((Array)before, (Array)after, path, run);
                break;
            case CollectionKind.Positional:
                CompareCollection(AsList((IEnumerable)before), AsList((IEnumerable)after), path, run);
                break;
            case CollectionKind.Dictionary:
                CompareDictionary((IDictionary)before, (IDictionary)after, path, run);
                break;
            case CollectionKind.Set:
                CompareSet((IEnumerable)before, (IEnumerable)after, path, run);
                break;
            case CollectionKind.Properties:
                CompareObjects(before, after, path, run);
                break;
            default:
                throw new UnreachableException();
        }
    }

    /// <summary>Compares two objects by their properties, each read through the layout of its own type.</summary>
    private static void CompareObjects(object before, object after, string path, DiffRun run)
    {
        var beforeSnapshot = SnapshotLayout.For(before.GetType()).Read(before);
        var afterSnapshot = SnapshotLayout.For(after.GetType()).Read(after);
        CompareMembers(beforeSnapshot, afterSnapshot, path + ".", run);
    }

    /// <summary>Compares two lists element by element by index; extra items are Added or Removed.</summary>
    private static void CompareCollection(IList before, IList after, string path, DiffRun run)
    {
        var shared = Math.Min(before.Count, after.Count);

        for (var i = 0; i < shared; i++)
            CompareValue(EntryPath(path, i), before[i], after[i], run, DeclaredSimplicity.Undecided);

        // Items added (after is longer)
        for (var i = shared; i < after.Count; i++)
            run.Changes.Add(new PropertyChange(EntryPath(path, i), null, after[i], ChangeKind.Added));

        // Items removed (before was longer)
        for (var i = shared; i < before.Count; i++)
            run.Changes.Add(new PropertyChange(EntryPath(path, i), before[i], null, ChangeKind.Removed));
    }

    /// <summary>Gets the sequence as a list, enumerating it once when it is not one.</summary>
    private static IList AsList(IEnumerable sequence) => sequence as IList ?? sequence.Cast<object?>().ToList();

    /// <summary>Compares same-shape arrays element by element at <c>Member[i,j]</c>; others are one change.</summary>
    private static void CompareMultiDimensionalArrays(Array before, Array after, string path, DiffRun run)
    {
        if (HaveSameShape(before, after))
            CompareArrayElements(before, after, path, run);
        else
            run.Changes.Add(new PropertyChange(path, before, after, ChangeKind.Modified));
    }

    /// <summary>Compares two same-shape arrays element by element in row-major order.</summary>
    private static void CompareArrayElements(Array before, Array after, string path, DiffRun run)
    {
        var indices = new int[before.Rank];
        var afterItems = after.GetEnumerator();
        foreach (var beforeItem in before)
        {
            afterItems.MoveNext();
            var entryPath = EntryPath(path, FormatIndices(indices));
            CompareValue(entryPath, beforeItem, afterItems.Current, run, DeclaredSimplicity.Undecided);
            Advance(indices, before);
        }
    }

    /// <summary>Formats the indices of an array element as <c>i,j</c>, with the invariant culture.</summary>
    private static string FormatIndices(int[] indices)
        => string.Join(',', indices.Select(index => index.ToString(CultureInfo.InvariantCulture)));

    /// <summary>Tells whether two arrays have the same rank and the same length in every dimension.</summary>
    private static bool HaveSameShape(Array first, Array second)
    {
        if (first.Rank != second.Rank)
            return false;

        for (var dimension = 0; dimension < first.Rank; dimension++)
        {
            if (first.GetLength(dimension) != second.GetLength(dimension))
                return false;
        }

        return true;
    }

    /// <summary>Moves the indices to the next element in row-major order, the order an array enumerates in.</summary>
    private static void Advance(int[] indices, Array array)
    {
        for (var dimension = indices.Length - 1; dimension >= 0; dimension--)
        {
            indices[dimension]++;
            if (indices[dimension] < array.GetLength(dimension))
                return;

            indices[dimension] = 0;
        }
    }

    /// <summary>Compares two dictionaries by key, paired by <c>Equals</c>; the rest are Added or Removed.</summary>
    private static void CompareDictionary(IDictionary before, IDictionary after, string path, DiffRun run)
    {
        var beforeKeys = new HashSet<object>(before.Keys.Cast<object>());
        var afterEntries = new Dictionary<object, object?>();
        foreach (DictionaryEntry entry in after)
            afterEntries[entry.Key] = entry.Value;

        foreach (DictionaryEntry entry in before)
        {
            var entryPath = EntryPath(path, entry.Key);
            if (afterEntries.TryGetValue(entry.Key, out var afterValue))
                CompareValue(entryPath, entry.Value, afterValue, run, DeclaredSimplicity.Undecided);
            else
                run.Changes.Add(new PropertyChange(entryPath, entry.Value, null, ChangeKind.Removed));
        }

        foreach (DictionaryEntry entry in after)
        {
            if (!beforeKeys.Contains(entry.Key))
                run.Changes.Add(new PropertyChange(EntryPath(path, entry.Key), null, entry.Value, ChangeKind.Added));
        }
    }

    /// <summary>Compares two sets by <c>Equals</c> membership; an element in one only is Removed or Added.</summary>
    private static void CompareSet(IEnumerable before, IEnumerable after, string path, DiffRun run)
    {
        var beforeItems = new HashSet<object?>(before.Cast<object?>());
        var afterItems = new HashSet<object?>(after.Cast<object?>());

        foreach (var item in beforeItems.Where(item => !afterItems.Contains(item)))
            run.Changes.Add(new PropertyChange(path, item, null, ChangeKind.Removed));

        foreach (var item in afterItems.Where(item => !beforeItems.Contains(item)))
            run.Changes.Add(new PropertyChange(path, null, item, ChangeKind.Added));
    }

    /// <summary>Builds the path of an entry: <c>Member[0]</c> for a position, <c>Member[key]</c> for a key.</summary>
    private static string EntryPath(string path, object entry)
        => string.Create(CultureInfo.InvariantCulture, $"{path}[{entry}]");

    /// <summary>The changes of one comparison and the object pairs being compared above the current value.</summary>
    /// <param name="rootBefore">The root before the patch; the root pair is on the path from the start.</param>
    /// <param name="rootAfter">The root after the patch; the root pair is compared by its properties.</param>
    private sealed class DiffRun(object rootBefore, object rootAfter)
    {
        private List<ObjectPair>? _nested;

        /// <summary>Gets the changes found so far.</summary>
        internal List<PropertyChange> Changes { get; } = new();

        /// <summary>The pairs being compared above the current value, created when the first is added.</summary>
        private List<ObjectPair> Nested => _nested ??= new();

        /// <summary>Adds the pair to the path, unless it is already being compared the same way above.</summary>
        /// <returns>True when the pair was added; false when it is already on the path.</returns>
        /// <exception cref="DeltaMapperException">The stack is too low to go deeper.</exception>
        internal bool Enter(object before, object after, CollectionKind kind, string path)
        {
            StackHeadroom.EnsureForDiff(rootBefore, path);
            var pair = new ObjectPair(before, after, kind);
            if (IsRoot(before, after, kind) || (_nested?.Contains(pair) ?? false))
                return false;

            Nested.Add(pair);
            return true;
        }

        /// <summary>Removes the innermost pair from the path.</summary>
        internal void Leave() => Nested.RemoveAt(Nested.Count - 1);

        /// <summary>True for the root pair compared by its properties, which is on the path from the start.</summary>
        private bool IsRoot(object before, object after, CollectionKind kind)
            => kind == CollectionKind.Properties
                && ReferenceEquals(before, rootBefore)
                && ReferenceEquals(after, rootAfter);
    }

    /// <summary>Two values compared as a pair; equal for the same instances compared the same way.</summary>
    private readonly struct ObjectPair(object before, object after, CollectionKind kind) : IEquatable<ObjectPair>
    {
        private readonly object _before = before;
        private readonly object _after = after;
        private readonly CollectionKind _kind = kind;

        /// <inheritdoc/>
        public bool Equals(ObjectPair other)
            => ReferenceEquals(_before, other._before)
                && ReferenceEquals(_after, other._after)
                && _kind == other._kind;
    }
}
