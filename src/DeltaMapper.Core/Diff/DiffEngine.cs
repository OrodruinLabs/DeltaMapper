using System.Collections;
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
    /// <param name="beforeRoot">The root object before the patch; a back-reference to it is not compared again.</param>
    /// <param name="afterRoot">The root object after the patch; a back-reference to it is not compared again.</param>
    /// <remarks>Properties that are null in both are skipped; complex values are compared recursively.</remarks>
    internal static List<PropertyChange> Compare(
        Dictionary<string, object?> before,
        Dictionary<string, object?> after,
        object beforeRoot,
        object afterRoot)
    {
        var run = new DiffRun();
        run.Enter(beforeRoot, afterRoot);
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

        if (!run.Enter(before, after))
            return;

        CompareComplexValue(path, before, after, run, collectionsByProperties);
        run.Leave();
    }

    /// <summary>Compares a non-null, non-simple pair as a list, a dictionary or an object, by its kind.</summary>
    private static void CompareComplexValue(
        string path,
        object before,
        object after,
        DiffRun run,
        bool collectionsByProperties)
    {
        if (!collectionsByProperties && before is IList beforeList && after is IList afterList)
            CompareCollection(beforeList, afterList, path, run);
        else if (!collectionsByProperties
            && before is IDictionary beforeDictionary
            && after is IDictionary afterDictionary)
            CompareDictionary(beforeDictionary, afterDictionary, path, run);
        else
            CompareMembers(Snapshot(before), Snapshot(after), path + ".", run);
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

    /// <summary>The changes of one comparison and the object pairs being compared above the current value.</summary>
    private sealed class DiffRun
    {
        private readonly List<ObjectPair> _path = new();

        /// <summary>Gets the changes found so far.</summary>
        internal List<PropertyChange> Changes { get; } = new();

        /// <summary>Adds the pair to the path, unless the same instances are already being compared above it.</summary>
        /// <returns>True when the pair was added; false when it is already on the path.</returns>
        internal bool Enter(object before, object after)
        {
            var pair = new ObjectPair(before, after);
            if (_path.Contains(pair))
                return false;

            _path.Add(pair);
            return true;
        }

        /// <summary>Removes the innermost pair from the path.</summary>
        internal void Leave() => _path.RemoveAt(_path.Count - 1);
    }

    /// <summary>Two values compared as a pair; equal when both sides are the same instances.</summary>
    private readonly struct ObjectPair(object before, object after) : IEquatable<ObjectPair>
    {
        private readonly object _before = before;
        private readonly object _after = after;

        /// <inheritdoc/>
        public bool Equals(ObjectPair other)
            => ReferenceEquals(_before, other._before) && ReferenceEquals(_after, other._after);
    }
}
