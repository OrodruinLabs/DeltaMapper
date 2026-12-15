using System.Diagnostics.CodeAnalysis;
using DeltaMapper.Configuration.Strict;
using DeltaMapper.Runtime;
using System.Linq.Expressions;
using System.Reflection;
using DeltaMapper.Planning;
using static DeltaMapper.Planning.TypeInspection;

namespace DeltaMapper.Projection;

/// <summary>Builds the projection expression for a type pair from its member plan.</summary>
/// <remarks>A destination member whose source the projection cannot express makes the build throw.</remarks>
[RequiresUnreferencedCode(RuntimeMapMessages.Reflects)]
[RequiresDynamicCode(RuntimeMapMessages.Reflects)]
internal static class ProjectionBuilder
{
    private static readonly MethodInfo SelectMethod = typeof(Enumerable).GetMethods()
        .First(m => m.Name == nameof(Enumerable.Select)
                    && m.GetParameters().Length == 2
                    && m.GetParameters()[1].ParameterType.GetGenericTypeDefinition() == typeof(Func<,>));

    private static readonly MethodInfo ToListMethod = typeof(Enumerable).GetMethod(nameof(Enumerable.ToList))!;
    private static readonly MethodInfo ToArrayMethod = typeof(Enumerable).GetMethod(nameof(Enumerable.ToArray))!;

    internal static LambdaExpression Build(Type sourceType, Type destinationType, MapperConfiguration config)
    {
        var plan = config.GetPlan(sourceType, destinationType) ?? throw MissingMap(sourceType, destinationType);

        var parameter = Expression.Parameter(sourceType, "src");
        var builder = new Builder(config, (sourceType, destinationType));
        var body = builder.Construct(plan, parameter, nested: false);
        return Expression.Lambda(typeof(Func<,>).MakeGenericType(sourceType, destinationType), body, parameter);
    }

    private static DeltaMapperException MissingMap(Type sourceType, Type destinationType)
    {
        var source = TypeDisplay.Name(sourceType);
        var destination = TypeDisplay.Name(destinationType);
        return new($"No mapping configuration found for {source} → {destination}. " +
                   $"Register a map with CreateMap<{source}, {destination}>() in a Profile.");
    }

    /// <summary>One type test of a dispatch chain and the construction behind it.</summary>
    private readonly record struct DerivedArm(Type SourceType, Expression Construction);

    [RequiresUnreferencedCode(RuntimeMapMessages.Reflects)]
    [RequiresDynamicCode(RuntimeMapMessages.Reflects)]
    private sealed class Builder(MapperConfiguration config, (Type, Type) root)
    {
        // Pairs being built on the current path, to stop self-referential recursion.
        private readonly HashSet<(Type, Type)> _visited = [root];

        // ── Construction ────────────────────────────────────────────────────

        /// <summary>The pair's construction, behind a type test per linked derived map when it has links.</summary>
        public Expression Construct(TypeMapPlan plan, Expression source, bool nested)
        {
            var construction = ConstructPlan(plan, source, nested);
            return plan.Links.Count == 0 ? construction : DispatchToDerived(plan, source, nested, construction);
        }

        /// <summary>A conditional chain that tests the most derived source first and ends in the base map.</summary>
        private Expression DispatchToDerived(TypeMapPlan plan, Expression source, bool nested, Expression baseConstruction)
        {
            var chain = ConvertIfNeeded(baseConstruction, plan.DestinationType);
            foreach (var arm in DerivedArms(plan, source, nested).AsEnumerable().Reverse())
            {
                chain = Expression.Condition(
                    Expression.TypeIs(source, arm.SourceType), ConvertIfNeeded(arm.Construction, plan.DestinationType), chain);
            }

            return chain;
        }

