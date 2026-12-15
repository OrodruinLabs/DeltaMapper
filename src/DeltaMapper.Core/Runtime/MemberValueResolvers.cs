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

    /// <summary>The read of a conversion that is handed its value: the value itself.</summary>
    private static readonly ValueResolver Unchanged = (value, _) => value;

    /// <summary>Builds the value for a member, or null when the member is not assigned at all.</summary>
    /// <remarks>A null nested value becomes <paramref name="nullResult"/>; a skipped null gives Skip.</remarks>
    internal static ValueResolver? BuildValue(
        MemberPlan member,
        ServiceSlots slots,
        object? nullResult,
        bool skipsNull)
    {
        var value = BuildUnconditionedValue(member, slots, nullResult, skipsNull);
        if (value == null) return null;

        var predicate = member.ConditionIsEvaluated ? member.Configuration?.ConditionPredicate : null;
        if (predicate == null) return value;
        return (src, ctx) => predicate(src, ctx) ? value(src, ctx) : Skip;
    }

    /// <summary>True when a null nested value is assigned as null; a struct cannot hold null.</summary>
    internal static bool AssignsNullNestedValue(MemberPlan property) => !IsNonNullableValueType(property.Type);

    /// <summary>What a property gets for a null nested value: null, or nothing for a struct.</summary>
    internal static object? NullNestedResult(MemberPlan property) => AssignsNullNestedValue(property) ? null : Skip;

    private static ValueResolver? BuildUnconditionedValue(
        MemberPlan member,
        ServiceSlots slots,
        object? nullResult,
        bool skipsNull)
    {
        // An unmapped member gets no value, a parameter its fallback; only a same-named parameter keeps a raw value.
        if (!member.IsMapped)
            return null;

        switch (member.Kind)
        {
            case MemberMapKind.Ignored:
                return null;

            case MemberMapKind.Explicit:
                return BuildExplicit(member, slots, nullResult, skipsNull);

            case MemberMapKind.NullSubstitute:
                return BuildNullSubstitute(member, slots);

            case MemberMapKind.Unflattened:
                return BuildUnflattened(member, slots, skipsNull);

            case MemberMapKind.SourceMember when member.Source!.Properties.Count == 1:
                return Converted(member, CompileGetter(member.Source.Properties[0]), slots, nullResult, skipsNull);

            case MemberMapKind.IncludedMember when member.Source!.Properties.Count == 2:
            {
                // An included member's property is read through the included member; a null one gives no value.
                if (skipsNull)
                    return Converted(member, BuildReader(member.SourceTypeRoot(), member.Source), slots, nullResult, skipsNull);

                var readIncluded = CompileGetter(member.Source.Properties[0]);
                var getter = CompileGetter(member.Source.Properties[1]);
                var convert = ApplyConversion(member, getter, slots, nullResult);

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
                return BuildFlattened(member, slots, nullResult, skipsNull);
        }
    }

    /// <summary>A flattened leaf, read null-safely; a null assigns nothing into a value type or if skipping.</summary>
    private static ValueResolver BuildFlattened(MemberPlan member, ServiceSlots slots, object? nullResult, bool skipsNull)
    {
        var read = BuildReader(member.SourceTypeRoot(), member.Source!);
        var skipsAnyNull = skipsNull || IsNonNullableValueType(member.Type);
        if (member.Conversion == ConversionKind.Direct)
            return (src, ctx) =>
            {
                var value = read(src, ctx);
                return value == null && skipsAnyNull ? Skip : value;
            };

        var convert = ApplyConversion(member, Unchanged, slots, nullResult);
        return (src, ctx) => read(src, ctx) is { } value ? convert(value, ctx) : skipsAnyNull ? Skip : null;
    }

    private static ValueResolver BuildExplicit(MemberPlan member, ServiceSlots slots, object? nullResult, bool skipsNull)
    {
        var resolver = member.Configuration!.CustomResolver!.Build(slots);
        return skipsNull
            ? SkippingNull(resolver, ConvertExplicit(member, Unchanged, slots, nullResult))
            : ConvertExplicit(member, resolver, slots, nullResult);
    }

    /// <summary>The value of a MapFrom as the member holds it: a collection or nested object is mapped.</summary>
    private static ValueResolver ConvertExplicit(MemberPlan member, ValueResolver read, ServiceSlots slots, object? nullResult)
    {
        switch (member.Conversion)
        {
            case ConversionKind.Collection:
            {
                var element = ElementConverterOf(member, slots);
                var setKit = CollectionMaterializer.SetKitOf(member);
                return (src, ctx) => CollectionMaterializer.MapCollection(read(src, ctx), member, element, setKit, ctx);
            }
            case ConversionKind.NestedMap:
                return MapNested(member, read, nullResult);
            default:
                return ApplyConversion(member, read, slots, nullResult);
        }
    }

    /// <summary>Gives <see cref="Skip"/> for a null read, else converts the value that was read.</summary>
    private static ValueResolver SkippingNull(ValueResolver read, ValueResolver convert)
        => (src, ctx) => read(src, ctx) is { } value ? convert(value, ctx) : Skip;

    /// <summary>Applies the conversion to what <paramref name="read"/> returns, after a null skip when asked.</summary>
    /// <remarks>A skipping collection reads nothing for a proxy, whose navigation a read could load.</remarks>
    private static ValueResolver Converted(
        MemberPlan member,
        ValueResolver read,
        ServiceSlots slots,
        object? nullResult,
        bool skipsNull)
    {
        if (!skipsNull)
            return ApplyConversion(member, read, slots, nullResult);

        var skipping = SkippingNull(read, ApplyConversion(member, Unchanged, slots, nullResult));
        return member.Conversion == ConversionKind.Collection
            ? (src, ctx) => ctx.IsProxyMapping ? Skip : skipping(src, ctx)
            : skipping;
    }

    /// <summary>The source value, or the substitute for a null; a value of another type converts.</summary>
    /// <remarks>A value already of the member's type is assigned unchanged, as on 1.3.1.</remarks>
    private static ValueResolver BuildNullSubstitute(
        MemberPlan member,
        ServiceSlots slots)
    {
        var configured = member.Configuration!.NullSubstituteValue;
        var substitute = SubstituteAsMember(member, configured) ?? DefaultForNull(member.Type);
        if (member.Source == null)
            return (_, _) => substitute;

        var read = BuildReader(member.SourceTypeRoot(), member.Source);
        var convert = ApplyConversion(member, Unchanged, slots, nullResult: null);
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

    /// <summary>A new nested object from the flat source members, each converted as an own property is.</summary>
    /// <remarks>With <paramref name="skipsNull"/>, a null part gives a <see cref="PartlyUnflattened"/>.</remarks>
    private static ValueResolver BuildUnflattened(MemberPlan member, ServiceSlots slots, bool skipsNull)
    {
        var factory = CompileFactory(member.Type);
        var parts = member.UnflattenParts
            .Select(p => new UnflattenedPart(
                Converted(p.Value, CompileGetter(p.Source), slots, nullResult: null, skipsNull),
                CompileSetter(p.NestedDestination),
                p.NestedDestination.CanRead ? CompileGetter(p.NestedDestination) : null))
            .ToArray();
        if (skipsNull)
            return (src, ctx) => UnflattenWithoutNulls(src, ctx, factory, parts);

        return (src, ctx) =>
        {
            var nested = factory();
            foreach (var part in parts)
                part.Setter(nested, part.Value(src, ctx));
            return nested;
        };
    }

    private static object UnflattenWithoutNulls(object src, MapperContext ctx, Func<object> factory, UnflattenedPart[] parts)
    {
        object? nested = null;
        List<UnflattenedPart>? nullParts = null;
        foreach (var part in parts)
        {
            var value = part.Value(src, ctx);
            if (ReferenceEquals(value, Skip))
            {
                (nullParts ??= []).Add(part);
                continue;
            }

            nested ??= factory();
            part.Setter(nested, value);
        }

        if (nested == null)
            return Skip;

        return nullParts == null ? nested : new PartlyUnflattened(nested, nullParts);
    }

    /// <summary>One nested part: its converted value, its setter, and its getter if the nested type has one.</summary>
    /// <remarks>A skipping part's value is <see cref="Skip"/> for a null source.</remarks>
    private sealed record UnflattenedPart(ValueResolver Value, Action<object, object?> Setter, ValueResolver? Reader);

    /// <summary>A new nested object whose null parts are still unset, with the parts to carry over.</summary>
    private sealed record PartlyUnflattened(object Nested, List<UnflattenedPart> NullParts);

    /// <summary>The nested object, its null parts copied from <paramref name="old"/>.</summary>
    /// <remarks>Any other value is returned as it is; the old object is read, never written.</remarks>
    internal static object? CarryOldParts(object? value, object? old, MapperContext ctx)
    {
        if (value is not PartlyUnflattened partly)
            return value;

        if (old != null)
        {
            foreach (var part in partly.NullParts)
            {
                if (part.Reader != null)
                    part.Setter(partly.Nested, part.Reader(old, ctx));
            }
        }

        return partly.Nested;
    }

    /// <summary>Applies the member's conversion to the value <paramref name="read"/> returns.</summary>
    private static ValueResolver ApplyConversion(
        MemberPlan member,
        ValueResolver read,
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
                var convert = member.Converter!.Build(slots);
                var defaultValue = DefaultForNull(memberType);
                return (src, ctx) => read(src, ctx) is { } value ? convert(value, ctx) ?? defaultValue : defaultValue;
            }

            case ConversionKind.Simple:
            {
                var convert = SimpleConversions.Build(member.SourceValueType!, memberType, name);
                var onNull = NullSimply(member);
                return (src, ctx) => read(src, ctx) is { } value ? convert(value) : onNull();
            }

            case ConversionKind.Dictionary:
                return CollectionMaterializer.BuildDictionary(member, read, ElementConverterOf(member, slots));

            case ConversionKind.Collection:
            {
                var element = ElementConverterOf(member, slots);
                var setKit = CollectionMaterializer.SetKitOf(member);
                return (src, ctx) => ctx.IsProxyMapping
                    ? Skip
                    : CollectionMaterializer.MapCollection(read(src, ctx), member, element, setKit, ctx);
            }

            case ConversionKind.NestedMap:
                return MapNested(member, read, nullResult);

            default:
                return read;
        }
    }

    /// <summary>The converter of the member's items or dictionary values; null when none needs one.</summary>
    private static ElementConverter? ElementConverterOf(MemberPlan member, ServiceSlots slots)
        => member.Element is { } element
            ? new ElementConverter(ApplyConversion(element, Unchanged, slots, nullResult: null), member.Name, element.Type)
            : null;

    /// <summary>What a null becomes in a simple conversion: null, a value type's default, or an enum error.</summary>
    private static Func<object?> NullSimply(MemberPlan member)
    {
        var memberType = member.Type;
        if (!memberType.IsEnum)
            return DefaultOf(memberType);

        var failure = MappingMessage.NullIntoNonNullableEnum(member.Name, memberType.Name);
        return () => throw new DeltaMapperException(failure);
    }

    private static Func<object?> DefaultOf(Type memberType)
    {
        var defaultValue = DefaultForNull(memberType);
        return () => defaultValue;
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
