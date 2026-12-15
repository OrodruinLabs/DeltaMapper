using System.Diagnostics.CodeAnalysis;
using System.Linq.Expressions;
using System.Reflection;
using DeltaMapper.Configuration;
using DeltaMapper.Planning;
using static DeltaMapper.Planning.TypeInspection;
using static DeltaMapper.Runtime.BoxedCasts;

namespace DeltaMapper.Runtime;

/// <summary>Reads or computes one member's value from the source, or returns nothing to assign.</summary>
internal delegate object? ValueResolver(object source, MapperContext ctx);

/// <summary>Builds the <see cref="ValueResolver"/> of a member: how its value is read and converted.</summary>
[RequiresUnreferencedCode(RuntimeMapMessages.Reflects)]
[RequiresDynamicCode(RuntimeMapMessages.Reflects)]
internal static class MemberValueResolvers
{
    /// <summary>Returned by a value resolver when nothing should be assigned.</summary>
    internal static readonly object Skip = new();

    /// <summary>Builds the value for a member, or null when the member is not assigned at all.</summary>
    /// <remarks>A null nested value becomes <paramref name="nullResult"/>: null or a parameter fallback.</remarks>
    internal static ValueResolver? BuildValue(
        MemberPlan member,
        IReadOnlyDictionary<(Type, Type), TypeConverterEntry> typeConverters,
        ServiceSlots slots,
        object? nullResult)
    {
        var value = BuildUnconditionedValue(member, typeConverters, slots, nullResult);
        if (value == null) return null;

        var predicate = member.ConditionIsEvaluated ? member.Configuration?.ConditionPredicate : null;
        if (predicate == null) return value;
        return (src, ctx) => predicate(src) ? value(src, ctx) : Skip;
    }

    /// <summary>True when a null nested value is assigned as null; a struct cannot hold null.</summary>
    internal static bool AssignsNullNestedValue(MemberPlan property) => !IsNonNullableValueType(property.Type);

    /// <summary>What a property gets for a null nested value: null, or nothing for a struct.</summary>
    internal static object? NullNestedResult(MemberPlan property) => AssignsNullNestedValue(property) ? null : Skip;

    private static ValueResolver? BuildUnconditionedValue(
        MemberPlan member,
        IReadOnlyDictionary<(Type, Type), TypeConverterEntry> typeConverters,
        ServiceSlots slots,
        object? nullResult)
    {
        // An unmapped member gets no value, a parameter its fallback; only a same-named parameter keeps a raw value.
        if (!member.IsMapped)
            return null;

        switch (member.Kind)
        {
            case MemberMapKind.Ignored:
                return null;

            case MemberMapKind.Explicit:
                return BuildExplicit(member, slots, nullResult);

            case MemberMapKind.NullSubstitute:
                return BuildNullSubstitute(member, typeConverters, slots);

            case MemberMapKind.Unflattened:
                return BuildUnflattened(member);

            case MemberMapKind.SourceMember when member.Source!.Properties.Count == 1:
            {
                var getter = CompileGetter(member.Source.Properties[0]);
                if (member.Conversion == ConversionKind.Incompatible)
                    return getter;
                return ApplyConversion(member, getter, typeConverters, slots, nullResult);
            }

            case MemberMapKind.IncludedMember when member.Source!.Properties.Count == 2:
            {
                // An included member's property is read through the included member; a null one gives no value.
                var readIncluded = CompileGetter(member.Source.Properties[0]);
                var getter = CompileGetter(member.Source.Properties[1]);
                var convert = ApplyConversion(member, getter, typeConverters, slots, nullResult);

                var whenNull = member.IsConstructorParameter
                               || IsNonNullableValueType(member.Type)
                    ? Skip
                    : null;
                return (src, ctx) =>
                {
                    var included = readIncluded(src, ctx);
                    return included == null ? whenNull : convert(included, ctx);
                };
            }

            default:
            {
                // Flattening reads the chain null-safely; null into a non-nullable value type assigns nothing (1.2.0).
                var read = BuildReader(member.SourceTypeRoot(), member.Source!);
                var isNonNullableValueType = IsNonNullableValueType(member.Type);
                return (src, ctx) =>
                {
                    var value = read(src, ctx);
                    return value == null && isNonNullableValueType ? Skip : value;
                };
            }
        }
    }

    private static ValueResolver BuildExplicit(MemberPlan member, ServiceSlots slots, object? nullResult)
    {
        var resolver = member.Configuration!.CustomResolver!.Build(slots);
        switch (member.Conversion)
        {
            case ConversionKind.Collection:
            {
                var se = member.SourceElementType!;
                var de = member.DestinationElementType!;
                var collectionType = member.Type;
                return (src, ctx) => CollectionMaterializer.MapCollection(resolver(src, ctx), se, de, collectionType, ctx);
            }
            case ConversionKind.NestedMap:
                return MapNested(member, resolver, nullResult);
            default:
                return resolver;
        }
    }

