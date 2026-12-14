namespace DeltaMapper.Diff;

/// <summary>The property values of one object, in the order of the layout that read them.</summary>
/// <param name="layout">The layout the values were read with.</param>
/// <param name="values">One value per name of the layout.</param>
internal readonly struct Snapshot(SnapshotLayout layout, object?[] values)
{
    /// <summary>Gets the number of properties in the snapshot.</summary>
    internal int Count => values.Length;

    /// <summary>Tells whether both snapshots were read with the same layout, so positions line up.</summary>
    internal bool SharesLayoutWith(Snapshot other) => ReferenceEquals(layout, other.Layout);

    /// <summary>Gets the name of the property at the position.</summary>
    internal string NameAt(int position) => layout.NameAt(position);

    /// <summary>Tells whether the declared type of the property at the position settles its comparison.</summary>
    internal DeclaredSimplicity SimplicityAt(int position) => layout.SimplicityAt(position);

    /// <summary>Gets the value of the property at the position.</summary>
    internal object? ValueAt(int position) => values[position];

    /// <summary>Gets the value of the named property; null when the layout has no such property.</summary>
    internal object? ValueOf(string name) => layout.TryPositionOf(name, out var position) ? values[position] : null;

    private SnapshotLayout Layout => layout;
}
