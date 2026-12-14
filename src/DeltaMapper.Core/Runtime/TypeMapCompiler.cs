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
        var builder = new TypeMapExpressionBuilder(
            plan, children, registration, member => BuildValue(member, typeConverters, NullResultOf(member)));
        return builder.Build().Compile();
    }

    /// <summary>What a null nested value gives: a parameter's fallback, else null or nothing for a struct.</summary>
    private static object? NullResultOf(MemberPlan member)
        => member.IsConstructorParameter ? member.Fallback : NullNestedResult(member);
}
