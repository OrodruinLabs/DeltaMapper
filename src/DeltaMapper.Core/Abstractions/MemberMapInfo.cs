using System.Linq.Expressions;

namespace DeltaMapper;

/// <summary>
/// How one destination member of a map is bound. Part of <see cref="TypeMapInfo"/>; read-only.
/// </summary>
public sealed class MemberMapInfo
{
    internal MemberMapInfo(
        string destinationMember,
        Type destinationType,
        bool isConstructorParameter,
        MemberMapKind kind,
        string? sourcePath,
        IReadOnlyList<string> sourcePaths,
        bool readsWholeSource,
        LambdaExpression? sourceExpression,
        Type? sourceValueType,
        bool hasCondition,
        bool hasDefaultValue)
    {
        DestinationMember = destinationMember;
        DestinationType = destinationType;
        IsConstructorParameter = isConstructorParameter;
        Kind = kind;
        SourcePath = sourcePath;
        SourcePaths = sourcePaths;
        ReadsWholeSource = readsWholeSource;
        SourceExpression = sourceExpression;
        SourceValueType = sourceValueType;
        HasCondition = hasCondition;
        HasDefaultValue = hasDefaultValue;
    }

    /// <summary>The destination property or constructor parameter name.</summary>
    public string DestinationMember { get; }

    /// <summary>The destination member's type.</summary>
    public Type DestinationType { get; }

    /// <summary>True for a constructor parameter, false for a property.</summary>
    public bool IsConstructorParameter { get; }

    /// <summary>Where the member's value comes from.</summary>
    public MemberMapKind Kind { get; }

    /// <summary>
    /// The source path read, such as "Id", "Customer.Name" or "Body.First";
    /// null for <see cref="MemberMapKind.Explicit"/>, <see cref="MemberMapKind.Ignored"/>,
    /// <see cref="MemberMapKind.Unmapped"/> and <see cref="MemberMapKind.Unflattened"/>.
    /// </summary>
    public string? SourcePath { get; }

    /// <summary>
    /// The source paths the member reads, such as "Code" and "Customer.Name" for
    /// <c>MapFrom(s =&gt; s.Code + s.Customer.Name)</c>; one path for a member bound by name, flattening or
    /// <c>IncludeMembers</c>; the flat source properties for <see cref="MemberMapKind.Unflattened"/>; empty for
    /// <see cref="MemberMapKind.Ignored"/> and for an <see cref="MemberMapKind.Unmapped"/> member no source member
    /// matched. What the member's Condition reads is listed too.
    /// <para>
    /// An <see cref="MemberMapKind.Unmapped"/> member whose name matched a source member of a type <c>Map</c> does
    /// not convert lists that source member: <c>Map</c> leaves the member unassigned, and <c>ProjectTo</c> casts
    /// a numeric or enum pair.
    /// </para>
    /// <para>
    /// Each path is the longest chain of member accesses in the lambda, so it can sit above or below the member
    /// actually read: <c>MapFrom(s =&gt; Helper(s.Body))</c> lists "Body" although the helper may read
    /// "Body.Secret", and <c>MapFrom(s =&gt; s.Secret.Length)</c> lists "Secret.Length" although it reads "Secret".
    /// To ask whether a member reads <c>X</c>, match a listed path that equals <c>X</c>, starts with <c>X.</c>, or
    /// is a prefix of <c>X</c> followed by a dot. <see cref="ReadsWholeSource"/> and
    /// <see cref="TypeMapInfo.RunsCustomCode"/> mark the cases where the list is not complete.
    /// </para>
    /// </summary>
    public IReadOnlyList<string> SourcePaths { get; }

    /// <summary>
    /// True when the MapFrom lambda or the Condition uses the source object itself, not only members reached
    /// through it, for example <c>MapFrom(s =&gt; Describe(s))</c> or <c>MapFrom(s =&gt; s.GetTitle())</c>. Such a
    /// lambda can read any member of the source, so <see cref="SourcePaths"/> may be a partial list.
    /// </summary>
    public bool ReadsWholeSource { get; }

    /// <summary>The MapFrom lambda, for <see cref="MemberMapKind.Explicit"/>; otherwise null.</summary>
    public LambdaExpression? SourceExpression { get; }

    /// <summary>
    /// The type of the value read from the source (the leaf of <see cref="SourcePath"/>, or the MapFrom
    /// lambda's return type), when known; null for <see cref="MemberMapKind.Ignored"/> and <see cref="MemberMapKind.Unmapped"/>.
    /// </summary>
    public Type? SourceValueType { get; }

    /// <summary>True when the member has a Condition.</summary>
    public bool HasCondition { get; }

    /// <summary>
    /// True for a constructor parameter declared with a default value, such as <c>int x = 5</c> or
    /// <c>Guid tag = default</c> (whose default value is null); false for a parameter without one and for properties.
    /// </summary>
    public bool HasDefaultValue { get; }
}
