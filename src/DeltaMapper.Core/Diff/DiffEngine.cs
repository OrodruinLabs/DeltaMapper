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

    /// <summary>Compares two snapshots and emits a <see cref="PropertyChange"/> for each differing property.</summary>
    /// <remarks>Properties that are null in both are skipped; complex values are compared recursively.</remarks>
    internal static List<PropertyChange> Compare(
        Dictionary<string, object?> before,
        Dictionary<string, object?> after,
        string prefix = "")
    {
        var changes = new List<PropertyChange>();

        foreach (var key in before.Keys)
        {
            after.TryGetValue(key, out var afterValue);
            CompareValue(prefix.Length > 0 ? prefix + key : key, before[key], afterValue, changes, collectionsByProperties: false);
        }

        return changes;
    }

    /// <summary>Compares one value present on both sides and adds its changes, recursing by its kind.</summary>
    /// <param name="path">The path of the value in the diff.</param>
    /// <param name="before">The value before the patch.</param>
    /// <param name="after">The value after the patch.</param>
    /// <param name="changes">The list the changes are added to.</param>
    /// <param name="collectionsByProperties">True for a list element: compared by its properties, as in 1.3.1.</param>
    private static void CompareValue(
        string path,
        object? before,
        object? after,
        List<PropertyChange> changes,
        bool collectionsByProperties)
    {
        if (before is null && after is null)
            return;

        if (before is null || after is null)
        {
            changes.Add(new PropertyChange(path, before, after, ChangeKind.Modified));
            return;
        }

        if (IsSimpleType(before.GetType()))
        {
            if (!Equals(before, after))
                changes.Add(new PropertyChange(path, before, after, ChangeKind.Modified));
        }
        else if (!collectionsByProperties && before is IList beforeList && after is IList afterList)
        {
            CompareCollection(beforeList, afterList, path, changes);
        }
        else if (!collectionsByProperties && before is IDictionary beforeDictionary && after is IDictionary afterDictionary)
        {
            CompareDictionary(beforeDictionary, afterDictionary, path, changes);
        }
        else
        {
            changes.AddRange(Compare(Snapshot(before), Snapshot(after), path + "."));
        }
    }

    /// <summary>Compares two lists element by element by index; extra items are Added or Removed.</summary>
    private static void CompareCollection(IList before, IList after, string path, List<PropertyChange> changes)
    {
        var shared = Math.Min(before.Count, after.Count);

        for (var i = 0; i < shared; i++)
            CompareValue(EntryPath(path, i), before[i], after[i], changes, collectionsByProperties: true);

        // Items added (after is longer)
        for (var i = shared; i < after.Count; i++)
            changes.Add(new PropertyChange(EntryPath(path, i), null, after[i], ChangeKind.Added));

        // Items removed (before was longer)
        for (var i = shared; i < before.Count; i++)
            changes.Add(new PropertyChange(EntryPath(path, i), before[i], null, ChangeKind.Removed));
    }

    /// <summary>Compares two dictionaries by key, paired by <c>Equals</c>; the rest are Added or Removed.</summary>
    private static void CompareDictionary(IDictionary before, IDictionary after, string path, List<PropertyChange> changes)
    {
        var beforeKeys = new HashSet<object>(before.Keys.Cast<object>());
        var afterEntries = new Dictionary<object, object?>();
        foreach (DictionaryEntry entry in after)
            afterEntries[entry.Key] = entry.Value;

        foreach (DictionaryEntry entry in before)
        {
            var entryPath = EntryPath(path, entry.Key);
            if (afterEntries.TryGetValue(entry.Key, out var afterValue))
                CompareValue(entryPath, entry.Value, afterValue, changes, collectionsByProperties: false);
            else
                changes.Add(new PropertyChange(entryPath, entry.Value, null, ChangeKind.Removed));
        }

        foreach (DictionaryEntry entry in after)
        {
            if (!beforeKeys.Contains(entry.Key))
                changes.Add(new PropertyChange(EntryPath(path, entry.Key), null, entry.Value, ChangeKind.Added));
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
}
