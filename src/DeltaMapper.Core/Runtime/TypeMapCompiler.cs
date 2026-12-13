using System.Linq.Expressions;
using DeltaMapper.Planning;
using static DeltaMapper.Runtime.MemberValueResolvers;

namespace DeltaMapper.Runtime;

/// <summary>Compiles every <see cref="TypeMapPlan"/> into the map delegate the registry runs.</summary>
internal static class TypeMapCompiler
{
    /// <summary>Compiles one map per plan, then binds each, so a map can call its children directly.</summary>
    /// <remarks>With middleware a nested map is never called directly, so the pipeline sees every one.</remarks>
    internal static Dictionary<(Type, Type), CompiledMap> CompileAll(
        IReadOnlyDictionary<(Type, Type), TypeMapPlan> plans,
        IReadOnlyDictionary<(Type, Type), Func<object?, object?>> typeConverters,
        bool hasMiddleware)
    {
        var maps = plans.ToDictionary(plan => plan.Key, _ => new CompiledMap());
        var children = hasMiddleware ? InlinableChildren.None : InlinableChildren.For(maps, plans);
        var identity = IdentityAnalysis.For(plans);
        foreach (var (pair, plan) in plans)
        {
            var registration = identity.RegistrationFor(plan.SourceType, plan.DestinationType);
            maps[pair].Bind(Compile(plan, typeConverters, children, registration));
        }
        return maps;
    }

    private static Func<object, object?, MapperContext, object> Compile(
        TypeMapPlan plan,
        IReadOnlyDictionary<(Type, Type), Func<object?, object?>> typeConverters,
        InlinableChildren children,
        IdentityRegistration registration)
    {
        return plan.Constructor == null
            ? CompilePropertyMap(plan, typeConverters, children, registration)
            : CompileConstructorMap(plan, typeConverters, registration);
    }

    // ── Property path: parameterless construction, then one expression ──────

    private static Func<object, object?, MapperContext, object> CompilePropertyMap(
        TypeMapPlan plan,
        IReadOnlyDictionary<(Type, Type), Func<object?, object?>> typeConverters,
        InlinableChildren children,
        IdentityRegistration registration)
    {
        var builder = new TypeMapExpressionBuilder(
            plan, children, registration, member => BuildValue(member, typeConverters, NullNestedResult(member)));
        return builder.Build().Compile();
    }

    // ── Constructor path: constructor arguments, then SetValue ──────────────

    /// <summary>The resolver of a params collection no source feeds: a new empty collection per construction.</summary>
    private static ValueResolver NewEmptyCollection(Type collectionType)
    {
        var create = Expression.Lambda<Func<object>>(Expression.Convert(Expression.New(collectionType), typeof(object))).Compile();
        return (_, _) => create();
    }

    private static Func<object, object?, MapperContext, object> CompileConstructorMap(
        TypeMapPlan plan,
        IReadOnlyDictionary<(Type, Type), Func<object?, object?>> typeConverters,
        IdentityRegistration registration)
    {
        var dstType = plan.DestinationType;
        var recordsOnlyWhenTrackingAll = MapperContext.RecordsOnlyWhenTrackingAll(registration);
        var ctor = plan.Constructor!;

        var argumentResolvers = plan.ConstructorParameters
            .Select(parameter =>
            {
                if (parameter.EmptyCollectionType is { } collectionType)
                    return NewEmptyCollection(collectionType);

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
            var value = BuildValue(member, typeConverters, NullNestedResult(member));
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

        return (src, existingDst, ctx) =>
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

            if (!recordsOnlyWhenTrackingAll || ctx.TracksAll)
                ctx.Register(src, dstType, dst);

            beforeMap?.Invoke(src, dst);

            foreach (var assign in assignmentArray)
                assign(src, dst, ctx);

            afterMap?.Invoke(src, dst);

            return dst;
        };
    }
}
