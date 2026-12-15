using System.Diagnostics.CodeAnalysis;
using System.Linq.Expressions;
using DeltaMapper.Planning;

namespace DeltaMapper.Runtime;

/// <summary>Decides which child maps are leaves, compiled into the map that calls them.</summary>
/// <remarks>A leaf cannot recurse, runs no user code, links no derived map and calls no map in the plan set.</remarks>
[RequiresUnreferencedCode(RuntimeMapMessages.Reflects)]
[RequiresDynamicCode(RuntimeMapMessages.Reflects)]
internal sealed class LeafChildBodies(
    IReadOnlyDictionary<(Type, Type), TypeMapPlan> plans,
    IdentityAnalysis identity,
    Func<TypeMapPlan, LambdaExpression> buildBody)
{
    /// <summary>A new body of the child map of the pair; null when the child is not a leaf.</summary>
    /// <remarks>Each call builds its own tree, so no node is shared between two call sites.</remarks>
    internal LambdaExpression? NewBodyOf((Type, Type) pair)
        => plans.TryGetValue(pair, out var plan) && IsLeaf(plan) ? buildBody(plan) : null;

    private bool IsLeaf(TypeMapPlan plan)
        => plan.Links.Count == 0 && !identity.CanRecurse(plan) && !plan.Members.Any(CallsAMap);

    private bool CallsAMap(MemberPlan member)
        => TypeMapGraph.ChildMaps(member).Any(child => plans.ContainsKey(child.Pair));
}
