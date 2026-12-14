# Change tracking

`Patch` maps a source onto an existing destination and returns what changed.

```csharp
MappingDiff<User> diff = mapper.Patch(updateDto, existingUser);

if (diff.HasChanges)
    await auditLog.RecordAsync(userId, diff.Changes);
```

## Types

`MappingDiff<T>` has three members:

- `Result`: the mapped destination object.
- `Changes`: an `IReadOnlyList<PropertyChange>`.
- `HasChanges`: true when `Changes` is not empty.

`PropertyChange` is a record with `PropertyName`, `From`, `To` and `Kind`. `Kind` is a `ChangeKind`: `Modified` (the value differs), `Added` (a collection element exists after mapping and not before) or `Removed` (an element existed before and not after).

## Diff paths

`Patch` names each change by a path in `PropertyChange.PropertyName`. A nested object uses dot-notation (`Address.City`). `Patch` compares a collection by its entries and nothing else: an `IDictionary` by key, an `ISet<T>` or `IReadOnlySet<T>` by membership, and any other `ICollection`, `ICollection<T>` or `IReadOnlyCollection<T>` (lists, arrays, queues, stacks, linked lists, key and value collections) by position. Any other value, including a lazy sequence, a custom `IEnumerable` or a type that is an `IDictionary<K, V>` or `IReadOnlyDictionary<K, V>` but not an `IDictionary`, is compared by its public properties, as in 1.3.1. A collection compared by position reports each entry at `Member[i]`, each element compared as a member is, by value or by its public properties (`Items[0].Name`, `Rows[0][1]`). A multi-dimensional array member is compared element by element at `Member[i,j]` (`Grid[0,1]`); when its dimensions change it is one `Modified` entry for the member. A dictionary (any `IDictionary` that is not also an `IList`) is compared by key at `Member[key]` as `Modified`, `Added` or `Removed`; keys match by `Equals` and are formatted with `CultureInfo.InvariantCulture`; an entry value is compared as a member is (`ByKey[k].Name`, `Groups[k][0]`, `Nested[k][x]`). A set is compared by membership: an element only in the source is `Added` and one only in the destination is `Removed`, both at the path of the set member (`Tags`), with the element in `To` or `From`; elements match by `Equals`, so a class without an `Equals` override shows each instance as `Removed` and `Added`. Because set entries repeat the member path, group changes by `PropertyName` with `GroupBy`, not `ToDictionary`. A member whose value changes to a different kind of collection (a set to a list, or a list to a dictionary or an object) is one `Modified` entry for the member.

A pair of objects (the value before and the value after) already being compared the same way (by properties, by position, by key or by membership) higher up the same path is skipped; the same pair under two sibling members is reported under both.

Paths are not escaped: the key `"0"` and the key `0` read the same, and a `]` or `.` inside a key appears as written.

