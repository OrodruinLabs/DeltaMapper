using System.Diagnostics.CodeAnalysis;
using DeltaMapper.Runtime;
using System.Reflection;
using DeltaMapper.Configuration;
using static DeltaMapper.Planning.TypeInspection;

namespace DeltaMapper.Planning;

/// <summary>Resolves a type map once, at build, into a <see cref="TypeMapPlan"/> shared by Map and ProjectTo.</summary>
[RequiresUnreferencedCode(RuntimeMapMessages.Reflects)]
[RequiresDynamicCode(RuntimeMapMessages.Reflects)]
internal static class MemberPlanResolver
{
    internal static TypeMapPlan Resolve(
        TypeMapConfiguration typeMap,
        IReadOnlyDictionary<(Type, Type), TypeConverterEntry> typeConverters,
        IReadOnlyCollection<(Type Source, Type Destination)> registeredPairs,
        IReadOnlyList<(Type Source, Type Destination)> links,
        bool skipsNullByDefault,
        bool convertsSimpleTypes)
    {
        var resolver = new Resolver(typeMap, typeConverters, registeredPairs, links, skipsNullByDefault, convertsSimpleTypes);
        return resolver.Resolve();
    }

    /// <summary>The first source a member binds to, with the conversion Map and ProjectTo apply to it.</summary>
    private sealed record BoundSource(MemberMapKind Kind, SourcePath Path, Classified Classified);

    /// <summary>How a source value of one type becomes a member of another, for Map and for ProjectTo.</summary>
    private sealed record Classified(
        ConversionKind Conversion, ConversionKind Projection, Type? SourceElement, Type? DestinationElement,
        NestedSource NestedSource = NestedSource.Declared)
    {
        /// <summary>The source value as it is.</summary>
        internal static readonly Classified Copied = new(ConversionKind.Direct, ConversionKind.Direct, null, null);

        /// <summary>No conversion joins the two types.</summary>
        internal static readonly Classified NotConverted =
            new(ConversionKind.Incompatible, ConversionKind.Incompatible, null, null);
    }

    /// <summary>The parts of a nested type a source name matches: those a conversion fills, and the rest.</summary>
    private sealed record PartMatches(IReadOnlyList<UnflattenPart> Filled, IReadOnlyList<UnflattenPart> Unfilled);

