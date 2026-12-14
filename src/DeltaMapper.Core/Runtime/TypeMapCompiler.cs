using DeltaMapper.Planning;
using static DeltaMapper.Runtime.MemberValueResolvers;

namespace DeltaMapper.Runtime;

/// <summary>Compiles every <see cref="TypeMapPlan"/> into the map delegate the registry runs.</summary>
internal static class TypeMapCompiler
{
    /// <summary>Compiles one map per plan, then binds each, so a map can call its children directly.</summary>
    /// <remarks>With middleware no child is called directly; the context flag is read only without it.</remarks>
    internal static Dictionary<(Type, Type), CompiledMap> CompileAll(
        IReadOnlyDictionary<(Type, Type), TypeMapPlan> plans,
        IReadOnlyDictionary<(Type, Type), Func<object?, object?>> typeConverters,
        bool hasMiddleware,
        bool fillsExistingInPlace)
    {
        var maps = plans.ToDictionary(plan => plan.Key, _ => new CompiledMap());
        var children = hasMiddleware ? InlinableChildren.None : InlinableChildren.For(maps);
        var identity = IdentityAnalysis.For(plans, children);
        var contextUse = ContextUseAnalysis.For(plans, children, identity);
        foreach (var ((sourceType, destinationType), plan) in plans)
            maps[(sourceType, destinationType)].Bind(
                Compile(plan, typeConverters, children, identity, fillsExistingInPlace), contextUse.Uses(sourceType, destinationType));
        return maps;
    }

    private static Func<object, object?, MapperContext, object> Compile(
        TypeMapPlan plan,
        IReadOnlyDictionary<(Type, Type), Func<object?, object?>> typeConverters,
        InlinableChildren children,
        IdentityAnalysis identity,
        bool fillsExistingInPlace)
    {
        var builder = new TypeMapExpressionBuilder(
            plan, children, identity, member => BuildValue(member, typeConverters, NullResultOf(member)), fillsExistingInPlace);
        return builder.Build().Compile();
    }

    /// <summary>What a null nested value gives: a parameter's fallback, else null or nothing for a struct.</summary>
    private static object? NullResultOf(MemberPlan member)
        => member.IsConstructorParameter ? member.Fallback : NullNestedResult(member);
}
