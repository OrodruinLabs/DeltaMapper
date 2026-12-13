using System.Linq.Expressions;
using System.Reflection;
using DeltaMapper.Planning;
using static DeltaMapper.Planning.TypeInspection;

namespace DeltaMapper.Runtime;

/// <summary>Reads or computes one member's value from the source, or returns nothing to assign.</summary>
internal delegate object? ValueResolver(object source, MapperContext ctx);

/// <summary>
/// Builds the runtime map delegate for a <see cref="TypeMapPlan"/>. One value resolver per member,
/// then one of three assignment styles: constructor argument, init-time SetValue, compiled setter.
/// </summary>
internal static class TypeMapCompiler
{
    /// <summary>Returned by a value resolver when nothing should be assigned.</summary>
    private static readonly object Skip = new();

    internal static CompiledMap Compile(
        TypeMapPlan plan,
        IReadOnlyDictionary<(Type, Type), Func<object?, object?>> typeConverters)
    {
        return plan.Constructor == null
            ? CompilePropertyMap(plan, typeConverters)
            : CompileConstructorMap(plan, typeConverters);
    }

    // ── Property path: parameterless construction, then compiled setters ────

    private static CompiledMap CompilePropertyMap(
        TypeMapPlan plan,
        IReadOnlyDictionary<(Type, Type), Func<object?, object?>> typeConverters)
    {
        var dstType = plan.DestinationType;
        List<Action<object, object, MapperContext>> assignments = [];

        foreach (var member in plan.Properties)
        {
            var property = member.Property!;

            // Hot path: an unconditioned same-type member is one getter and one setter call.
            if (member is { Kind: MemberMapKind.SourceMember, Conversion: ConversionKind.Direct, HasCondition: false })
            {
                var getter = CompileGetter(member.Source!.Properties[0]);
                var setter = CompileSetter(property);
                assignments.Add((src, dst, ctx) => setter(dst, getter(src)));
                continue;
            }

            var value = BuildValue(member, typeConverters, nullResult: null);
            if (value == null) continue;

            var compiledSetter = CompileSetter(property);
            assignments.Add((src, dst, ctx) =>
            {
                var resolved = value(src, ctx);
                if (!ReferenceEquals(resolved, Skip))
                    compiledSetter(dst, resolved);
            });
        }

        var beforeMap = plan.Configuration.BeforeMapAction;
        var afterMap = plan.Configuration.AfterMapAction;
        var customFactory = plan.Configuration.CustomFactory;
        var defaultFactory = customFactory == null ? CompileFactory(dstType) : null;
        var assignmentArray = assignments.ToArray();

        Func<object, object?, MapperContext, object> mapFunc = (src, existingDst, ctx) =>
        {
            var usedCustomFactory = existingDst is null && customFactory != null;
            var dst = existingDst ?? (usedCustomFactory ? customFactory!(src) : defaultFactory!());

            if (usedCustomFactory && dst is null)
                throw new DeltaMapperException(
                    $"ConstructUsing factory returned null for mapping to '{dstType.Name}'.");

            // Register for circular reference detection BEFORE property assignment
            ctx.Register(src, dstType, dst);

            beforeMap?.Invoke(src, dst);

            foreach (var assign in assignmentArray)
                assign(src, dst, ctx);

            afterMap?.Invoke(src, dst);

            return dst;
        };

        return new CompiledMap(mapFunc);
    }

    // ── Constructor path: constructor arguments, then SetValue ──────────────

