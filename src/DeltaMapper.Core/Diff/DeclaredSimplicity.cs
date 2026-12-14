namespace DeltaMapper.Diff;

/// <summary>Whether a property's declared type already settles that its value is compared by <c>Equals</c>.</summary>
internal enum DeclaredSimplicity
{
    /// <summary>The runtime type of the value decides: not sealed, or by-ref, ref-like or a pointer.</summary>
    Undecided,

    /// <summary>The value is simple: every value of the declared type is compared by <c>Equals</c>.</summary>
    Simple,

    /// <summary>The value is complex: no value of the declared type is compared by <c>Equals</c>.</summary>
    Complex,
}
