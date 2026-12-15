using System.Diagnostics.CodeAnalysis;
using System.Linq.Expressions;
using DeltaMapper.Planning;
using static DeltaMapper.Runtime.MemberValueResolvers;

namespace DeltaMapper.Runtime;

/// <summary>Compiles every <see cref="TypeMapPlan"/> into the map delegate the registry runs.</summary>
[RequiresUnreferencedCode(RuntimeMapMessages.Reflects)]
[RequiresDynamicCode(RuntimeMapMessages.Reflects)]
internal static class TypeMapCompiler
{
    /// <summary>Compiles one map per plan, then binds each, so a map can call its children directly.</summary>
    /// <remarks>With middleware no child is called directly; the context flag is read only without it.</remarks>
    internal static Dictionary<(Type, Type), CompiledMap> CompileAll(
        IReadOnlyDictionary<(Type, Type), TypeMapPlan> plans,
        IReadOnlyDictionary<(Type, Type), TypeConverterEntry> typeConverters,
        ServiceSlots slots,
        bool hasMiddleware,
        bool fillsExistingInPlace)
    {
        var maps = plans.ToDictionary(plan => plan.Key, _ => new CompiledMap());
        var children = hasMiddleware ? InlinableChildren.None : InlinableChildren.For(maps);
        var identity = IdentityAnalysis.For(plans, children);
        var contextUse = ContextUseAnalysis.For(plans, children, identity);
        Expression<Func<object, object?, MapperContext, object>> BodyOf(
            TypeMapPlan plan, Func<(Type, Type), LambdaExpression?> newInlinedBodyOf)
            => new TypeMapExpressionBuilder(
                plan, children, identity,
                (member, skipsNull) => BuildValue(member, typeConverters, slots, NullResultOf(member), skipsNull),
                fillsExistingInPlace, newInlinedBodyOf).Build();
        var leafChildren = new LeafChildBodies(plans, identity, plan => BodyOf(plan, _ => null));
        foreach (var ((sourceType, destinationType), plan) in plans)
            maps[(sourceType, destinationType)].Bind(
                LinkDispatch.Wrap(plan, BodyOf(plan, leafChildren.NewBodyOf), maps).Compile(),
                contextUse.Uses(sourceType, destinationType));
        return maps;
    }

    /// <summary>What a null nested value gives: a parameter's fallback, else null or nothing for a struct.</summary>
    private static object? NullResultOf(MemberPlan member)
        => member.IsConstructorParameter ? member.Fallback : NullNestedResult(member);
}
