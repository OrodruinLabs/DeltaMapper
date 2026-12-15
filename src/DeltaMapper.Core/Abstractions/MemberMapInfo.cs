using System.Linq.Expressions;

namespace DeltaMapper;

/// <summary>How one destination member of a map is bound. Part of <see cref="TypeMapInfo"/>; read-only.</summary>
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

    /// <summary>The single source path read; null for explicit, ignored, unmapped and unflattened members.</summary>
    public string? SourcePath { get; }

    /// <summary>The source paths the member and its Condition read; empty when nothing feeds it.</summary>
    /// <remarks>A path is a lambda's longest member-access chain: above or below the member actually read.</remarks>
    public IReadOnlyList<string> SourcePaths { get; }

    /// <summary>True when a lambda or resolver reads the whole source, so paths may be partial.</summary>
    public bool ReadsWholeSource { get; }

    /// <summary>The MapFrom lambda; null for a resolver or a non-<see cref="MemberMapKind.Explicit"/> member.</summary>
    public LambdaExpression? SourceExpression { get; }

    /// <summary>The type of the value read from the source, when known.</summary>
    public Type? SourceValueType { get; }

    /// <summary>True when the member has a Condition.</summary>
    public bool HasCondition { get; }

    /// <summary>True for a constructor parameter declared with a default value or as a params array.</summary>
    public bool HasDefaultValue { get; }
}
