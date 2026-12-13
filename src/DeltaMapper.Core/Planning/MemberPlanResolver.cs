using System.Reflection;
using DeltaMapper.Configuration;
using static DeltaMapper.Planning.TypeInspection;

namespace DeltaMapper.Planning;

/// <summary>Resolves a type map once, at build, into a <see cref="TypeMapPlan"/> shared by Map and ProjectTo.</summary>
internal static class MemberPlanResolver
{
    internal static TypeMapPlan Resolve(
        TypeMapConfiguration typeMap,
        IReadOnlyDictionary<(Type, Type), Func<object?, object?>> typeConverters)
    {
        var resolver = new Resolver(typeMap, typeConverters);
        return resolver.Resolve();
    }

    private sealed class Resolver(
        TypeMapConfiguration typeMap,
        IReadOnlyDictionary<(Type, Type), Func<object?, object?>> typeConverters)
    {
        private readonly Type _srcType = typeMap.SourceType;
        private readonly Type _dstType = typeMap.DestinationType;
        private readonly bool _hasParameterlessConstructor = HasParameterlessConstructor(typeMap.DestinationType);
        private readonly PropertyInfo[] _srcProperties = MatchableProperties(typeMap.SourceType);

        private readonly (PropertyInfo Member, PropertyInfo[] Properties)[] _included =
            typeMap.IncludedMembers.Select(m => (m, MatchableProperties(m.PropertyType))).ToArray();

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
            };
        }

        // ── Constructor selection ────────────────────────────────────────────

        /// <summary>The public constructor to use; null when the parameterless constructor builds the type.</summary>
        private (ConstructorInfo Constructor, IReadOnlyList<MemberPlan> Parameters)? SelectConstructor()
        {
            var constructors = _dstType.GetConstructors(BindingFlags.Public | BindingFlags.Instance)
                .OrderByDescending(c => c.GetParameters().Length)
                .ToArray();

            foreach (var constructor in constructors)
            {
                var parameters = constructor.GetParameters().Select(ResolveParameter).ToArray();
                if (parameters.All(Resolves))
                    return (constructor, parameters);
            }

            if (constructors.Length == 0)
            {
                if (_hasParameterlessConstructor && !_dstType.IsAbstract)
                    return null;

                throw new DeltaMapperException(
                    $"No constructor of '{_dstType.Name}' can be used for {_srcType.Name} → {_dstType.Name}: " +
                    "it has no public constructor. Add one or use ConstructUsing.");
            }

            var largest = constructors[0];
            var unresolved = largest.GetParameters().Select(ResolveParameter).Where(p => !Resolves(p)).Select(p => p.Name);
            var signature = $"{_dstType.Name}({string.Join(", ", largest.GetParameters().Select(p => $"{p.ParameterType.Name} {p.Name}"))})";
            throw new DeltaMapperException(
                $"No constructor of '{_dstType.Name}' can be used for {_srcType.Name} → {_dstType.Name}. " +
                $"Unresolved parameters of {signature}: {string.Join(", ", unresolved)}. " +
                "Match them to source members by name, configure them with ForMember, or use ConstructUsing.");
        }

        /// <summary>Resolved by any ForMember or same-named property (as in 1.2.0), or a convertible source.</summary>
        private static bool Resolves(MemberPlan parameter)
            => parameter.Configuration != null
               || parameter.Kind == MemberMapKind.SourceMember
               || (parameter.Kind != MemberMapKind.Unmapped && parameter.Conversion != ConversionKind.Incompatible);

        private MemberPlan ResolveParameter(ParameterInfo parameter)
        {
            var name = parameter.Name!;
            var property = _dstType.GetProperties(BindingFlags.Public | BindingFlags.Instance)
                .FirstOrDefault(p => p.GetIndexParameters().Length == 0
                                     && p.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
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
            return nonNullableValueType ? Activator.CreateInstance(type) : null;
        }

        // ── Resolution order (spec 5.2) ──────────────────────────────────────

        private MemberPlan ResolveMember(
            string name, Type type, ParameterInfo? parameter, PropertyInfo? property, object? fallback)
        {
            var configuration = typeMap.MemberConfigurations
                .FirstOrDefault(mc => mc.DestinationMemberName.Equals(name, StringComparison.OrdinalIgnoreCase));
            var candidates = _included.Length == 0 ? [] : Candidates(name, type);

            MemberPlan Make(MemberMapKind kind, SourcePath? source = null, ConversionKind conversion = ConversionKind.Direct,
                Type? sourceValueType = null, Type? sourceElement = null, Type? destinationElement = null,
                IReadOnlyList<UnflattenPart>? parts = null, ConversionKind? projection = null)
                => new()
                {
                    Name = name,
                    Type = type,
                    Parameter = parameter,
                    Property = property,
                    Kind = kind,
                    Source = source,
                    Conversion = conversion,
                    ProjectionConversion = projection ?? conversion,
                    SourceValueType = sourceValueType ?? source?.LeafType,
                    SourceElementType = sourceElement,
                    DestinationElementType = destinationElement,
                    UnflattenParts = parts ?? [],
                    Configuration = configuration,
                    Fallback = fallback,
                    Candidates = candidates,
                };

            // 1. Explicit configuration
            if (configuration != null)
            {
                if (configuration.IsIgnored)
                    return Make(MemberMapKind.Ignored);

                if (configuration.CustomResolver != null)
                {
                    var returnType = configuration.ResolverReturnType;
                    if (returnType != null
                        && IsCollectionMapping(returnType, type, out var se, out var de)
                        && !IsDirectlyAssignable(returnType, type))
                        return Make(MemberMapKind.Explicit, conversion: ConversionKind.Collection,
                            sourceValueType: returnType, sourceElement: se, destinationElement: de);
                    if (NeedsRecursiveMapping(returnType, type))
                        return Make(MemberMapKind.Explicit, conversion: ConversionKind.NestedMap, sourceValueType: returnType);
                    return Make(MemberMapKind.Explicit, sourceValueType: returnType);
                }

                if (configuration.HasNullSubstitute)
                {
                    // The source of the value to substitute: the own property, else an included member's.
                    var substituteSource = FindProperty(_srcProperties, name) is { } ownSource
                        ? new SourcePath([ownSource])
                        : IncludedProperty(name);
                    return Make(MemberMapKind.NullSubstitute, substituteSource);
                }
            }

            // 2. The source's own property of the same name
            var own = FindProperty(_srcProperties, name);
            if (own != null)
            {
                var conversion = Classify(own.PropertyType, type, out var projection, out var se, out var de);
                return Make(MemberMapKind.SourceMember, new SourcePath([own]), conversion,
                    sourceElement: se, destinationElement: de, projection: projection);
            }

            // 3. Flattening from the source's own members
            var flattened = FindFlattenedPath(_srcType, name);
            if (flattened != null)
            {
                var path = new SourcePath(flattened);
                var conversion = CanAssignFlattenedLeaf(path.LeafType, type)
                    ? ConversionKind.Direct
                    : ConversionKind.Incompatible;
                return Make(MemberMapKind.Flattened, path, conversion);
            }

            // 4. An included member's property of the same name, in IncludeMembers order
            if (IncludedProperty(name) is { } included)
            {
                var conversion = Classify(included.LeafType, type, out var projection, out var se, out var de);
                return Make(MemberMapKind.IncludedMember, included, conversion,
                    sourceElement: se, destinationElement: de, projection: projection);
            }

            // 5. Flattening through an included member, in IncludeMembers order
            if (IncludedFlattenedPath(name) is { } includedPath)
            {
                var conversion = CanAssignFlattenedLeaf(includedPath.LeafType, type)
                    ? ConversionKind.Direct
                    : ConversionKind.Incompatible;
                return Make(MemberMapKind.IncludedMember, includedPath, conversion);
            }

            // 6. Unflattening from the source's own members
            if (CanUnflatten(type) && Unflatten(name, type) is { Count: > 0 } parts)
                return Make(MemberMapKind.Unflattened, parts: parts);

            // 7. Nothing feeds this member
            return Make(MemberMapKind.Unmapped);
        }

        private SourcePath? IncludedProperty(string name)
            => _included.Select(i => PropertyPathIn(i.Member, i.Properties, name)).FirstOrDefault(path => path != null);

        private SourcePath? IncludedFlattenedPath(string name)
            => _included.Select(i => FlattenedPathIn(i.Member, name)).FirstOrDefault(path => path != null);

        private static SourcePath? PropertyPathIn(PropertyInfo member, PropertyInfo[] properties, string name)
            => FindProperty(properties, name) is { } property ? new SourcePath([member, property], member) : null;

        private static SourcePath? FlattenedPathIn(PropertyInfo member, string name)
            => FindFlattenedPath(member.PropertyType, name) is { } path ? new SourcePath([member, .. path], member) : null;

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
            else if (CanUnflatten(type) && Unflatten(name, type) is { Count: > 0 } parts)
                candidates.Add(new SourcePath([parts[0].Source]));

            foreach (var (member, properties) in _included)
            {
                var path = PropertyPathIn(member, properties, name) ?? FlattenedPathIn(member, name);
                if (path != null)
                    candidates.Add(path);
            }

            return candidates;
        }

        private List<UnflattenPart> Unflatten(string prefix, Type nestedType)
        {
            var parts = new List<UnflattenPart>();
            foreach (var nested in WritableProperties(nestedType))
            {
                var source = FindProperty(_srcProperties, prefix + nested.Name);
                if (source != null && IsDirectlyAssignable(source.PropertyType, nested.PropertyType))
                    parts.Add(new UnflattenPart(source, nested));
            }

            return parts;
        }

        // ── Conversion order (spec 13.3) ─────────────────────────────────────

        /// <summary>The conversion Map applies; <paramref name="projection"/> is the one ProjectTo applies.</summary>
        /// <remarks>ProjectTo uses the conversion without a converter, or the converter if none other exists.</remarks>
        private ConversionKind Classify(
            Type source, Type destination, out ConversionKind projection, out Type? sourceElement, out Type? destinationElement)
        {
            var withoutConverters = ClassifyWithoutConverters(source, destination, out sourceElement, out destinationElement);

            // A type converter ranks above a dictionary, collection or nested map, and below earlier conversions.
            var converted = typeConverters.ContainsKey((source, destination))
                            && withoutConverters is ConversionKind.Dictionary or ConversionKind.Collection
                                or ConversionKind.NestedMap or ConversionKind.Incompatible;
            var conversion = converted ? ConversionKind.TypeConverter : withoutConverters;

            projection = withoutConverters == ConversionKind.Incompatible ? conversion : withoutConverters;
            return conversion;
        }

        private static ConversionKind ClassifyWithoutConverters(
            Type source, Type destination, out Type? sourceElement, out Type? destinationElement)
        {
            sourceElement = destinationElement = null;

            if (IsDirectlyAssignable(source, destination)) return ConversionKind.Direct;
            if (IsNumericWidening(source, destination)) return ConversionKind.NumericWidening;
            if (IsSameEnumNullabilityDiff(source, destination)) return ConversionKind.SameEnumNullability;
            if (IsSameValueTypeNullabilityDiff(source, destination)) return ConversionKind.NullableToValue;
            if (IsEnumMapping(source, destination)) return ConversionKind.EnumByName;
            if (IsDictionaryMapping(source, destination, out _, out _, out _, out _)) return ConversionKind.Dictionary;
            if (IsCollectionMapping(source, destination, out sourceElement, out destinationElement)) return ConversionKind.Collection;
            if (MapsAsNestedPair(source, destination)) return ConversionKind.NestedMap;
            return ConversionKind.Incompatible;
        }
    }
}
