using System.Reflection;
using DeltaMapper.Configuration;
using DeltaMapper.Configuration.Strict;
using DeltaMapper.Runtime;

namespace DeltaMapper.Planning;

/// <summary>How a source value becomes a destination member value.</summary>
internal enum ConversionKind
{
    Direct,
    NumericWidening,
    SameEnumNullability,
    NullableToValue,
    EnumByName,
    EnumByNumber,
    TypeConverter,
    Simple,
    Dictionary,
    Collection,
    NestedMap,
    Incompatible
}

/// <summary>Which type's map a nested member runs through.</summary>
internal enum NestedSource
{
    /// <summary>The member's declared source type.</summary>
    Declared,

    /// <summary>The nearest mapped type of the held instance, for a member declared as an interface.</summary>
    ByInstance
}

/// <summary>A chain of source properties, root first, such as <c>Customer.Name</c> or <c>Body.First</c>.</summary>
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

    /// <summary>True when the path walks through a member to reach its leaf, not a direct property.</summary>
    /// <remarks>A direct property is the source's own, or an included member's.</remarks>
    public bool IsFlattened => Properties.Count > (IncludedMember == null ? 1 : 2);

    /// <summary>True when the property at <paramref name="hop"/> is read from the included member's value.</summary>
    public bool ReadsIncludedMember(int hop) => IncludedMember != null && hop == 1;

    public override string ToString() => string.Join(".", Properties.Select(p => p.Name));
}

/// <summary>One nested destination property filled from a flat source property during unflattening.</summary>
/// <param name="Source">The flat source property.</param>
/// <param name="NestedDestination">The property of the nested type it fills.</param>
/// <param name="Value">How the source becomes the part, as for an own property of the source's name.</param>
internal sealed record UnflattenPart(PropertyInfo Source, PropertyInfo NestedDestination, MemberPlan Value);

/// <summary>A source property a name match reads, with the type whose members the name was matched among.</summary>
/// <param name="Owner">The type the property was matched among.</param>
/// <param name="Property">The property read.</param>
/// <param name="NamedByIncludeMembers">True when IncludeMembers named the property, so no name matched it.</param>
internal readonly record struct SourceRead(Type Owner, PropertyInfo Property, bool NamedByIncludeMembers);

/// <summary>What a member's name match reads from the source and writes on the destination.</summary>
/// <param name="Reads">The source properties read.</param>
/// <param name="Writes">The destination properties written: the member's own, then each nested one.</param>
internal sealed record NameMatchedAccess(IReadOnlyList<SourceRead> Reads, IReadOnlyList<PropertyInfo> Writes)
{
    internal static readonly NameMatchedAccess None = new([], []);
}