        /// <summary>The arms linked below <paramref name="plan"/>, each before the map it derives from.</summary>
        private List<DerivedArm> DerivedArms(TypeMapPlan plan, Expression source, bool nested)
        {
            var arms = new List<DerivedArm>();
            foreach (var link in plan.Links)
            {
                var derived = config.GetPlan(link.Source, link.Destination)
                    ?? throw new DeltaMapperException(
                        $"The map {TypeDisplay.Name(plan.SourceType)} → {TypeDisplay.Name(plan.DestinationType)} links " +
                        $"{TypeDisplay.Name(link.Source)} → {TypeDisplay.Name(link.Destination)}, which is not registered.");

                // Each arm counts the maps above it as visited, so an inherited self-reference is left out of all.
                arms.AddRange(Visiting(link, () =>
                {
                    var below = DerivedArms(derived, source, nested);
                    below.Add(new DerivedArm(derived.SourceType, ConstructPlan(derived, Expression.Convert(source, derived.SourceType), nested)));
                    return below;
                }));
            }

            return arms;
        }

        private Expression ConstructPlan(TypeMapPlan plan, Expression source, bool nested)
        {
            RefuseUnsupported(plan, nested);

            NewExpression construction;
            var bindings = new List<MemberBinding>();
            if (plan.Constructor == null)
            {
                construction = Expression.New(plan.DestinationType);
            }
            else if (CanUseInitializer(plan))
            {
                // A type with a parameterless constructor and public setters projects as new T { ... }.
                construction = Expression.New(plan.DestinationType);
                foreach (var parameter in plan.ConstructorParameters)
                {
                    var value = Value(plan, parameter, source);
                    if (value != null)
                        bindings.Add(Expression.Bind(parameter.Property!, ConvertIfNeeded(value, parameter.Type)));
                }
            }
            else
            {
                var args = plan.ConstructorParameters
                    .Select(p => ConvertIfNeeded(ArgumentValue(plan, p, source), p.Type))
                    .ToArray();

                // Member info lets providers compose operators after the projection; only the type's own members fit.
                var withMembers = plan.ConstructorParameters.All(p => p.Property is { } property
                                                                      && property.PropertyType == p.Type
                                                                      && property.DeclaringType == plan.DestinationType);
                construction = withMembers && args.Length > 0
                    ? Expression.New(plan.Constructor, args, plan.ConstructorParameters.Select(p => (MemberInfo)p.Property!))
                    : Expression.New(plan.Constructor, args);
            }

            foreach (var member in plan.Properties)
            {
                var value = Value(plan, member, source);
                if (value != null)
                    bindings.Add(Expression.Bind(member.Property!, ConvertIfNeeded(value, member.Type)));
            }

            return bindings.Count == 0 ? construction : Expression.MemberInit(construction, bindings);
        }

        private static void RefuseUnsupported(TypeMapPlan plan, bool nested)
        {
            if (plan.ProjectionBlocker is not { } blocker)
                return;

            throw new DeltaMapperException(
                $"ProjectTo does not support {blocker} in {(nested ? "nested map " : "")}" +
                $"{TypeDisplay.Name(plan.SourceType)} → {TypeDisplay.Name(plan.DestinationType)}. " +
                "Remove it from the map configuration or use Map() instead.");
        }

        // ── One value per member ────────────────────────────────────────────

        /// <summary>The member's value, or null when it gets none (ignored, unmapped, self-referential).</summary>
        private Expression? Value(TypeMapPlan plan, MemberPlan member, Expression source)
        {
            switch (member.Kind)
            {
                case MemberMapKind.Ignored:
                case MemberMapKind.Unmapped:
                    return null;

                case MemberMapKind.Explicit:
                {
                    var lambda = member.Configuration!.SourceExpression!;
                    var body = new ParameterRewriter(lambda.Parameters[0], source).Visit(lambda.Body);
                    return member.ProjectionConversion switch
                    {
                        ConversionKind.Collection => Collection(plan, member, body),
                        ConversionKind.NestedMap => Nested(plan, member, body, member.SourceValueType!),
                        ConversionKind.Direct => body,
                        _ => Convert(plan, member, body),
                    };
                }

                case MemberMapKind.NullSubstitute:
                    return NullSubstitute(plan, member, source);

                case MemberMapKind.Unflattened:
                {
                    var bindings = member.UnflattenParts.Select(part => PartBinding(plan, part, source));
                    return Expression.MemberInit(Expression.New(member.Type), bindings);
                }

                default:
                    return ReadAndConvert(plan, member, source, member.Source!);
            }
        }

