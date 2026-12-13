namespace DeltaMapper;

/// <summary>
/// How a destination member receives its value, as resolved when the configuration is built.
/// </summary>
public enum MemberMapKind
{
    /// <summary>Configured with <c>MapFrom</c>.</summary>
    Explicit,

    /// <summary>Configured with <c>NullSubstitute</c>: the same-named source value, or the substitute when it is null.</summary>
    NullSubstitute,

    /// <summary>Configured with <c>Ignore</c>: the member is not assigned.</summary>
    Ignored,

    /// <summary>The source's own property with the same name.</summary>
    SourceMember,

    /// <summary>A property of a member included with <c>IncludeMembers</c>, by name or by flattening through it.</summary>
    IncludedMember,

    /// <summary>A property chain of the source's own members, such as <c>CustomerName</c> from <c>Customer.Name</c>.</summary>
    Flattened,

    /// <summary>A nested object built from flat source properties, such as <c>Customer.Name</c> from <c>CustomerName</c>.</summary>
    Unflattened,

    /// <summary>No source was found; the member keeps its default.</summary>
    Unmapped
}