    [RequiresUnreferencedCode(RuntimeMapMessages.Reflects)]
    [RequiresDynamicCode(RuntimeMapMessages.Reflects)]
    private sealed class Resolver(
        TypeMapConfiguration typeMap,
        IReadOnlyDictionary<(Type, Type), TypeConverterEntry> typeConverters,
        IReadOnlyCollection<(Type Source, Type Destination)> registeredPairs,
        IReadOnlyList<(Type Source, Type Destination)> links,
        bool skipsNullByDefault,
        bool convertsSimpleTypes)
    {
        private readonly bool _skipsNull = typeMap.SkipsNullSourceMembers ?? skipsNullByDefault;
        private readonly Type _srcType = typeMap.SourceType;
        private readonly Type _dstType = typeMap.DestinationType;
        private readonly bool _hasParameterlessConstructor = HasParameterlessConstructor(typeMap.DestinationType);
        private readonly PropertyInfo[] _srcProperties = MatchableProperties(typeMap.SourceType);

        private readonly (PropertyInfo Member, PropertyInfo[] Properties)[] _included =
            typeMap.IncludedMembers.Select(m => (m, MatchableProperties(IncludedType(m)))).ToArray();

        public TypeMapPlan Resolve()
        {
            var writable = WritableProperties(_dstType);

            if (typeMap.CustomFactory != null || !NeedsConstructor(writable))
                return PropertyPlan(writable, alwaysNew: false);

            return SelectConstructor() is { } selected
                ? ConstructorPlan(writable, selected.Constructor, selected.Parameters)
                : PropertyPlan(writable, alwaysNew: true);
        }

        private bool NeedsConstructor(PropertyInfo[] writable)
            => writable.Any(IsInitOnly) || !_hasParameterlessConstructor;

        private TypeMapPlan PropertyPlan(PropertyInfo[] writable, bool alwaysNew)
            => new()
            {
                Configuration = typeMap,
                Properties = writable.Select(ResolveProperty).ToArray(),
                IncludedMembers = typeMap.IncludedMembers.ToArray(),
                Links = links,
                AlwaysCreatesNewInstance = alwaysNew,
            };

        private TypeMapPlan ConstructorPlan(
            PropertyInfo[] writable, ConstructorInfo constructor, IReadOnlyList<MemberPlan> parameters)
        {
            var covered = new HashSet<string>(parameters.Select(p => p.Name), StringComparer.OrdinalIgnoreCase);
            return new TypeMapPlan
            {
                Configuration = typeMap,
                Constructor = constructor,
                ConstructorParameters = parameters,
                Properties = writable.Where(p => !covered.Contains(p.Name)).Select(ResolveProperty).ToArray(),
                IncludedMembers = typeMap.IncludedMembers.ToArray(),
                Links = links,
            };
        }

        // ── Constructor selection ────────────────────────────────────────────

        /// <summary>A public constructor with the plan of each of its parameters.</summary>
        [RequiresUnreferencedCode(RuntimeMapMessages.Reflects)]
        [RequiresDynamicCode(RuntimeMapMessages.Reflects)]
        private sealed record ConstructorCandidate(ConstructorInfo Constructor, IReadOnlyList<MemberPlan> Parameters)
        {
            /// <summary>How many parameters a source member or a ForMember feeds.</summary>
            public int Fed { get; } = Parameters.Count(p => p.IsResolved);

            /// <summary>Higher is better: parameters fed, then all parameters, then no params array.</summary>
            public (int Fed, int Total, bool WithoutParamsArray) Rank => (Fed, Parameters.Count, WithoutParamsArray);

            private bool WithoutParamsArray { get; } = !Constructor.GetParameters().Any(IsParamsArray);

            public bool AllResolve => Fed == Parameters.Count;

            /// <summary>Every parameter is fed or takes a default; a params collection only on request.</summary>
            public bool AllResolveOrDefault(bool paramsCollectionsTakeDefaults)
                => Parameters.All(p => ResolvesOrDefaults(p, paramsCollectionsTakeDefaults));
        }

        /// <summary>The public constructor to use; null when the type is built without one.</summary>
        /// <remarks>One whose parameters all resolve wins, else one that takes defaults for the rest.</remarks>
        private ConstructorCandidate? SelectConstructor()
        {
            List<ConstructorCandidate> rejected = [];
            foreach (var constructor in _dstType.GetConstructors(BindingFlags.Public | BindingFlags.Instance)
                         .OrderByDescending(c => c.GetParameters().Length))
            {
                var candidate = new ConstructorCandidate(constructor, constructor.GetParameters().Select(ResolveParameter).ToArray());
                if (candidate.AllResolve)
                    return candidate;
                rejected.Add(candidate);
            }

            if (rejected.Count == 0)
                return WithoutConstructor();

            var byDefaults = _dstType.IsAbstract ? null : SelectByDefaults(rejected, paramsCollectionsTakeDefaults: false)
                                                          ?? SelectByDefaults(rejected, paramsCollectionsTakeDefaults: true);
            if (byDefaults != null)
                return byDefaults;

            // `new S()` on a struct does not call a constructor that takes only defaults.
            return _dstType.IsValueType && rejected.Any(c => c.AllResolveOrDefault(paramsCollectionsTakeDefaults: true))
                ? null
                : throw UnresolvedParameters(rejected[0]);
        }

        /// <summary>No constructor is called: the parameterless one builds the type, or it cannot be built.</summary>
        private ConstructorCandidate? WithoutConstructor()
        {
            if (_hasParameterlessConstructor && !_dstType.IsAbstract)
                return null;

            throw new DeltaMapperException(
                $"No constructor of '{_dstType.Name}' can be used for {_srcType.Name} → {_dstType.Name}: " +
                "it has no public constructor. Add one or use ConstructUsing.");
        }

        /// <summary>The constructor whose other parameters all take defaults and that a source feeds most.</summary>
        /// <remarks>A struct takes one only when a source feeds it; otherwise it is default-initialised.</remarks>
        /// <exception cref="DeltaMapperException">Several such constructors are equally good.</exception>
        private ConstructorCandidate? SelectByDefaults(List<ConstructorCandidate> candidates, bool paramsCollectionsTakeDefaults)
        {
            var usable = candidates
                .Where(c => c.AllResolveOrDefault(paramsCollectionsTakeDefaults) && (!_dstType.IsValueType || c.Fed > 0))
                .ToArray();
            if (usable.Length == 0)
                return null;

            var bestRank = usable.Max(c => c.Rank);
            var best = usable.Where(c => c.Rank == bestRank).ToArray();
            return best.Length == 1 ? best[0] : throw new DeltaMapperException(
                $"No constructor of '{_dstType.Name}' can be used for {_srcType.Name} → {_dstType.Name}: " +
                "several constructors take only defaults for the parameters no source member matches, " +
                "so the choice is ambiguous. Use ConstructUsing.");
        }

        private DeltaMapperException UnresolvedParameters(ConstructorCandidate largest)
        {
            var unresolved = largest.Parameters.Where(p => !p.IsResolved).Select(p => p.Name);
            var signature = $"{_dstType.Name}({string.Join(", ", largest.Constructor.GetParameters().Select(p => $"{p.ParameterType.Name} {p.Name}"))})";
            return new DeltaMapperException(
                $"No constructor of '{_dstType.Name}' can be used for {_srcType.Name} → {_dstType.Name}. " +
                $"Unresolved parameters of {signature}: {string.Join(", ", unresolved)}. " +
                "Match them to source members by name, configure them with ForMember, or use ConstructUsing.");
        }

        /// <summary>Resolves, or has a declared default or is a <c>params</c> array and takes it.</summary>
        private static bool ResolvesOrDefaults(MemberPlan parameter, bool paramsCollectionTakesDefault)
            => parameter.IsResolved
               || (parameter.Parameter is { } declared && TakesDefault(declared))
               || (paramsCollectionTakesDefault && parameter.ParamsCollectionType != null);

        private static bool TakesDefault(ParameterInfo parameter)
            => parameter.HasDefaultValue || IsParamsArray(parameter);

        private static bool IsParamsArray(ParameterInfo parameter) => ParamsElementType(parameter) != null;

        private MemberPlan ResolveParameter(ParameterInfo parameter)
        {
            var name = parameter.Name!;
            var property = _dstType.GetProperties(BindingFlags.Public | BindingFlags.Instance)
                .FirstOrDefault(p => p.GetIndexParameters().Length == 0
                                     && NamesMatch(p.Name, name));
            return ResolveMember(name, parameter.ParameterType, parameter, property, Fallback(parameter));
        }

        private MemberPlan ResolveProperty(PropertyInfo property)
            => ResolveMember(property.Name, property.PropertyType, null, property, null);

        private static object? Fallback(ParameterInfo parameter)
        {
            var type = parameter.ParameterType;
            var nonNullableValueType = IsNonNullableValueType(type);

            // `Guid tag = default` reports a null default value; the struct's default is meant.
            if (parameter.HasDefaultValue && parameter.DefaultValue != DBNull.Value
                && (parameter.DefaultValue != null || !nonNullableValueType))
                return parameter.DefaultValue;
            if (ParamsElementType(parameter) is { } element)
                return Array.CreateInstance(element, 0);
            return nonNullableValueType && !type.IsByRefLike ? Activator.CreateInstance(type) : null;
        }

        // ── Resolution order (spec 5.2) ──────────────────────────────────────

        private MemberPlan ResolveMember(
            string name, Type type, ParameterInfo? parameter, PropertyInfo? property, object? fallback)
        {
            var configuration = typeMap.MemberConfigurations
                .FirstOrDefault(mc => NamesMatch(mc.DestinationMemberName, name));
            var candidates = _included.Length == 0 ? [] : Candidates(name, type);

            MemberPlan Make(MemberMapKind kind, SourcePath? source = null, ConversionKind conversion = ConversionKind.Direct,
                Type? sourceValueType = null, Type? sourceElement = null, Type? destinationElement = null,
                PartMatches? parts = null, ConversionKind? projection = null,
                NestedSource nestedSource = NestedSource.Declared)
            {
                var valueType = sourceValueType ?? source?.LeafType;
                return new MemberPlan
                {
                    Name = name,
                    Type = type,
                    Parameter = parameter,
                    Property = property,
                    Kind = kind,
                    Source = source,
                    Conversion = conversion,
                    ProjectionConversion = projection ?? conversion,
                    SourceValueType = valueType,
                    Converter = conversion == ConversionKind.TypeConverter && valueType != null ? ConverterFor(valueType, type) : null,
                    Element = ElementPlan(name, conversion, valueType, type, sourceElement, destinationElement),
                    SourceElementType = sourceElement,
                    DestinationElementType = destinationElement,
                    NestedSource = nestedSource,
                    UnflattenParts = parts?.Filled ?? [],
                    UnfilledParts = parts?.Unfilled ?? [],
                    Configuration = configuration,
                    KeepsPassedValue = KeepsPassedValue(kind),
                    SkipsNull = SkipsNullSourceValue(kind, configuration),
                    Fallback = fallback,
                    ParamsCollectionType = parameter == null ? null : ParamsCollectionInstanceType(parameter),
                    Candidates = candidates,
                };
            }

            // 1. Explicit configuration
            if (configuration != null)
            {
                if (configuration.IsIgnored)
                    return Make(MemberMapKind.Ignored);

                if (configuration.CustomResolver != null)
                {
                    var returnType = configuration.ResolverReturnType;
                    if (returnType != null
                        && IsBuiltCollection(returnType, type, out var se, out var de)
                        && !IsDirectlyAssignable(returnType, type))
                        return Make(MemberMapKind.Explicit, conversion: ConversionKind.Collection,
                            sourceValueType: returnType, sourceElement: se, destinationElement: de);
                    if (NeedsRecursiveMapping(returnType, type))
                        return Make(MemberMapKind.Explicit, conversion: ConversionKind.NestedMap, sourceValueType: returnType);
                    if (returnType != null && NestedSourceByMap(returnType, type) is { } nestedSource)
                        return Make(MemberMapKind.Explicit, conversion: ConversionKind.NestedMap, sourceValueType: returnType,
                            projection: returnType.IsInterface ? ConversionKind.Direct : ConversionKind.NestedMap, nestedSource: nestedSource);
                    if (returnType != null && !IsDirectlyAssignable(returnType, type)
                        && IsNonListCollectionPair(returnType, type))
                        return Make(MemberMapKind.Explicit, conversion: ConversionKind.NestedMap, sourceValueType: returnType);
                    if (returnType != null && !IsDirectlyAssignable(returnType, type) && ScalarConversion(returnType, type) is { } scalar)
                        return Make(MemberMapKind.Explicit, conversion: scalar.Conversion, sourceValueType: returnType,
                            projection: scalar.Projection);
                    return Make(MemberMapKind.Explicit, sourceValueType: returnType);
                }

                if (configuration.HasNullSubstitute)
                    return SubstituteSource(name, type, configuration.NullSubstituteValue) is { } substituteSource
                        ? MakeBound(MemberMapKind.NullSubstitute, substituteSource)
                        : Make(MemberMapKind.NullSubstitute);
            }

            MemberPlan MakeBound(MemberMapKind kind, BoundSource source)
                => Make(kind, source.Path, source.Classified.Conversion,
                    sourceElement: source.Classified.SourceElement,
                    destinationElement: source.Classified.DestinationElement,
                    projection: source.Classified.Projection, nestedSource: source.Classified.NestedSource);

            var takesDefault = parameter is { } declared && TakesDefault(declared);

            MemberPlan Bound(BoundSource source)
            {
                var bound = MakeBound(source.Kind, source);
                return takesDefault && !bound.IsResolved
                    ? Make(MemberMapKind.Unmapped)
                    : bound;
            }

            // 2-5. Own property, flattening, an included member's property, flattening through it
            if (FindSource(name, type) is { } source)
                return Bound(source);

            // 6. Unflattening from the source's own members
            var parts = CanUnflatten(type) ? Unflatten(name, type, PartsSkipNull(parameter, configuration)) : null;
            if (parts is { Filled.Count: > 0 })
                return Make(MemberMapKind.Unflattened, parts: parts);

            // 6b. Flattening through a nullable struct, below every 1.3.1 binding, when exactly one path matches
            if (FindNullableStructSource(name, type) is { } throughStruct)
                return Bound(throughStruct);

            // 7. Nothing feeds this member; Strict still names the matched parts, unless a declared default stands in
            return Make(MemberMapKind.Unmapped, parts: takesDefault ? null : parts);
        }

        /// <summary>True when the map skips nulls and this kind of member takes the passed value.</summary>
        private bool KeepsPassedValue(MemberMapKind kind)
            => _skipsNull && kind is not (MemberMapKind.Ignored or MemberMapKind.Unmapped);

        /// <summary>True when the member keeps its value for a null source and takes no null of its own.</summary>
        private bool SkipsNullSourceValue(MemberMapKind kind, MemberConfiguration? configuration)
            => KeepsPassedValue(kind) && kind != MemberMapKind.NullSubstitute && configuration is not { AllowsNull: true };

        /// <summary>True when a null leaves a part as it is: the member is a property that skips nulls.</summary>
        private bool PartsSkipNull(ParameterInfo? parameter, MemberConfiguration? configuration)
            => parameter == null && SkipsNullSourceValue(MemberMapKind.Unflattened, configuration);

        /// <summary>The first source of a member: own, flattened, included, then included-flattened.</summary>
        private BoundSource? FindSource(string name, Type type)
        {
            if (FindProperty(_srcProperties, name) is { } own)
                return Bind(MemberMapKind.SourceMember, new SourcePath([own]), type);

            if (FindFlattenedPath(_srcType, name) is { } flattened)
                return BindFlattened(MemberMapKind.Flattened, new SourcePath(flattened), type);

            if (IncludedProperty(name) is { } included)
                return Bind(MemberMapKind.IncludedMember, included, type);

            return IncludedFlattenedPath(name) is { } includedPath
                ? BindFlattened(MemberMapKind.IncludedMember, includedPath, type)
                : null;
        }

        /// <summary>The source a name reads through a nullable struct, when exactly one such path exists.</summary>
        /// <remarks>Two or more paths leave the member unbound, as on 1.3.1, so no new build error appears.</remarks>
        private BoundSource? FindNullableStructSource(string name, Type type)
        {
            if (NullableStructPaths(name) is not [var only])
                return null;

            var kind = only.IncludedMember == null ? MemberMapKind.Flattened : MemberMapKind.IncludedMember;
            return BindFlattened(kind, only, type);
        }

        private BoundSource Bind(MemberMapKind kind, SourcePath path, Type type)
            => new(kind, path, Classify(path.LeafType, type));

        private BoundSource BindFlattened(MemberMapKind kind, SourcePath path, Type type)
        {
            if (CanAssignFlattenedLeaf(path.LeafType, type))
                return new BoundSource(kind, path, Classified.Copied);

            // A leaf keeps the projection it had without the option, a cast or a refusal; an enum pair is new, by name.
            var classified = ScalarConversion(path.LeafType, type) is { } scalar
                ? scalar with { Projection = scalar.Conversion is ConversionKind.Simple or ConversionKind.EnumByName ? scalar.Projection : ConversionKind.Incompatible }
                : Classified.NotConverted;
            return new BoundSource(kind, path, classified);
        }

        /// <summary>The source a NullSubstitute reads; none for a flattened leaf that cannot be the member.</summary>
        /// <remarks>An own or included property keeps its 1.3.1 binding; its value may still convert.</remarks>
        private BoundSource? SubstituteSource(string name, Type type, object? substitute)
        {
            if (FindSource(name, type) is not { } source)
                return null;

            var leaf = source.Path.LeafType;
            if (source.Path.IsFlattened && source.Classified.Conversion == ConversionKind.Incompatible)
                return IsNumericWidening(leaf, type) ? source with { Classified = Classify(leaf, type) } : null;

            return !source.Path.IsFlattened && KeepsEnumNumber(source.Classified, leaf, type, substitute)
                ? source with { Classified = source.Classified with
                    { Conversion = ConversionKind.EnumByNumber, Projection = ConversionKind.EnumByNumber } }
                : source;
        }

        /// <summary>True when an enum pair converts by number, not by name.</summary>
        /// <remarks>Only where both 1.3.1 paths threw: a nullable source, a substitute of the member's type.</remarks>
        private static bool KeepsEnumNumber(Classified classified, Type leaf, Type type, object? substitute)
            => classified.Conversion == ConversionKind.EnumByName
               && (Nullable.GetUnderlyingType(leaf) is null
                   || substitute is not { } value || !IsOrWidensToMember(value, type)
                   || TakesNumberOf(leaf, type));

        /// <summary>A non-nullable member of the source's underlying type takes the source's number.</summary>
        private static bool TakesNumberOf(Type leaf, Type type)
            => Nullable.GetUnderlyingType(type) is null
               && Enum.GetUnderlyingType(UnderlyingOrSame(leaf)) == Enum.GetUnderlyingType(type);

        private SourcePath? IncludedProperty(string name)
            => _included.Select(i => PropertyPathIn(i.Member, i.Properties, name)).FirstOrDefault(path => path != null);

        private SourcePath? IncludedFlattenedPath(string name)
            => _included.Select(i => FlattenedPathIn(i.Member, name)).FirstOrDefault(path => path != null);

        private static SourcePath? PropertyPathIn(PropertyInfo member, PropertyInfo[] properties, string name)
            => FindProperty(properties, name) is { } property ? new SourcePath([member, property], member) : null;

        private static SourcePath? FlattenedPathIn(PropertyInfo member, string name)
            => ThroughIncluded(member, FindFlattenedPath(IncludedType(member), name));

        private static SourcePath? NullableStructPathIn(PropertyInfo member, string name)
            => ThroughIncluded(member, FindFlattenedPathThroughNullableStruct(IncludedType(member), name));

        private static SourcePath? ThroughIncluded(PropertyInfo member, IReadOnlyList<PropertyInfo>? path)
            => path == null ? null : new SourcePath([member, .. path], member);

        private static bool CanUnflatten(Type type) => IsComplexType(type) && HasParameterlessConstructor(type);

        /// <summary>Every source that could feed <paramref name="name"/>: own, flattened or included.</summary>
        /// <remarks>Own unflattening ranks below included members, so it is listed to report the overlap.</remarks>
        private List<SourcePath> Candidates(string name, Type type)
        {
            List<SourcePath> candidates = [];
            if (FindProperty(_srcProperties, name) is { } own)
                candidates.Add(new SourcePath([own]));
            else if (FindFlattenedPath(_srcType, name) is { } ownPath)
                candidates.Add(new SourcePath(ownPath));
            else if (CanUnflatten(type) && Unflatten(name, type, skipsNull: false) is { Filled: [var first, ..] })
                candidates.Add(new SourcePath([first.Source]));

            foreach (var (member, properties) in _included)
            {
                var path = PropertyPathIn(member, properties, name) ?? FlattenedPathIn(member, name);
                if (path != null)
                    candidates.Add(path);
            }

            return candidates;
        }

        /// <summary>Every path a name reads through a nullable struct: own, then each included member's.</summary>
        private List<SourcePath> NullableStructPaths(string name)
        {
            List<SourcePath> candidates = [];
            if (FindFlattenedPathThroughNullableStruct(_srcType, name) is { } own)
                candidates.Add(new SourcePath(own));

            candidates.AddRange(_included.Select(i => NullableStructPathIn(i.Member, name)).OfType<SourcePath>());
            return candidates;
        }

        /// <summary>The parts a name matches among the source's own properties, with how each converts.</summary>
        private PartMatches Unflatten(string prefix, Type nestedType, bool skipsNull)
        {
            List<UnflattenPart> filled = [];
            List<UnflattenPart> unfilled = [];
            foreach (var nested in WritableProperties(nestedType))
            {
                if (FindProperty(_srcProperties, prefix + nested.Name) is not { } source)
                    continue;

                var value = PartValue($"{prefix}.{nested.Name}", source, nested.PropertyType, skipsNull);
                var part = new UnflattenPart(source, nested, value);
                if (part.Value.IsMapped)
                    filled.Add(part);
                else
                    unfilled.Add(part);
            }

            return new PartMatches(filled, unfilled);
        }

        /// <summary>The plan of one part: the source as it is, or, with the option on, a scalar conversion.</summary>
        private MemberPlan PartValue(string name, PropertyInfo source, Type type, bool skipsNull)
        {
            var classified = IsDirectlyAssignable(source.PropertyType, type)
                ? Classified.Copied
                : ScalarConversion(source.PropertyType, type) ?? Classified.NotConverted;
            var isConverted = classified.Conversion == ConversionKind.TypeConverter;
            return new MemberPlan
            {
                Name = name,
                Type = type,
                Kind = MemberMapKind.SourceMember,
                Source = new SourcePath([source]),
                SourceValueType = source.PropertyType,
                Conversion = classified.Conversion,
                ProjectionConversion = isConverted ? ConversionKind.TypeConverter : classified.Projection,
                Converter = isConverted ? ConverterFor(source.PropertyType, type) : null,
                SkipsNull = skipsNull,
            };
        }

        // ── Conversion order (spec 13.3) ─────────────────────────────────────

        /// <summary>The conversion Map applies and the one ProjectTo applies.</summary>
        /// <remarks>ProjectTo uses the conversion without a converter, or the converter if none other exists.</remarks>
        private Classified Classify(Type source, Type destination)
        {
            var withoutConverters = ClassifyWithoutConverters(
                source, destination, out var sourceElement, out var destinationElement);

            // A type converter ranks above a dictionary, collection or nested map, and below earlier conversions.
            var converted = ConverterFor(source, destination) != null
                            && withoutConverters is ConversionKind.Dictionary or ConversionKind.Collection
                                or ConversionKind.NestedMap or ConversionKind.Incompatible;
            if (!converted && withoutConverters == ConversionKind.Incompatible
                && NestedSourceByMap(source, destination) is { } nestedSource)
                return new Classified(
                    ConversionKind.NestedMap, withoutConverters, sourceElement, destinationElement, nestedSource);

            if (!converted && withoutConverters == ConversionKind.Incompatible && HandlesSimply(source, destination))
                return new Classified(ConversionKind.Simple, ProjectionOfSimple(source, destination), null, null);

            var conversion = converted ? ConversionKind.TypeConverter : withoutConverters;
            var projection = withoutConverters == ConversionKind.Incompatible ? conversion : withoutConverters;
            return new Classified(conversion, projection, sourceElement, destinationElement);
        }

        /// <summary>True when the items build a list, an array or a set; a registered map of a set pair wins.</summary>
        private bool IsBuiltCollection(
            Type source, Type destination, [NotNullWhen(true)] out Type? sourceElement, [NotNullWhen(true)] out Type? destinationElement)
        {
            if (IsCollectionMapping(source, destination, out sourceElement, out destinationElement)
                && !(CollectionShape.IsSet(destination) && HasRegisteredMap(source, destination)))
                return true;

            sourceElement = destinationElement = null;
            return false;
        }

        /// <summary>True when the pair, a base class or an implementer has a map, generated pairs included.</summary>
        private bool HasRegisteredMap(Type source, Type destination)
        {
            for (var type = source; type != null; type = type.BaseType)
            {
                if (registeredPairs.Contains((type, destination)))
                    return true;
            }

            return HasInstanceMapCandidate(registeredPairs, source, destination)
                   || GeneratedMapRegistry.HasMapping(source, destination);
        }

        /// <summary>The converter registered for the pair; with the option on, its nullable forms too.</summary>
        /// <remarks>The exact pair first, then each nullable form, so the table never bypasses a converter.</remarks>
        private TypeConverterEntry? ConverterFor(Type source, Type destination)
        {
            var exact = typeConverters.GetValueOrDefault((source, destination));
            if (exact != null || !convertsSimpleTypes)
                return exact;

            var sources = new[] { UnderlyingOrSame(source), NullableOrSame(UnderlyingOrSame(source)) };
            var destinations = new[] { UnderlyingOrSame(destination), NullableOrSame(UnderlyingOrSame(destination)) };
            return destinations
                .SelectMany(to => sources.Select(from => typeConverters.GetValueOrDefault((from, to))))
                .FirstOrDefault(entry => entry != null);
        }

        /// <summary>How each item converts when no map serves it; null when items copy or need no conversion.</summary>
        private MemberPlan? ElementPlan(
            string name, ConversionKind conversion, Type? valueType, Type type, Type? sourceElement, Type? destinationElement)
        {
            if (conversion == ConversionKind.Collection && sourceElement != null && destinationElement != null)
                return ConvertingElement(name, sourceElement, destinationElement);

            return conversion == ConversionKind.Dictionary && valueType != null
                   && IsDictionaryMapping(valueType, type, out _, out var sourceValue, out _, out var destinationValue)
                ? ConvertingElement(name, sourceValue, destinationValue)
                : null;
        }

        /// <summary>The conversion of one item: a converter first, else the option's conversions.</summary>
        private MemberPlan? ConvertingElement(string name, Type source, Type destination)
        {
            if (IsDirectlyAssignable(source, destination))
                return null;

            var converter = ConverterFor(source, destination);
            var conversion = converter != null
                ? ConversionKind.TypeConverter
                : ScalarConversion(source, destination)?.Conversion;
            return conversion is not { } kind
                ? null
                : new MemberPlan
                {
                    Name = name,
                    Type = destination,
                    Kind = MemberMapKind.SourceMember,
                    Conversion = kind,
                    ProjectionConversion = kind == ConversionKind.Simple ? ProjectionOfSimple(source, destination) : ConversionKind.Incompatible,
                    SourceValueType = source,
                    Converter = converter,
                };
        }

        private bool HandlesSimply(Type source, Type destination)
            => convertsSimpleTypes && SimpleConversions.Handles(source, destination);

        /// <summary>A query runs enum to text; every other pair it casts or refuses, as without the option.</summary>
        private static ConversionKind ProjectionOfSimple(Type source, Type destination)
            => SimpleConversions.RunsInQuery(source, destination) ? ConversionKind.Simple : ConversionKind.Incompatible;

        /// <summary>How a leaf or a MapFrom result becomes the member: today's rules, a converter, the table.</summary>
        /// <remarks>Null when the option is off or the pair is not a scalar one.</remarks>
        private Classified? ScalarConversion(Type source, Type destination)
        {
            if (!convertsSimpleTypes)
                return null;

            var classified = Classify(source, destination);
            return classified.Conversion is ConversionKind.NumericWidening or ConversionKind.SameEnumNullability
                or ConversionKind.NullableToValue or ConversionKind.EnumByName or ConversionKind.TypeConverter
                or ConversionKind.Simple
                ? classified
                : null;
        }

        /// <summary>How Map maps an interface or a struct member; none when no registered map takes it.</summary>
        /// <remarks>The type's own map, else the class map of the instance an interface holds.</remarks>
        private NestedSource? NestedSourceByMap(Type source, Type destination)
        {
            if (!(source.IsInterface || IsComplexStruct(source)) || destination.IsAssignableFrom(source))
                return null;
            if (registeredPairs.Contains((source, destination)))
                return NestedSource.Declared;
            return HasInstanceMapCandidate(registeredPairs, source, destination) ? NestedSource.ByInstance : null;
        }

        private ConversionKind ClassifyWithoutConverters(
            Type source, Type destination, out Type? sourceElement, out Type? destinationElement)
        {
            sourceElement = destinationElement = null;

            if (IsDirectlyAssignable(source, destination)) return ConversionKind.Direct;
            if (IsNumericWidening(source, destination)) return ConversionKind.NumericWidening;
            if (IsSameEnumNullabilityDiff(source, destination)) return ConversionKind.SameEnumNullability;
            if (IsSameValueTypeNullabilityDiff(source, destination)) return ConversionKind.NullableToValue;
            if (IsEnumMapping(source, destination)) return ConversionKind.EnumByName;
            if (IsDictionaryMapping(source, destination, out _, out _, out _, out _)) return ConversionKind.Dictionary;
            if (IsBuiltCollection(source, destination, out sourceElement, out destinationElement)) return ConversionKind.Collection;
            if (MapsAsNestedPair(source, destination)) return ConversionKind.NestedMap;
            return ConversionKind.Incompatible;
        }
    }
}