        /// <summary>The binding of one part of an unflattened member, converted as an own property is.</summary>
        /// <remarks>A part a type converter serves is refused: a query would give another value than Map.</remarks>
        private MemberBinding PartBinding(TypeMapPlan plan, UnflattenPart part, Expression source)
        {
            var converted = part.Value.ProjectionConversion == ConversionKind.TypeConverter
                ? null
                : Convert(plan, part.Value, Expression.Property(source, part.Source));
            return converted is { } value
                ? Expression.Bind(part.NestedDestination, ConvertIfNeeded(value, part.NestedDestination.PropertyType))
                : throw NoConversion(plan, part.Value, part.Value.SourceValueType);
        }

        /// <summary>The path's value as the member; a null nullable struct on it gives what Map leaves.</summary>
        private Expression? ReadAndConvert(TypeMapPlan plan, MemberPlan member, Expression source, SourcePath path)
        {
            var (value, isPresent) = Read(source, path);
            if (isPresent is null)
                return Convert(plan, member, value);

            return Convert(plan, member, value) is { } converted
                ? Expression.Condition(isPresent, ConvertIfNeeded(converted, member.Type), WhenAbsent(member))
                : null;
        }

        /// <summary>What Map leaves for a null struct on the path: a value parameter's fallback or default.</summary>
        private static Expression WhenAbsent(MemberPlan member)
            => IsNonNullableValueType(member.Type) && member.Fallback is { } fallback
                ? Expression.Constant(fallback, member.Type)
                : Expression.Default(member.Type);

        private Expression? Convert(TypeMapPlan plan, MemberPlan member, Expression access)
        {
            switch (member.ProjectionConversion)
            {
                case ConversionKind.Direct:
                case ConversionKind.SameEnumNullability:
                case ConversionKind.EnumByNumber:
                    return ConvertIfNeeded(access, member.Type);

                case ConversionKind.NumericWidening:
                case ConversionKind.NullableToValue:
                    return CastDefaultingNull(member, access);

                case ConversionKind.EnumByName:
                    // Reading a path or a MapFrom as nullable keeps a null from reaching the CASE's no-match value.
                    return EnumByName(member, member.Source is { IsFlattened: false } ? access : ConvertIfNeeded(access, NullableOrSame(access.Type)));

                case ConversionKind.Simple:
                    return EnumToText(access);

                case ConversionKind.Collection:
                    return Collection(plan, member, access);

                case ConversionKind.NestedMap:
                    return Nested(plan, member, access, member.SourceValueType!);

                case ConversionKind.Dictionary:
                    throw Refusal(plan, member, "is a dictionary that needs conversion, which is not supported in projections.");

                default:
                    return CastOrNestStruct(plan, member, access);
            }
        }

        /// <summary>Unconvertible by Map: tries a struct nest, then a cast.</summary>
        /// <remarks>A pair none of these handles is refused, naming the type converter when one covers it.</remarks>
        private Expression? CastOrNestStruct(TypeMapPlan plan, MemberPlan member, Expression access)
        {
            if (member.SourceValueType is { } sourceType && IsComplexStruct(sourceType)
                && (IsComplexStruct(member.Type) || IsComplexType(member.Type))
                && config.GetPlan(sourceType, member.Type) != null)
                return Nested(plan, member, access, sourceType);

            if (CastDefaultingNull(member, access) is { } cast)
                return cast;

            throw NoConversion(plan, member, member.SourceValueType);
        }

        /// <summary>The refusal for a pair a projection cannot convert; names a covering type converter.</summary>
        private static DeltaMapperException NoConversion(TypeMapPlan plan, MemberPlan member, Type? sourceType)
            => member.ProjectionConversion == ConversionKind.TypeConverter
                ? Refusal(plan, member,
                    $"is converted by a type converter ({TypeDisplay.NameOrUnknown(sourceType)} to {TypeDisplay.Name(member.Type)}), " +
                    "which cannot run inside a query. Use MapFrom with an expression, or map in memory.")
                : Refusal(plan, member, $"has no conversion from {TypeDisplay.NameOrUnknown(sourceType)} to {TypeDisplay.Name(member.Type)}.");

