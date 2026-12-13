using System.Reflection;
using DeltaMapper.Configuration;

namespace DeltaMapper.Planning;

/// <summary>
/// How a source value becomes a destination member value.
/// </summary>
internal enum ConversionKind
{
    Direct,
    NumericWidening,
    SameEnumNullability,
    NullableToValue,
    EnumByName,
    TypeConverter,
    Dictionary,
    Collection,
    NestedMap,
    Incompatible
}

/// <summary>
/// A chain of source properties, root first, such as <c>Customer.Name</c> or <c>Body.First</c>.
/// </summary>
internal sealed class SourcePath
{
    internal SourcePath(IReadOnlyList<PropertyInfo> properties, PropertyInfo? includedMember = null)
    {
        if (properties.Count == 0)
            throw new ArgumentException("A source path needs at least one property.", nameof(properties));
        Properties = properties;
        IncludedMember = includedMember;
    }

    public IReadOnlyList<PropertyInfo> Properties { get; }

    /// <summary>Properties[0] when the path starts at an included member, else null.</summary>
    public PropertyInfo? IncludedMember { get; }

    public Type LeafType => Properties[^1].PropertyType;

    public override string ToString() => string.Join(".", Properties.Select(p => p.Name));
}

/// <summary>
/// One nested destination property filled from a flat source property during unflattening.
/// </summary>
internal sealed record UnflattenPart(PropertyInfo Source, PropertyInfo NestedDestination);

/// <summary>
/// The resolved binding of one destination member: a constructor parameter or a writable property.
/// </summary>
internal sealed class MemberPlan
{
    public required string Name { get; init; }
    public required Type Type { get; init; }
    public ParameterInfo? Parameter { get; init; }

    /// <summary>For a parameter: the same-named destination property (ignoring case), if any.</summary>
    public PropertyInfo? Property { get; init; }

    public required MemberMapKind Kind { get; init; }
    public SourcePath? Source { get; init; }
    public IReadOnlyList<UnflattenPart> UnflattenParts { get; init; } = [];
    public ConversionKind Conversion { get; init; } = ConversionKind.Direct;

    /// <summary>
    /// The conversion ProjectTo applies, which a query cannot run a type converter for: <see cref="Conversion"/>,
    /// except that a member a converter covers takes the conversion it would have without the converter.
    /// <see cref="ConversionKind.TypeConverter"/> remains only when there is none.
    /// </summary>
    public ConversionKind ProjectionConversion { get; init; } = ConversionKind.Direct;
    public Type? SourceElementType { get; init; }
    public Type? DestinationElementType { get; init; }

    /// <summary>The source leaf type, or the MapFrom return type.</summary>
    public Type? SourceValueType { get; init; }

    /// <summary>The first ForMember configured for this member.</summary>
    public MemberConfiguration? Configuration { get; init; }

    /// <summary>Constructor parameters: the declared default, else default(T).</summary>
    public object? Fallback { get; init; }

    /// <summary>Every by-name source candidate, in rule order. Filled only for maps with included members.</summary>
    public IReadOnlyList<SourcePath> Candidates { get; init; } = [];

    public bool IsConstructorParameter => Parameter != null;

    /// <summary>True for a constructor parameter declared with a default value (<c>= default</c> included); false for properties.</summary>
    public bool HasDefaultValue => Parameter?.HasDefaultValue ?? false;

    /// <summary>
    /// True when the MapFrom lambda (Explicit) or the Condition predicate uses the source object itself, not
    /// only members reached through it: such code can read any member of the source.
    /// </summary>
    public bool ReadsWholeSource =>
        (Kind == MemberMapKind.Explicit && Configuration is { ReadsWholeSource: true })
        || (ConditionIsEvaluated && Configuration is { ConditionReadsWholeSource: true });

    /// <summary>
    /// The source paths this member reads: a copy of what the MapFrom lambda references (Explicit), the flat
    /// source properties (Unflattened), the one bound path (any other kind with a source), plus what its
    /// Condition reads. Empty for Ignored and for a member nothing matched. A member Map leaves unassigned
    /// (not <see cref="IsMapped"/>) still lists the source member its name matched, which ProjectTo reads.
    /// The public map list reads it; MemberList.Source validation reads it for the mapped members only.
    /// </summary>
    public IReadOnlyList<string> GetSourcePaths()
    {
        IReadOnlyList<string> bound = Kind switch
        {
            MemberMapKind.Explicit => [.. Configuration?.ReferencedSourcePaths ?? []],
            MemberMapKind.Unflattened => [.. UnflattenParts.Select(p => p.Source.Name)],
            MemberMapKind.Ignored => [],
            _ => Source is null ? [] : [Source.ToString()],
        };
        return ConditionIsEvaluated ? [.. bound.Union(Configuration?.ConditionSourcePaths ?? [])] : bound;
    }

    /// <summary>
    /// True when Map runs this member's Condition. It does not for a member that gets no value, and it does not
    /// for an Unflattened member: 1.2.0 applies no Condition there (pinned by UnflattenCrossFeatureTests.UCF02).
    /// </summary>
    public bool ConditionIsEvaluated =>
        HasCondition && IsMapped && Kind is not (MemberMapKind.Ignored or MemberMapKind.Unflattened);

    public bool HasCondition => Configuration?.ConditionPredicate != null;

    public bool IsMapped => Kind switch
    {
        MemberMapKind.Unmapped => false,
        MemberMapKind.Ignored or MemberMapKind.Explicit or MemberMapKind.NullSubstitute or MemberMapKind.Unflattened => true,
        MemberMapKind.SourceMember => IsConstructorParameter || Conversion != ConversionKind.Incompatible,
        _ => Conversion != ConversionKind.Incompatible,
    };
}

/// <summary>
/// The resolved plan of one type map: how the destination is constructed and how each member is fed.
/// </summary>
internal sealed class TypeMapPlan
{
    public required TypeMapConfiguration Configuration { get; init; }
    public Type SourceType => Configuration.SourceType;
    public Type DestinationType => Configuration.DestinationType;

    /// <summary>Null: parameterless construction, then property assignment.</summary>
    public ConstructorInfo? Constructor { get; init; }

    /// <summary>In parameter order; empty when Constructor is null or parameterless.</summary>
    public IReadOnlyList<MemberPlan> ConstructorParameters { get; init; } = [];

    /// <summary>Writable properties not covered by a constructor parameter name (ignoring case).</summary>
    public IReadOnlyList<MemberPlan> Properties { get; init; } = [];

    public IReadOnlyList<PropertyInfo> IncludedMembers { get; init; } = [];

    public IEnumerable<MemberPlan> Members => ConstructorParameters.Concat(Properties);

    /// <summary>True when BeforeMap, AfterMap or ConstructUsing is set: code the plan cannot see into.</summary>
    public bool RunsCustomCode => CustomCodeName != null;

    /// <summary>
    /// What a projection cannot express, named for an error message: the first of BeforeMap, AfterMap,
    /// ConstructUsing or a member Condition; null when none is set. A projection refuses exactly the maps
    /// this names, and <see cref="TypeMapInfo.IsProjectable"/> reports it.
    /// </summary>
    public string? ProjectionBlocker
    {
        get
        {
            var conditioned = Members.FirstOrDefault(m => m.HasCondition);
            return CustomCodeName ?? (conditioned == null ? null : $"Condition() on member '{conditioned.Name}'");
        }
    }

    private string? CustomCodeName =>
        Configuration.BeforeMapAction != null ? "BeforeMap"
        : Configuration.AfterMapAction != null ? "AfterMap"
        : Configuration.CustomFactory != null ? "ConstructUsing"
        : null;
}