    private static CompiledMap CompileConstructorMap(
        TypeMapPlan plan,
        IReadOnlyDictionary<(Type, Type), Func<object?, object?>> typeConverters)
    {
        var dstType = plan.DestinationType;
        var ctor = plan.Constructor!;

        var argumentResolvers = plan.ConstructorParameters
            .Select(parameter =>
            {
                var fallback = parameter.Fallback;
                var value = BuildValue(parameter, typeConverters, nullResult: fallback);
                if (value == null)
                    return (ValueResolver)((_, _) => fallback);
                return (src, ctx) =>
                {
                    var resolved = value(src, ctx);
                    return ReferenceEquals(resolved, Skip) ? fallback : resolved;
                };
            })
            .ToArray();

        List<Action<object, object, MapperContext>> propertyAssignments = [];
        foreach (var member in plan.Properties)
        {
            var value = BuildValue(member, typeConverters, nullResult: null);
            if (value == null) continue;

            // Init-only properties are set through reflection after construction.
            var property = member.Property!;
            propertyAssignments.Add((src, dst, ctx) =>
            {
                var resolved = value(src, ctx);
                if (!ReferenceEquals(resolved, Skip))
                    property.SetValue(dst, resolved);
            });
        }

        var beforeMap = plan.Configuration.BeforeMapAction;
        var afterMap = plan.Configuration.AfterMapAction;
        var assignmentArray = propertyAssignments.ToArray();

        Func<object, object?, MapperContext, object> mapFunc = (src, existingDst, ctx) =>
        {
            // Constructor-built types always get a new instance, even when an existing destination is passed.
            var args = new object?[argumentResolvers.Length];
            object dst;
            ctx.BeginConstruction(src, dstType);
            try
            {
                for (var i = 0; i < argumentResolvers.Length; i++)
                    args[i] = argumentResolvers[i](src, ctx);

                dst = ctor.Invoke(args);
            }
            finally
            {
                ctx.EndConstruction(src, dstType);
            }

            ctx.Register(src, dstType, dst);

            beforeMap?.Invoke(src, dst);

            foreach (var assign in assignmentArray)
                assign(src, dst, ctx);

            afterMap?.Invoke(src, dst);

            return dst;
        };

        return new CompiledMap(mapFunc);
    }

    // ── One value resolver per member ───────────────────────────────────────

    /// <summary>
    /// Builds the value for a member, or null when the member is not assigned at all.
    /// <paramref name="nullResult"/> is what a null nested value becomes: null for properties,
    /// the fallback for constructor parameters (as in 1.2.0).
    /// </summary>
    private static ValueResolver? BuildValue(
        MemberPlan member,
        IReadOnlyDictionary<(Type, Type), Func<object?, object?>> typeConverters,
        object? nullResult)
    {
        var value = BuildUnconditionedValue(member, typeConverters, nullResult);
        if (value == null) return null;

        var predicate = member.ConditionIsEvaluated ? member.Configuration?.ConditionPredicate : null;
        if (predicate == null) return value;
        return (src, ctx) => predicate(src) ? value(src, ctx) : Skip;
    }

    private static ValueResolver? BuildUnconditionedValue(
        MemberPlan member,
        IReadOnlyDictionary<(Type, Type), Func<object?, object?>> typeConverters,
        object? nullResult)
    {
        // Nothing feeds an unmapped member, so it gets no value: a property is left alone and a constructor
        // parameter gets its fallback. Only a same-named constructor parameter keeps a raw, unconverted value.
        if (!member.IsMapped)
            return null;

        switch (member.Kind)
        {
            case MemberMapKind.Ignored:
                return null;

            case MemberMapKind.Explicit:
                return BuildExplicit(member, nullResult);

            case MemberMapKind.NullSubstitute:
            {
                var substitute = member.Configuration!.NullSubstituteValue;
                if (member.Source == null)
                    return (_, _) => substitute;
                var read = BuildReader(member.SourceTypeRoot(), member.Source);
                return (src, _) => read(src) ?? substitute;
            }

            case MemberMapKind.Unflattened:
                return BuildUnflattened(member);

            case MemberMapKind.SourceMember when member.Source!.Properties.Count == 1:
            {
                var getter = CompileGetter(member.Source.Properties[0]);
                if (member.Conversion == ConversionKind.Incompatible)
                    return (src, _) => getter(src);
                return ApplyConversion(member, getter, typeConverters, nullResult);
            }

            case MemberMapKind.IncludedMember when member.Source!.Properties.Count == 2:
            {
                // An included member's own property: read the included member, then the property, with
                // the full conversion. A null included member gives no value: Skip for a constructor
                // parameter (its fallback) and for a non-nullable value type, null for anything else.
                var readIncluded = CompileGetter(member.Source.Properties[0]);
                var getter = CompileGetter(member.Source.Properties[1]);
                var convert = ApplyConversion(member, getter, typeConverters, nullResult);

                var whenNull = member.IsConstructorParameter
                               || IsNonNullableValueType(member.Type)
                    ? Skip
                    : null;
                return (src, ctx) =>
                {
                    var included = readIncluded(src);
                    return included == null ? whenNull : convert(included, ctx);
                };
            }

            default:
            {
                // Flattening, own or through an included member: a null-safe read of the chain;
                // its conversion is Direct.
                // A null into a non-nullable value type assigns nothing (1.2.0 behaviour).
                var read = BuildReader(member.SourceTypeRoot(), member.Source!);
                var isNonNullableValueType = IsNonNullableValueType(member.Type);
                return (src, _) =>
                {
                    var value = read(src);
                    return value == null && isNonNullableValueType ? Skip : value;
                };
            }
        }
    }