        /// <summary>Casts to the member's type; a null direct nullable leaf into a struct gives default.</summary>
        /// <remarks>The cast sits under a null test, which EF cannot strip; a flattened path fails on a null.</remarks>
        private static Expression? CastDefaultingNull(MemberPlan member, Expression access)
        {
            if (Nullable.GetUnderlyingType(access.Type) is not { } valueType
                || !IsNonNullableValueType(member.Type)
                || member.Source is { IsFlattened: true })
                return TryCast(access, member.Type);

            if (valueType == member.Type)
                return Expression.Coalesce(access, Expression.Default(member.Type));

            if (TryCast(access, member.Type) is not { } cast)
                return null;

            var isPresent = Expression.NotEqual(access, Expression.Constant(null, access.Type));
            return Expression.Condition(isPresent, cast, Expression.Default(member.Type));
        }

        /// <summary>The source value, or the substitute for a null; with no source, the substitute alone.</summary>
        private Expression? NullSubstitute(TypeMapPlan plan, MemberPlan member, Expression source)
        {
            var substituteValue = member.Configuration!.NullSubstituteValue;
            var nullIntoValueMember = substituteValue == null && IsNonNullableValueType(member.Type);
            if (member.Source is null or { IsFlattened: true })
            {
                Expression substitute = nullIntoValueMember
                    ? Expression.Default(member.Type)
                    : SubstituteAs(substituteValue, member.Type);
                return member.Source is null ? substitute : FlattenedOrSubstitute(plan, member, source, member.Source, substitute);
            }

            var access = Access(source, member.Source);
            // Coalesce only makes sense when the source can actually be null.
            if (IsNonNullableValueType(access.Type))
                return member.Conversion == ConversionKind.Simple ? Convert(plan, member, access) : access;

            if (nullIntoValueMember)
                return CastDefaultingNull(member, access) ?? throw NoConversion(plan, member, access.Type);

            if (NeedsMapping(member, access))
                return SubstituteOrMapped(plan, member, access, substituteValue);

            if (substituteValue is { } value && IsOrWidensToMember(value, member.Type))
            {
                var resultType = NullableOrSame(member.Type);
                return Expression.Coalesce(ConvertIfNeeded(access, resultType), SubstituteAs(value, resultType));
            }

            return Expression.Coalesce(access, Expression.Constant(substituteValue, access.Type));
        }

        /// <summary>The flattened value as the plain member has it, or the substitute for a null on its path.</summary>
        /// <remarks>The path's last value counts too, so no conversion reads a null.</remarks>
        private Expression? FlattenedOrSubstitute(
            TypeMapPlan plan, MemberPlan member, Expression source, SourcePath path, Expression substitute)
        {
            var (value, _) = Read(source, path);
            if (Convert(plan, member, value) is not { } converted)
                return null;

            var result = ConvertIfNeeded(converted, member.Type);
            if (path.Properties.All(property => IsNonNullableValueType(property.PropertyType)))
                return result;

            // Under a Not, EF Core removes the null tests inside ReadOrNull; under a bare comparison it keeps them.
            return Expression.Condition(Expression.Not(IsNull(ReadOrNull(source, path))), result, substitute);
        }

        /// <summary>The path's last value, or null for a null on the way to it.</summary>
        /// <remarks>EF Core removes tests of this shape; 8 and 9 throw on one it keeps for a complex type.</remarks>
        private static Expression ReadOrNull(Expression source, SourcePath path)
        {
            var access = source;
            var reached = source;
            for (var hop = 0; hop < path.Properties.Count; hop++)
            {
                var property = path.Properties[hop];
                access = Expression.Property(ReadableOwner(access, property), property);
                var isLast = hop == path.Properties.Count - 1;
                if (!isLast && IsNonNullableValueType(access.Type))
                    continue;

                var value = isLast ? ConvertIfNeeded(access, NullableOrSame(access.Type)) : access;
                reached = ReferenceEquals(reached, source)
                    ? value
                    : Expression.Condition(IsNull(reached), Expression.Constant(null, value.Type), value);
            }

            return reached;
        }