/// <summary>The resolved binding of one destination member: a constructor parameter or a writable property.</summary>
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

    /// <summary>The parts a source name matches and no conversion fills; Map and ProjectTo leave them unset.</summary>
    public IReadOnlyList<UnflattenPart> UnfilledParts { get; init; } = [];
    public ConversionKind Conversion { get; init; } = ConversionKind.Direct;

    /// <summary>The conversion ProjectTo applies; a type converter cannot run in a query.</summary>
    /// <remarks>A <see cref="ConversionKind.TypeConverter"/> remains for a part, or a pair with no other.</remarks>
    public ConversionKind ProjectionConversion { get; init; } = ConversionKind.Direct;
    public Type? SourceElementType { get; init; }
    public Type? DestinationElementType { get; init; }

    /// <summary>For a nested map: whether it runs through the declared type or through the held instance.</summary>
    public NestedSource NestedSource { get; init; } = NestedSource.Declared;

    /// <summary>The source leaf type, or the MapFrom return type.</summary>
    public Type? SourceValueType { get; init; }

    /// <summary>The first ForMember configured for this member.</summary>
    public MemberConfiguration? Configuration { get; init; }

    /// <summary>True when a skipped member takes the passed object's value; the map must skip nulls.</summary>
    /// <remarks>An ignored or unmapped member is not copied: a constructor may have computed its value.</remarks>
    public bool KeepsPassedValue { get; init; }

    /// <summary>True when Map leaves the member as it is when its source value reads null.</summary>
    public bool SkipsNull { get; init; }

    /// <summary>True for a property that keeps its value for a null; a parameter may still take one.</summary>
    public bool SkipsNullIntoProperty => SkipsNull && !IsConstructorParameter;

    /// <summary>Constructor parameters: the declared default, an empty array for params, else default(T).</summary>
    public object? Fallback { get; init; }

    /// <summary>The type a <c>params</c> collection parameter is built as; null for any other member.</summary>
    public Type? ParamsCollectionType { get; init; }

    /// <summary>Set for a <c>params</c> collection no source feeds: a new empty one for each construction.</summary>
    public Type? EmptyCollectionType => IsResolved ? null : ParamsCollectionType;

    /// <summary>Every by-name source candidate, in rule order. Filled only for maps with included members.</summary>
    public IReadOnlyList<SourcePath> Candidates { get; init; } = [];

    public bool IsConstructorParameter => Parameter != null;

    /// <summary>True when a name match, not a MapFrom, Ignore or NullSubstitute, feeds the member.</summary>
    public bool IsFedByNameMatch
        => Kind is MemberMapKind.SourceMember or MemberMapKind.Flattened or MemberMapKind.IncludedMember;

    /// <summary>True when a name match, or a NullSubstitute reading the same-named source, binds the source.</summary>
    public bool ReadsSourceByName => IsFedByNameMatch || (Kind == MemberMapKind.NullSubstitute && Source != null);

    /// <summary>True when a name match feeds the member and no conversion joins the two types.</summary>
    public bool IsNameMatchWithoutConversion => IsFedByNameMatch && JoinsNoConversion;

    /// <summary>True when <see cref="ReadsSourceByName"/> binds a source no conversion joins to the member.</summary>
    public bool ReadsSourceByNameWithoutConversion => ReadsSourceByName && JoinsNoConversion;

    private bool JoinsNoConversion => Conversion == ConversionKind.Incompatible;

    /// <summary>True when any ForMember, a same-named property or a convertible source feeds the member.</summary>
    public bool IsResolved
        => Configuration != null
           || Kind == MemberMapKind.SourceMember
           || (Kind != MemberMapKind.Unmapped && Conversion != ConversionKind.Incompatible);

    /// <summary>True for a constructor parameter with a default, a params array or an unfed collection.</summary>
    public bool HasDefaultValue => Parameter is { } declared
        && (declared.HasDefaultValue || TypeInspection.ParamsElementType(declared) != null || EmptyCollectionType != null);

    /// <summary>True when a registered type converter converts the member or one of its items.</summary>
    public bool RunsConverter => Conversion == ConversionKind.TypeConverter || Element?.Conversion == ConversionKind.TypeConverter
                                 || UnflattenParts.Any(part => part.Value.RunsConverter);

    /// <summary>True when the MapFrom lambda or Condition uses the source object itself.</summary>
    public bool ReadsWholeSource =>
        (Kind == MemberMapKind.Explicit && Configuration is { ReadsWholeSource: true })
        || (ConditionIsEvaluated && Configuration is { ConditionReadsWholeSource: true });

    /// <summary>The resolver type the member maps through; null when it maps another way.</summary>
    public Type? ResolverType => Kind == MemberMapKind.Explicit ? Configuration?.CustomResolver?.ServiceType : null;

    /// <summary>The registered type converter of a <see cref="ConversionKind.TypeConverter"/> member.</summary>
    public TypeConverterEntry? Converter { get; init; }

    /// <summary>The converter type the provider builds for the member's type converter; null for a function.</summary>
    public Type? ConverterType => Converter?.ServiceType;

    /// <summary>How each item converts when no map serves it; null when items copy or need no conversion.</summary>
    /// <remarks>Set for a converter or a simple conversion, with the item as the source.</remarks>
    public MemberPlan? Element { get; init; }

    /// <summary>True when each item or value converts, as no map of the pair serves it.</summary>
    /// <param name="config">The configuration whose maps rank above the item conversion.</param>
    public bool ItemsConvert(MapperConfiguration config)
        => Element is { SourceValueType: { } source } && !config.CanMapElements(source, Element.Type);

    /// <summary>The service types the member reads from the call's provider: its resolver and its converters.</summary>
    public IEnumerable<Type> ServiceTypes => new[] { ResolverType, ConverterType, Element?.ConverterType }.OfType<Type>()
        .Concat(UnflattenParts.SelectMany(part => part.Value.ServiceTypes));

    /// <summary>True when the member reads a service from the call's provider.</summary>
    public bool ReadsService => ServiceTypes.Any();

    /// <summary>The source paths this member and its Condition read; empty for Ignored or unmatched.</summary>
    /// <remarks>An unmapped member still lists the source member its name matched, which ProjectTo reads.</remarks>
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

    /// <summary>True when Map runs this member's Condition; a valueless or Unflattened member never runs it.</summary>
    /// <remarks>Unflattened as in 1.2.0, pinned by UnflattenCrossFeatureTests.UCF02_*.</remarks>
    public bool ConditionIsEvaluated =>
        HasCondition && IsMapped && Kind is not (MemberMapKind.Ignored or MemberMapKind.Unflattened);

    public bool HasCondition => Configuration?.ConditionPredicate != null;

    /// <summary>The properties a name match reads and writes for this member, unflattening included.</summary>
    /// <remarks>Empty for a member no name feeds: an Ignored, MapFrom or Unmapped one.</remarks>
    public NameMatchedAccess AccessedByName(Type sourceType)
    {
        if (Kind != MemberMapKind.Unflattened && !ReadsSourceByName)
            return NameMatchedAccess.None;

        var reads = Kind == MemberMapKind.Unflattened
            ? UnflattenParts.Select(part => new SourceRead(sourceType, part.Source, false))
            : ReadsAlong(Source, sourceType);
        List<PropertyInfo> writes = [];
        if (!IsConstructorParameter && Property != null)
            writes.Add(Property);
        writes.AddRange(UnflattenParts.Select(part => part.NestedDestination));
        return new NameMatchedAccess([.. reads], writes);
    }

    private static IEnumerable<SourceRead> ReadsAlong(SourcePath? source, Type sourceType)
    {
        if (source == null)
            yield break;

        var owner = sourceType;
        for (var hop = 0; hop < source.Properties.Count; hop++)
        {
            var property = source.Properties[hop];
            yield return new SourceRead(owner, property, hop == 0 && source.IncludedMember != null);
            owner = TypeInspection.IncludedType(property);
        }
    }

    /// <summary>True when the member copies its source value as it is: no ForMember, no condition.</summary>
    public bool IsPlainCopy => Kind == MemberMapKind.SourceMember && !HasCondition;

    public bool IsMapped => Kind switch
    {
        MemberMapKind.Unmapped => false,
        MemberMapKind.Ignored or MemberMapKind.Explicit or MemberMapKind.NullSubstitute or MemberMapKind.Unflattened => true,
        MemberMapKind.SourceMember => IsConstructorParameter || Conversion != ConversionKind.Incompatible,
        _ => Conversion != ConversionKind.Incompatible,
    };
}