    /// <summary>The source value, or the substitute for a null; a value of another type converts.</summary>
    /// <remarks>A value already of the member's type is assigned unchanged, as on 1.3.1.</remarks>
    private static ValueResolver BuildNullSubstitute(
        MemberPlan member,
        IReadOnlyDictionary<(Type, Type), TypeConverterEntry> typeConverters,
        ServiceSlots slots)
    {
        var configured = member.Configuration!.NullSubstituteValue;
        var substitute = SubstituteAsMember(member, configured) ?? DefaultForNull(member.Type);
        if (member.Source == null)
            return (_, _) => substitute;

        var read = BuildReader(member.SourceTypeRoot(), member.Source);
        var convert = ApplyConversion(member, (value, _) => value, typeConverters, slots, nullResult: null);
        var memberType = Nullable.GetUnderlyingType(member.Type) ?? member.Type;
        return (src, ctx) => read(src, ctx) switch
        {
            null => substitute,
            var value when memberType.IsInstanceOfType(value) => value,
            var value => convert(value, ctx)
        };
    }

    /// <summary>The substitute as the member holds it: an enum by number, a widening number widened.</summary>
    internal static object? SubstituteAsMember(MemberPlan member, object? configured)
        => configured switch
        {
            null => null,
            Enum when member.Conversion == ConversionKind.EnumByNumber => ToMemberEnum(configured, member.Type),
            _ => WidenedToMember(configured, member.Type)
        };

    private static object ToMemberEnum(object value, Type memberType) => Enum.ToObject(UnderlyingOrSame(memberType), value);

    /// <summary>The value in the member's underlying type when its own type widens to it, else unchanged.</summary>
    private static object WidenedToMember(object value, Type memberType)
        => IsNumericWidening(value.GetType(), memberType) ? WidenTo(value, memberType) : value;

    /// <summary>The value as the member's underlying type: <c>Convert.ChangeType</c> takes no nullable.</summary>
    private static object WidenTo(object value, Type memberType)
        => System.Convert.ChangeType(value, Nullable.GetUnderlyingType(memberType) ?? memberType);

    private static ValueResolver BuildUnflattened(MemberPlan member)
    {
        var factory = CompileFactory(member.Type);
        var parts = member.UnflattenParts
            .Select(p => (Getter: CompileGetter(p.Source), Setter: CompileSetter(p.NestedDestination)))
            .ToArray();
        return (src, ctx) =>
        {
            var nested = factory();
            foreach (var (getter, setter) in parts)
                setter(nested, getter(src, ctx));
            return nested;
        };
    }

    /// <summary>Applies the member's conversion to the value <paramref name="read"/> returns.</summary>
    private static ValueResolver ApplyConversion(
        MemberPlan member,
        ValueResolver read,
        IReadOnlyDictionary<(Type, Type), TypeConverterEntry> typeConverters,
        ServiceSlots slots,
        object? nullResult)
    {
        var name = member.Name;
        var memberType = member.Type;
        var dstIsNullable = Nullable.GetUnderlyingType(memberType) != null;

        switch (member.Conversion)
        {
            case ConversionKind.NumericWidening:
            {
                var defaultValue = DefaultForNull(memberType);
                return (src, ctx) => read(src, ctx) is { } value ? WidenTo(value, memberType) : defaultValue;
            }

            case ConversionKind.SameEnumNullability:
            {
                var noun = member.IsConstructorParameter ? "parameter" : "property";
                return (src, ctx) =>
                {
                    var value = read(src, ctx);
                    if (value == null && !dstIsNullable)
                        throw new DeltaMapperException(
                            $"Cannot map null enum value to non-nullable {noun} '{name}'.");
                    return value;
                };
            }

            case ConversionKind.NullableToValue:
            {
                var defaultValue = DefaultForNull(memberType);
                return (src, ctx) => read(src, ctx) ?? defaultValue;
            }

            case ConversionKind.EnumByName:
            {
                var dstEnumType = UnderlyingOrSame(memberType);
                var nameMap = EnumConversion.GetOrCreateEnumNameMap(dstEnumType);
                return (src, ctx) => EnumConversion.ResolveEnumValue(read(src, ctx), nameMap, dstEnumType, dstIsNullable, name);
            }

            case ConversionKind.EnumByNumber:
                return (src, ctx) => read(src, ctx) is { } value ? ToMemberEnum(value, memberType) : null;

            case ConversionKind.TypeConverter:
            {
                var convert = typeConverters[(member.SourceValueType!, memberType)].Build(slots);
                var defaultValue = DefaultForNull(memberType);
                return (src, ctx) => read(src, ctx) is { } value ? convert(value, ctx) : defaultValue;
            }

            case ConversionKind.Dictionary:
                return CollectionMaterializer.BuildDictionary(member, read);

            case ConversionKind.Collection:
            {
                var se = member.SourceElementType!;
                var de = member.DestinationElementType!;
                return (src, ctx) => ctx.IsProxyMapping
                    ? Skip
                    : CollectionMaterializer.MapCollection(read(src, ctx), se, de, memberType, ctx);
            }

            case ConversionKind.NestedMap:
                return MapNested(member, read, nullResult);

            default:
                return read;
        }
    }