        private static BinaryExpression IsNull(Expression value) => Expression.Equal(value, Expression.Constant(null, value.Type));

        /// <summary>True when 1.3.1 threw on the pair, so the source is mapped, not cast.</summary>
        /// <remarks>The planner leaves an enum pair by name only where 1.3.1 threw; the rest keep their cast.</remarks>
        private static bool NeedsMapping(MemberPlan member, Expression access)
            => member.ProjectionConversion switch
            {
                ConversionKind.EnumByName or ConversionKind.Simple => true,
                ConversionKind.Incompatible => member.Conversion == ConversionKind.Simple && TryCast(access, member.Type) is null,
                ConversionKind.NestedMap => TryCast(access, member.Type) is null,
                ConversionKind.Collection => IsCollectionToBuild(member, access) || TryCast(access, member.Type) is null,
                _ => false,
            };

        private static bool IsCollectionToBuild(MemberPlan member, Expression access)
            => (member.SourceElementType != member.DestinationElementType || CollectionShape.IsSet(member.Type))
               && !member.Type.IsAssignableFrom(access.Type);

        /// <summary>The substitute for a null source, else the source mapped as the plain member is.</summary>
        /// <remarks>Only a pair no cast carries comes here; 1.3.1 threw on it.</remarks>
        private Expression? SubstituteOrMapped(TypeMapPlan plan, MemberPlan member, Expression access, object? substituteValue)
        {
            // Convert's own null test never fires here; a self-referential pair is omitted, its substitute unused.
            var mapped = Convert(plan, member, access);
            return mapped is null
                ? null
                : Expression.Condition(
                    Expression.Equal(access, Expression.Constant(null, access.Type)),
                    SubstituteAs(substituteValue, member.Type),
                    ConvertIfNeeded(mapped, member.Type));
        }

        /// <summary>The substitute as a constant of <paramref name="type"/>, widened to it at build time.</summary>
        private static ConstantExpression SubstituteAs(object? substituteValue, Type type)
            => Expression.Constant(
                substituteValue is { } value && IsNumericWidening(value.GetType(), type)
                    ? System.Convert.ChangeType(value, Nullable.GetUnderlyingType(type) ?? type)
                    : substituteValue,
                type);

        // ── Nested objects and collections ──────────────────────────────────

        private Expression? Nested(TypeMapPlan plan, MemberPlan member, Expression access, Type sourceType)
        {
            var pair = (sourceType, member.Type);
            if (_visited.Contains(pair))
                return null; // Self-referential: skipped, as in 1.2.0

            // Convert compiles a cast that fails at run time; these pairs were refused as collections, as 1.3.1 did.
            if (config.GetPlan(sourceType, member.Type) == null && !IsNonListCollectionPair(sourceType, member.Type)
                && TryCast(access, member.Type) is { } cast)
                return cast;

            var construction = ConstructPair(plan, member, pair, ConvertIfNeeded(access, sourceType));
            var typed = ConvertIfNeeded(construction, member.Type);

            // A null source object gives a null destination, as Map does; a type that cannot hold null needs no guard.
            if (IsNonNullableValueType(member.Type) || IsNonNullableValueType(access.Type))
                return typed;
            return Expression.Condition(
                Expression.Equal(access, Expression.Constant(null, access.Type)),
                Expression.Constant(null, member.Type),
                typed,
                member.Type);
        }

