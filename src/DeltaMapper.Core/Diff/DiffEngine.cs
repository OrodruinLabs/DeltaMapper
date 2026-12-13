using System.Collections;
using System.Diagnostics;
using System.Globalization;
using DeltaMapper.Planning;

namespace DeltaMapper.Diff;

/// <summary>Compares before and after property snapshots, recursing into complex values by dot-notation key.</summary>
internal static class DiffEngine
{
    /// <summary>Types compared by value: primitives, string, decimal, date types, Guid, enums and nullables.</summary>
    internal static bool IsSimpleType(Type type)
    {
        var t = Nullable.GetUnderlyingType(type) ?? type;
        return t.IsPrimitive
            || t.IsEnum
            || t == typeof(string)
            || t == typeof(decimal)
            || t == typeof(DateTime)
            || t == typeof(DateTimeOffset)
            || t == typeof(Guid);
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
        run.Enter(beforeRoot, afterRoot, Comparison.Properties);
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
            CompareValue(prefix + key, before[key], afterValue, run, collectionsByProperties: false);
        }
    }

    /// <summary>Compares one value present on both sides and adds its changes, recursing by its kind.</summary>
    /// <param name="path">The path of the value in the diff.</param>
    /// <param name="before">The value before the patch.</param>
    /// <param name="after">The value after the patch.</param>
    /// <param name="run">The changes found so far and the object pairs being compared above this value.</param>
    /// <param name="collectionsByProperties">True for a list element: compared by its properties, as in 1.3.1.</param>
    private static void CompareValue(
        string path,
        object? before,
        object? after,
        DiffRun run,
        bool collectionsByProperties)
    {
        if (before is null && after is null)
            return;

        if (before is null || after is null)
        {
            run.Changes.Add(new PropertyChange(path, before, after, ChangeKind.Modified));
            return;
        }

        if (IsSimpleType(before.GetType()))
        {
            if (!Equals(before, after))
                run.Changes.Add(new PropertyChange(path, before, after, ChangeKind.Modified));
            return;
        }

        var comparison = ChooseComparison(before, after, collectionsByProperties);
        if (!run.Enter(before, after, comparison))
            return;

        CompareComplexValue(path, before, after, comparison, run);
        run.Leave();
    }

    /// <summary>Chooses how a pair is compared: as a grid, a list, a dictionary or by properties.</summary>
    private static Comparison ChooseComparison(object before, object after, bool collectionsByProperties)
    {
        if (collectionsByProperties)
            return Comparison.Properties;
        if (IsMultiDimensional(before) || IsMultiDimensional(after))
            return Comparison.MultiDimensional;
        if (before is IList && after is IList)
            return Comparison.List;
        if (before is IDictionary && after is IDictionary)
            return Comparison.Dictionary;

        return Comparison.Properties;
    }

    /// <summary>Compares a non-null, non-simple pair in the chosen way.</summary>
    private static void CompareComplexValue(
        string path,
        object before,
        object after,
        Comparison comparison,
        DiffRun run)
    {
        switch (comparison)
        {
            case Comparison.MultiDimensional:
                CompareMultiDimensionalArrays(before, after, path, run);
                break;
            case Comparison.List:
                CompareCollection((IList)before, (IList)after, path, run);
                break;
            case Comparison.Dictionary:
                CompareDictionary((IDictionary)before, (IDictionary)after, path, run);
                break;
            case Comparison.Properties:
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
            CompareValue(EntryPath(path, i), before[i], after[i], run, collectionsByProperties: true);

        // Items added (after is longer)
        for (var i = shared; i < after.Count; i++)
            run.Changes.Add(new PropertyChange(EntryPath(path, i), null, after[i], ChangeKind.Added));

        // Items removed (before was longer)
        for (var i = shared; i < before.Count; i++)
            run.Changes.Add(new PropertyChange(EntryPath(path, i), before[i], null, ChangeKind.Removed));
    }

    /// <summary>Tells whether the value is an array of rank two or more.</summary>
    private static bool IsMultiDimensional(object value) => value is Array { Rank: > 1 };

    /// <summary>Compares same-shape arrays element by element at <c>Member[i,j]</c>; others are one change.</summary>
    private static void CompareMultiDimensionalArrays(object before, object after, string path, DiffRun run)
    {
        if (before is Array beforeArray && after is Array afterArray && HaveSameShape(beforeArray, afterArray))
            CompareArrayElements(beforeArray, afterArray, path, run);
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
            CompareValue(entryPath, beforeItem, afterItems.Current, run, collectionsByProperties: false);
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
                CompareValue(entryPath, entry.Value, afterValue, run, collectionsByProperties: false);
            else
                run.Changes.Add(new PropertyChange(entryPath, entry.Value, null, ChangeKind.Removed));
        }

        foreach (DictionaryEntry entry in after)
        {
            if (!beforeKeys.Contains(entry.Key))
                run.Changes.Add(new PropertyChange(EntryPath(path, entry.Key), null, entry.Value, ChangeKind.Added));
        }
    }

    /// <summary>Builds the path of an entry: <c>Member[0]</c> for a position, <c>Member[key]</c> for a key.</summary>
    private static string EntryPath(string path, object entry)
        => string.Create(CultureInfo.InvariantCulture, $"{path}[{entry}]");

    /// <summary>Snapshots the target's readable public properties, indexers excluded; it does not recurse.</summary>
    internal static Dictionary<string, object?> Snapshot(object target)
    {
        var props = TypeInspection.MatchableProperties(target.GetType());
        var snapshot = new Dictionary<string, object?>(props.Length);

        foreach (var prop in props)
            snapshot[prop.Name] = prop.GetValue(target);

        return snapshot;
    }

    /// <summary>How a pair of objects is compared; the same pair compared a different way is not a cycle.</summary>
    private enum Comparison
    {
        Properties,
        MultiDimensional,
        List,
        Dictionary,
    }

    /// <summary>The changes of one comparison and the object pairs being compared above the current value.</summary>
    private sealed class DiffRun
    {
        private readonly List<ObjectPair> _path = new();

        /// <summary>Gets the changes found so far.</summary>
        internal List<PropertyChange> Changes { get; } = new();

        /// <summary>Adds the pair to the path, unless it is already being compared the same way above.</summary>
        /// <returns>True when the pair was added; false when it is already on the path.</returns>
        internal bool Enter(object before, object after, Comparison comparison)
        {
            var pair = new ObjectPair(before, after, comparison);
            if (_path.Contains(pair))
                return false;

            _path.Add(pair);
            return true;
        }

        /// <summary>Removes the innermost pair from the path.</summary>
        internal void Leave() => _path.RemoveAt(_path.Count - 1);
    }

    /// <summary>Two values compared as a pair; equal for the same instances compared the same way.</summary>
    private readonly struct ObjectPair(object before, object after, Comparison comparison) : IEquatable<ObjectPair>
    {
        private readonly object _before = before;
        private readonly object _after = after;
        private readonly Comparison _comparison = comparison;

        /// <inheritdoc/>
        public bool Equals(ObjectPair other)
            => ReferenceEquals(_before, other._before)
                && ReferenceEquals(_after, other._after)
                && _comparison == other._comparison;
    }
}