    private static ValueResolver BuildExplicit(MemberPlan member, object? nullResult)
    {
        var resolver = member.Configuration!.CustomResolver!;
        switch (member.Conversion)
        {
            case ConversionKind.Collection:
            {
                var se = member.SourceElementType!;
                var de = member.DestinationElementType!;
                var collectionType = member.Type;
                return (src, ctx) => CollectionMaterializer.MapCollection(resolver(src), se, de, collectionType, ctx);
            }
            case ConversionKind.NestedMap:
            {
                var sourceType = member.SourceValueType!;
                var destinationType = member.Type;
                return (src, ctx) =>
                {
                    var value = resolver(src);
                    return value == null ? nullResult : ctx.Config.Execute(value, sourceType, destinationType, ctx);
                };
            }
            default:
                return (src, _) => resolver(src);
        }
    }

    private static ValueResolver BuildUnflattened(MemberPlan member)
    {
        var factory = CompileFactory(member.Type);
        var parts = member.UnflattenParts
            .Select(p => (Getter: CompileGetter(p.Source), Setter: CompileSetter(p.NestedDestination)))
            .ToArray();
        return (src, _) =>
        {
            var nested = factory();
            foreach (var (getter, setter) in parts)
                setter(nested, getter(src));
            return nested;
        };
    }

    /// <summary>Applies the member's conversion to the value <paramref name="read"/> returns.</summary>
    private static ValueResolver ApplyConversion(
        MemberPlan member,
        Func<object, object?> read,
        IReadOnlyDictionary<(Type, Type), Func<object?, object?>> typeConverters,
        object? nullResult)
    {
        var name = member.Name;
        var memberType = member.Type;
        var dstIsNullable = Nullable.GetUnderlyingType(memberType) != null;

        switch (member.Conversion)
        {
            case ConversionKind.NumericWidening:
            {
                // Convert.ChangeType doesn't support Nullable<T>, so unwrap to underlying type
                var targetType = Nullable.GetUnderlyingType(memberType) ?? memberType;
                return (src, _) =>
                {
                    var value = read(src);
                    return value == null ? null : System.Convert.ChangeType(value, targetType);
                };
            }

            case ConversionKind.SameEnumNullability:
            {
                var noun = member.IsConstructorParameter ? "parameter" : "property";
                return (src, _) =>
                {
                    var value = read(src);
                    if (value == null && !dstIsNullable)
                        throw new DeltaMapperException(
                            $"Cannot map null enum value to non-nullable {noun} '{name}'.");
                    return value;
                };
            }

            case ConversionKind.NullableToValue:
            {
                var defaultValue = Activator.CreateInstance(memberType);
                return (src, _) => read(src) ?? defaultValue;
            }

            case ConversionKind.EnumByName:
            {
                var dstEnumType = Nullable.GetUnderlyingType(memberType) ?? memberType;
                var nameMap = EnumConversion.GetOrCreateEnumNameMap(dstEnumType);
                return (src, _) => EnumConversion.ResolveEnumValue(read(src), nameMap, dstEnumType, dstIsNullable, name);
            }

            case ConversionKind.TypeConverter:
            {
                var converter = typeConverters[(member.SourceValueType!, memberType)];
                return (src, _) => converter(read(src));
            }

            case ConversionKind.Dictionary:
                return CollectionMaterializer.BuildDictionary(member, read);

            case ConversionKind.Collection:
            {
                var se = member.SourceElementType!;
                var de = member.DestinationElementType!;
                return (src, ctx) => ctx.IsProxyMapping
                    ? Skip
                    : CollectionMaterializer.MapCollection(read(src), se, de, memberType, ctx);
            }

            case ConversionKind.NestedMap:
            {
                var sourceType = member.SourceValueType!;
                return (src, ctx) =>
                {
                    var value = read(src);
                    return value == null ? nullResult : ctx.Config.Execute(value, sourceType, memberType, ctx);
                };
            }

            default:
                return (src, _) => read(src);
        }
    }