        private Expression? Collection(TypeMapPlan plan, MemberPlan member, Expression value)
        {
            var sourceElement = member.SourceElementType!;
            var destinationElement = member.DestinationElementType!;
            var access = AsEnumerable(value, sourceElement);
            var finish = (member.Type.IsArray ? ToArrayMethod : ToListMethod).MakeGenericMethod(destinationElement);

            Expression elements;
            if (sourceElement == destinationElement)
            {
                elements = access;
            }
            else if (IsDirectlyAssignable(sourceElement, destinationElement))
            {
                var e = Expression.Parameter(sourceElement, "e");
                elements = Expression.Call(SelectMethod.MakeGenericMethod(sourceElement, destinationElement), access,
                    Expression.Lambda(Expression.Convert(e, destinationElement), e));
            }
            else if (member.ItemsConvert(config))
            {
                if (member.Element!.ProjectionConversion != ConversionKind.Simple)
                    throw Refusal(plan, member,
                        $"converts its items from {TypeDisplay.Name(sourceElement)} to {TypeDisplay.Name(destinationElement)} in Map, " +
                        "which cannot run inside a query. Use MapFrom with an expression, or map in memory.");

                var e = Expression.Parameter(sourceElement, "e");
                elements = Expression.Call(SelectMethod.MakeGenericMethod(sourceElement, destinationElement), access,
                    Expression.Lambda(EnumToText(e), e));
            }
            else
            {
                var pair = ElementMapPair(sourceElement, destinationElement);
                if (_visited.Contains(pair))
                    return null; // Self-referential collection (e.g. Node.Children): skipped, as in 1.2.0

                var e = Expression.Parameter(sourceElement, "e");
                elements = Expression.Call(SelectMethod.MakeGenericMethod(sourceElement, destinationElement), access,
                    Expression.Lambda(ConstructElement(plan, member, e, destinationElement), e));
            }

            var built = Expression.Call(finish, elements);
            return CollectionShape.IsSet(member.Type) ? NewSet(destinationElement, built) : built;
        }

        /// <summary>A <c>HashSet&lt;T&gt;</c> of the list a query materializes, so equal items collapse.</summary>
        private static NewExpression NewSet(Type elementType, Expression items)
        {
            var setType = typeof(HashSet<>).MakeGenericType(elementType);
            var fromItems = setType.GetConstructor([typeof(IEnumerable<>).MakeGenericType(elementType)])
                            ?? throw new MissingMethodException(setType.FullName, ConstructorInfo.ConstructorName);
            return Expression.New(fromItems, items);
        }

        /// <summary>The value as <c>IEnumerable&lt;T&gt;</c>; a struct collection is boxed to pass as one.</summary>
        private static Expression AsEnumerable(Expression value, Type elementType)
            => value.Type.IsValueType ? Expression.Convert(value, typeof(IEnumerable<>).MakeGenericType(elementType)) : value;

        /// <summary>One element built through its pair; a null Nullable source element gives null.</summary>
        private Expression ConstructElement(TypeMapPlan plan, MemberPlan member, ParameterExpression element, Type destinationElement)
        {
            var pair = ElementMapPair(element.Type, destinationElement);
            if (Nullable.GetUnderlyingType(element.Type) != pair.Source)
                return ConvertIfNeeded(ConstructPair(plan, member, pair, element), destinationElement);

            var value = Expression.Property(element, nameof(Nullable<int>.Value));
            return Expression.Condition(
                Expression.Property(element, nameof(Nullable<int>.HasValue)),
                ConvertIfNeeded(ConstructPair(plan, member, pair, value), destinationElement),
                Expression.Constant(null, destinationElement));
        }

        private Expression ConstructPair(TypeMapPlan plan, MemberPlan member, (Type Source, Type Destination) pair, Expression source)
        {
            var nestedPlan = config.GetPlan(pair.Source, pair.Destination)
                ?? throw Refusal(plan, member,
                    $"needs a map from {TypeDisplay.Name(pair.Source)} to {TypeDisplay.Name(pair.Destination)}, which is not registered.");

            return Visiting(pair, () => Construct(nestedPlan, source, nested: true));
        }

        /// <summary>Builds with <paramref name="pair"/> on the current path; a pair already there stays.</summary>
        private T Visiting<T>((Type, Type) pair, Func<T> build)
        {
            var added = _visited.Add(pair);
            try
            {
                return build();
            }
            finally
            {
                if (added)
                    _visited.Remove(pair);
            }
        }