/// <summary>The resolved plan of one type map: how the destination is constructed and how each member is fed.</summary>
internal sealed class TypeMapPlan
{
    private const string BeforeMapName = "BeforeMap";
    private const string AfterMapName = "AfterMap";
    private const string ConstructUsingName = "ConstructUsing";

    public required TypeMapConfiguration Configuration { get; init; }
    public Type SourceType => Configuration.SourceType;
    public Type DestinationType => Configuration.DestinationType;

    /// <summary>Null: parameterless construction, then property assignment.</summary>
    public ConstructorInfo? Constructor { get; init; }

    /// <summary>True when Map builds a new destination even if one is passed, as the constructor path does.</summary>
    public bool AlwaysCreatesNewInstance { get; init; }

    /// <summary>In parameter order; empty when Constructor is null or parameterless.</summary>
    public IReadOnlyList<MemberPlan> ConstructorParameters { get; init; } = [];

    /// <summary>Writable properties not covered by a constructor parameter name (ignoring case).</summary>
    public IReadOnlyList<MemberPlan> Properties { get; init; } = [];

    public IReadOnlyList<PropertyInfo> IncludedMembers { get; init; } = [];

    /// <summary>The derived pairs directly linked to this one, with swapped ReverseMap links, nearest first.</summary>
    /// <remarks>A source that derives from another in the list comes first, so a first match is nearest.</remarks>
    public IReadOnlyList<(Type Source, Type Destination)> Links { get; init; } = [];

    public IEnumerable<MemberPlan> Members => ConstructorParameters.Concat(Properties);

    /// <summary>True when BeforeMap, AfterMap or ConstructUsing is set: code the plan cannot see into.</summary>
    public bool RunsCustomCode => CustomCodeName != null;

    /// <summary>True when a hook, factory, MapFrom, Condition or converter runs; each may call the mapper.</summary>
    public bool RunsUserCode => RunsCustomCode || Members.Any(
        member => member.Kind == MemberMapKind.Explicit || member.HasCondition || member.RunsConverter);

    /// <summary>What a projection cannot express, for an error message; null when nothing blocks it.</summary>
    /// <remarks>The first hook, factory, Condition or resolver; see <see cref="TypeMapInfo"/>.</remarks>
    public string? ProjectionBlocker
    {
        get
        {
            var conditioned = Members.FirstOrDefault(m => m.HasCondition);
            return CustomCodeName
                ?? (conditioned == null ? null : $"Condition() on member '{conditioned.Name}'")
                ?? ResolverBlocker;
        }
    }

    private string? ResolverBlocker
    {
        get
        {
            foreach (var member in Members)
            {
                if (member.ResolverType is { } resolver)
                    return $"MapFrom<{TypeDisplay.Name(resolver)}>() on member '{member.Name}'";
            }

            return null;
        }
    }

    /// <summary>The callbacks the map sets, in the order they run: BeforeMap, then AfterMap.</summary>
    public IReadOnlyList<string> CallbackNames
    {
        get
        {
            List<string> names = [];
            if (HasBeforeMap)
                names.Add(BeforeMapName);
            if (HasAfterMap)
                names.Add(AfterMapName);
            return names;
        }
    }

    private bool HasBeforeMap => Configuration.BeforeMapAction != null;
    private bool HasAfterMap => Configuration.AfterMapAction != null;

    private string? CustomCodeName => HasBeforeMap ? BeforeMapName
        : HasAfterMap ? AfterMapName
        : Configuration.CustomFactory != null ? ConstructUsingName
        : null;
}
