using System.Collections;
using System.Collections.Frozen;
using System.Diagnostics;
using System.Globalization;
using System.Reflection;
using DeltaMapper.Planning;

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
    internal static List<PropertyChange> Compare(
        Dictionary<string, object?> before,
        Dictionary<string, object?> after,
        object beforeRoot,
        object afterRoot)
    {
        var run = new DiffRun();
        run.Enter(beforeRoot, afterRoot, CollectionKind.Properties);
        CompareMembers(before, after, string.Empty, run);
        return run.Changes;
    }

    /// <summary>Compares the members of two snapshots by name, prefixing each path.</summary>
    private static void CompareMembers(
        Dictionary<string, object?> before,
        Dictionary<string, object?> after,
        string prefix,
        DiffRun run)
    {
        foreach (var key in before.Keys)
        {
            after.TryGetValue(key, out var afterValue);
            CompareValue(prefix + key, before[key], afterValue, run);
        }
    }

    /// <summary>Compares one value present on both sides and adds its changes, recursing by its kind.</summary>
    /// <param name="path">The path of the value in the diff.</param>
    /// <param name="before">The value before the patch.</param>
    /// <param name="after">The value after the patch.</param>
    /// <param name="run">The changes found so far and the object pairs being compared above this value.</param>
    private static void CompareValue(string path, object? before, object? after, DiffRun run)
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

        if (IsSimpleType(before.GetType()))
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

        if (!run.Enter(before, after, kind))
            return;

        CompareComplexValue(path, before, after, kind, run);
        run.Leave();
    }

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
                CompareMembers(Snapshot(before), Snapshot(after), path + ".", run);
                break;
            default:
                throw new UnreachableException();
        }
    }

    /// <summary>Compares two lists element by element by index; extra items are Added or Removed.</summary>
    private static void CompareCollection(IList before, IList after, string path, DiffRun run)
    {
        var shared = Math.Min(before.Count, after.Count);

        for (var i = 0; i < shared; i++)
            CompareValue(EntryPath(path, i), before[i], after[i], run);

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
            CompareValue(entryPath, beforeItem, afterItems.Current, run);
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
                CompareValue(entryPath, entry.Value, afterValue, run);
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

    /// <summary>Snapshots the target's readable public properties, indexers excluded; it does not recurse.</summary>
    internal static Dictionary<string, object?> Snapshot(object target)
        => Snapshot(TypeInspection.CachedMatchableProperties(target.GetType()), target);

    /// <summary>Snapshots the given properties of the target by name; it does not recurse.</summary>
    internal static Dictionary<string, object?> Snapshot(PropertyInfo[] properties, object target)
    {
        var snapshot = new Dictionary<string, object?>(properties.Length);

        foreach (var property in properties)
            snapshot[property.Name] = property.GetValue(target);

        return snapshot;
    }

    /// <summary>The changes of one comparison and the object pairs being compared above the current value.</summary>
    private sealed class DiffRun
    {
        private readonly List<ObjectPair> _path = new();

        /// <summary>Gets the changes found so far.</summary>
        internal List<PropertyChange> Changes { get; } = new();

        /// <summary>Adds the pair to the path, unless it is already being compared the same way above.</summary>
        /// <returns>True when the pair was added; false when it is already on the path.</returns>
        internal bool Enter(object before, object after, CollectionKind kind)
        {
            var pair = new ObjectPair(before, after, kind);
            if (_path.Contains(pair))
                return false;

            _path.Add(pair);
            return true;
        }

        /// <summary>Removes the innermost pair from the path.</summary>
        internal void Leave() => _path.RemoveAt(_path.Count - 1);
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