        private static bool CanUseInitializer(TypeMapPlan plan)
            => plan.ConstructorParameters.Count > 0
               && plan.DestinationType.GetConstructor(Type.EmptyTypes) != null
               && plan.ConstructorParameters.All(p => p.Property is { SetMethod.IsPublic: true } property
                                                      && property.PropertyType == p.Type);

        // ── Enums ───────────────────────────────────────────────────────────

        private static Expression EnumByName(MemberPlan member, Expression access)
        {
            var sourceEnum = Nullable.GetUnderlyingType(access.Type) ?? access.Type;
            var destinationEnum = Nullable.GetUnderlyingType(member.Type) ?? member.Type;
            var destinationNullable = Nullable.GetUnderlyingType(member.Type) != null;

            var destinationNames = Enum.GetNames(destinationEnum).ToHashSet(StringComparer.Ordinal);

            // Identical name and value sets: the numeric conversion gives the same result.
            if (EnumConversion.KeepsNumbers(sourceEnum, destinationEnum) && Enum.GetNames(sourceEnum).Length == destinationNames.Count)
                return ConvertIfNeeded(access, member.Type);

            // [Flags] values have no single name, so ProjectTo falls back to the numeric conversion, as in 1.2.0.
            if (EnumConversion.EitherIsFlags(sourceEnum, destinationEnum))
                return ConvertIfNeeded(access, member.Type);

            // A conditional chain over each source value, by the name Map uses; an unknown name stays default.
            var resultType = destinationNullable ? member.Type : destinationEnum;
            var value = access.Type == sourceEnum ? access : Expression.Property(access, "Value");
            Expression chain = destinationNullable
                ? Expression.Constant(null, resultType)
                : Expression.Constant(UndefinedMarker(destinationEnum), resultType);

            foreach (var sourceValue in DistinctValuesLastFirst(sourceEnum))
            {
                var name = Enum.GetName(sourceEnum, sourceValue)!;
                if (!destinationNames.Contains(name))
                    continue;

                chain = Expression.Condition(
                    Expression.Equal(value, Expression.Constant(sourceValue, sourceEnum)),
                    Expression.Constant(Enum.Parse(destinationEnum, name), resultType),
                    chain);
            }

            if (access.Type != sourceEnum)
            {
                var nullableDestination = typeof(Nullable<>).MakeGenericType(destinationEnum);
                chain = Expression.Condition(
                    Expression.Equal(access, Expression.Constant(null, access.Type)),
                    Expression.Constant(null, nullableDestination),
                    ConvertIfNeeded(chain, nullableDestination));
            }

            return ConvertIfNeeded(chain, member.Type);
        }

        /// <summary>An enum value as its name, by a conditional chain; null for a null or an unnamed value.</summary>
        private static Expression EnumToText(Expression access)
        {
            var enumType = UnderlyingOrSame(access.Type);
            var value = access.Type == enumType ? access : Expression.Property(access, nameof(Nullable<int>.Value));
            Expression chain = Expression.Constant(null, typeof(string));
            foreach (var enumValue in DistinctValuesLastFirst(enumType))
            {
                chain = Expression.Condition(
                    Expression.Equal(value, Expression.Constant(enumValue, enumType)),
                    Expression.Constant(Enum.GetName(enumType, enumValue), typeof(string)),
                    chain);
            }

            return access.Type == enumType
                ? chain
                : Expression.Condition(
                    Expression.Equal(access, Expression.Constant(null, access.Type)), Expression.Constant(null, typeof(string)), chain);
        }

        /// <summary>One value of each number an enum defines, last first, so a chain tests the first first.</summary>
        private static IEnumerable<object> DistinctValuesLastFirst(Type enumType)
            => Enum.GetValues(enumType).Cast<object>().GroupBy(NumericValue).Select(group => group.First()).Reverse();

        private static decimal NumericValue(object value) => System.Convert.ToDecimal(value);