    /// <summary>Maps the value through the declared type's map, or the held instance's for an interface.</summary>
    /// <remarks>An instance with no map in its class chain gives no value, so the member stays as it is.</remarks>
    private static ValueResolver MapNested(MemberPlan member, ValueResolver read, object? nullResult)
    {
        var declared = member.SourceValueType!;
        var destination = member.Type;
        if (member.NestedSource == NestedSource.Declared)
            return (src, ctx) =>
                read(src, ctx) is { } value ? ctx.Config.Execute(value, declared, destination, ctx) : nullResult;

        var chosen = new InstanceMapChoice(declared, destination);
        return (src, ctx) =>
        {
            if (read(src, ctx) is not { } value)
                return nullResult;
            return chosen.For(value.GetType(), ctx.Config) is { } mapped
                ? ctx.Config.Execute(value, mapped, destination, ctx)
                : Skip;
        };
    }

    /// <summary>The default of a non-nullable value type: what a null becomes there; null for any other type.</summary>
    private static object? DefaultForNull(Type type) =>
        IsNonNullableValueType(type) ? Activator.CreateInstance(type) : null;

    private static Type SourceTypeRoot(this MemberPlan member) => member.Source!.Properties[0].DeclaringType!;

    // ── Readers ─────────────────────────────────────────────────────────────

    /// <summary>A getter for a source path: a compiled getter, or a null-safe chain for a longer path.</summary>
    private static ValueResolver BuildReader(Type root, SourcePath path)
    {
        if (path.Properties.Count == 1)
            return CompileGetter(path.Properties[0]);

        var param = Expression.Parameter(typeof(object), "src");
        var body = BuildChain(root, Expression.Convert(param, root), path.Properties, 0);
        return Expression.Lambda<ValueResolver>(body, param, Expression.Parameter(typeof(MapperContext))).Compile();
    }

    private static Expression BuildChain(Type currentType, Expression currentExpr, IReadOnlyList<PropertyInfo> path, int index)
    {
        var property = path[index];
        var ownerCanBeNull = !currentType.IsValueType || IsNullableOwner(currentType, property);
        var typedCurrent = currentType.IsValueType ? currentExpr : Expression.Convert(currentExpr, currentType);
        var propAccess = Expression.Property(ReadableOwner(typedCurrent, property), property);

        if (index == path.Count - 1)
            return BuildNullSafeAccess(ownerCanBeNull, currentExpr, propAccess);

        var nextType = property.PropertyType;
        var nextExpr = nextType.IsValueType
            ? (Expression)propAccess
            : Expression.Convert(Expression.Convert(propAccess, typeof(object)), nextType);
        var innerChain = BuildChain(nextType, nextExpr, path, index + 1);

        // Null guard: if the current object or the intermediate property is null → return null
        var nullConst = Expression.Constant(null, typeof(object));
        Expression? guard = null;

        if (ownerCanBeNull)
            guard = Expression.Equal(Expression.Convert(currentExpr, typeof(object)), nullConst);

        if (!property.PropertyType.IsValueType)
        {
            var isPropNull = Expression.Equal(Expression.Convert(propAccess, typeof(object)), nullConst);
            guard = guard != null ? Expression.OrElse(guard, isPropNull) : isPropNull;
        }

        return guard != null ? Expression.Condition(guard, nullConst, innerChain) : innerChain;
    }

    /// <summary>Guards <paramref name="propAccess"/> with a null check on <paramref name="currentExpr"/>.</summary>
    private static Expression BuildNullSafeAccess(bool ownerCanBeNull, Expression currentExpr, MemberExpression propAccess)
    {
        var boxed = Expression.Convert(propAccess, typeof(object));

        if (!ownerCanBeNull)
            return boxed;

        var nullConst = Expression.Constant(null, typeof(object));
        var isNull = Expression.Equal(Expression.Convert(currentExpr, typeof(object)), nullConst);

        return Expression.Condition(isNull, nullConst, boxed);
    }

    // ── Compiled expression helpers ──────────────────────────────────────────

    private static ValueResolver CompileGetter(PropertyInfo prop)
    {
        var param = Expression.Parameter(typeof(object));
        var cast = Expression.Convert(param, prop.DeclaringType!);
        var access = Expression.Property(cast, prop);
        var boxed = Expression.Convert(access, typeof(object));
        return Expression.Lambda<ValueResolver>(boxed, param, Expression.Parameter(typeof(MapperContext))).Compile();
    }

    private static Action<object, object?> CompileSetter(PropertyInfo prop)
    {
        var dst = Expression.Parameter(typeof(object));
        var val = Expression.Parameter(typeof(object));
        var castDst = CastDestination(dst, prop.DeclaringType!);
        var assign = Expression.Assign(Expression.Property(castDst, prop), CastValue(val, prop.PropertyType));
        return Expression.Lambda<Action<object, object?>>(assign, dst, val).Compile();
    }

    private static Func<object> CompileFactory(Type type)
    {
        return Expression.Lambda<Func<object>>(
            Expression.Convert(Expression.New(type), typeof(object))
        ).Compile();
    }
}