    private static Type SourceTypeRoot(this MemberPlan member) => member.Source!.Properties[0].DeclaringType!;

    // ── Readers ─────────────────────────────────────────────────────────────

    /// <summary>
    /// A getter for a source path. One property: a plain compiled getter. Longer paths: a null-safe
    /// chain that returns null when any intermediate is null.
    /// </summary>
    private static Func<object, object?> BuildReader(Type root, SourcePath path)
    {
        if (path.Properties.Count == 1)
            return CompileGetter(path.Properties[0]);

        var param = Expression.Parameter(typeof(object), "src");
        var body = BuildChain(root, Expression.Convert(param, root), path.Properties, 0);
        return Expression.Lambda<Func<object, object?>>(body, param).Compile();
    }

    private static Expression BuildChain(Type currentType, Expression currentExpr, IReadOnlyList<PropertyInfo> path, int index)
    {
        var property = path[index];
        var typedCurrent = currentType.IsValueType ? currentExpr : Expression.Convert(currentExpr, currentType);
        var propAccess = Expression.Property(typedCurrent, property);

        if (index == path.Count - 1)
            return BuildNullSafeAccess(currentType, currentExpr, propAccess);

        var nextType = property.PropertyType;
        var nextExpr = nextType.IsValueType
            ? (Expression)propAccess
            : Expression.Convert(Expression.Convert(propAccess, typeof(object)), nextType);
        var innerChain = BuildChain(nextType, nextExpr, path, index + 1);

        // Null guard: if the current object or the intermediate property is null → return null
        var nullConst = Expression.Constant(null, typeof(object));
        Expression? guard = null;

        if (!currentType.IsValueType)
            guard = Expression.Equal(Expression.Convert(currentExpr, typeof(object)), nullConst);

        if (!property.PropertyType.IsValueType)
        {
            var isPropNull = Expression.Equal(Expression.Convert(propAccess, typeof(object)), nullConst);
            guard = guard != null ? Expression.OrElse(guard, isPropNull) : isPropNull;
        }

        return guard != null ? Expression.Condition(guard, nullConst, innerChain) : innerChain;
    }

    /// <summary>
    /// Wraps <paramref name="propAccess"/> with a null guard on <paramref name="currentExpr"/>
    /// when <paramref name="currentType"/> is a reference type, returning <c>null</c> if the
    /// current object is null, otherwise returning the boxed property value.
    /// </summary>
    private static Expression BuildNullSafeAccess(Type currentType, Expression currentExpr, MemberExpression propAccess)
    {
        var boxed = Expression.Convert(propAccess, typeof(object));

        if (currentType.IsValueType)
            return boxed;

        var nullConst = Expression.Constant(null, typeof(object));
        var isNull = Expression.Equal(Expression.Convert(currentExpr, typeof(object)), nullConst);

        return Expression.Condition(isNull, nullConst, boxed);
    }

    // ── Compiled expression helpers ──────────────────────────────────────────

    private static Func<object, object?> CompileGetter(PropertyInfo prop)
    {
        var param = Expression.Parameter(typeof(object));
        var cast = Expression.Convert(param, prop.DeclaringType!);
        var access = Expression.Property(cast, prop);
        var boxed = Expression.Convert(access, typeof(object));
        return Expression.Lambda<Func<object, object?>>(boxed, param).Compile();
    }

    private static Action<object, object?> CompileSetter(PropertyInfo prop)
    {
        var dst = Expression.Parameter(typeof(object));
        var val = Expression.Parameter(typeof(object));
        var castDst = Expression.Convert(dst, prop.DeclaringType!);
        // Use Convert (not Unbox) for nullable value types so null is handled correctly
        var castVal = IsNonNullableValueType(prop.PropertyType)
            ? Expression.Unbox(val, prop.PropertyType)
            : Expression.Convert(val, prop.PropertyType);
        var assign = Expression.Assign(Expression.Property(castDst, prop), castVal);
        return Expression.Lambda<Action<object, object?>>(assign, dst, val).Compile();
    }

    private static Func<object> CompileFactory(Type type)
    {
        return Expression.Lambda<Func<object>>(
            Expression.Convert(Expression.New(type), typeof(object))
        ).Compile();
    }
}