        /// <summary>A value outside <paramref name="enumType"/>: -1 when possible, else the highest unused.</summary>
        private static object UndefinedMarker(Type enumType)
        {
            var defined = Enum.GetValues(enumType).Cast<object>().Select(v => System.Convert.ToDecimal(v)).ToHashSet();
            var underlying = Enum.GetUnderlyingType(enumType);
            var signed = underlying == typeof(sbyte) || underlying == typeof(short) || underlying == typeof(int) || underlying == typeof(long);
            if (signed && !defined.Contains(-1m))
                return Enum.ToObject(enumType, -1L);

            decimal candidate = Type.GetTypeCode(underlying) switch
            {
                TypeCode.SByte => sbyte.MaxValue,
                TypeCode.Byte => byte.MaxValue,
                TypeCode.Int16 => short.MaxValue,
                TypeCode.UInt16 => ushort.MaxValue,
                TypeCode.Int32 => int.MaxValue,
                TypeCode.UInt32 => uint.MaxValue,
                TypeCode.Int64 => long.MaxValue,
                _ => ulong.MaxValue,
            };
            while (defined.Contains(candidate))
                candidate--;
            return signed ? Enum.ToObject(enumType, (long)candidate) : Enum.ToObject(enumType, (ulong)candidate);
        }

        // ── Helpers ─────────────────────────────────────────────────────────

        /// <summary>The path's value; a null nullable struct on it gives the leaf's default, as Map does.</summary>
        private static Expression Access(Expression source, SourcePath path)
        {
            var (value, isPresent) = Read(source, path);
            return isPresent is null ? value : Expression.Condition(isPresent, value, Expression.Default(value.Type));
        }

        /// <summary>The path's value and the test that each nullable struct on it has one; null for none.</summary>
        /// <remarks>The member an include names stays unguarded, as in 1.3.1: a null one fails.</remarks>
        private static (Expression Value, Expression? IsPresent) Read(Expression source, SourcePath path)
        {
            var access = source;
            var presentChecks = new List<Expression>();
            for (var hop = 0; hop < path.Properties.Count; hop++)
            {
                var property = path.Properties[hop];
                var owner = ReadableOwner(access, property);
                var isUnwrapped = !ReferenceEquals(owner, access);
                if (isUnwrapped && !path.ReadsIncludedMember(hop))
                    presentChecks.Add(Expression.Property(access, nameof(Nullable<int>.HasValue)));
                access = Expression.Property(owner, property);
            }

            return (access, presentChecks.Count == 0 ? null : presentChecks.Aggregate(Expression.AndAlso));
        }

        /// <summary>The cast to <paramref name="type"/>, or null when no conversion exists for the pair.</summary>
        private static Expression? TryCast(Expression access, Type type)
        {
            try
            {
                return Expression.Convert(access, type);
            }
            catch (InvalidOperationException)
            {
                return null;
            }
        }

        /// <summary>A constructor argument: its value, else a new empty params collection, else its fallback.</summary>
        private Expression ArgumentValue(TypeMapPlan plan, MemberPlan parameter, Expression source)
            => parameter.EmptyCollectionType is { } collectionType
                ? Expression.New(collectionType)
                : Value(plan, parameter, source) ?? Expression.Constant(parameter.Fallback, parameter.Type);

        private static Expression ConvertIfNeeded(Expression expression, Type type)
            => expression.Type == type ? expression : Expression.Convert(expression, type);

        private static DeltaMapperException Refusal(TypeMapPlan plan, MemberPlan member, string reason)
            => new($"Cannot project {TypeDisplay.Name(plan.SourceType)} → {TypeDisplay.Name(plan.DestinationType)}: member '{member.Name}' {reason}");
    }

    /// <summary>Rewrites references to one parameter to another expression.</summary>
    private sealed class ParameterRewriter(ParameterExpression oldParam, Expression newExpr) : ExpressionVisitor
    {
        protected override Expression VisitParameter(ParameterExpression node)
            => node == oldParam ? newExpr : base.VisitParameter(node);
    }
}
