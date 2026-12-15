using System.Diagnostics.CodeAnalysis;
using DeltaMapper.Runtime;

namespace DeltaMapper.Planning;

/// <summary>Decides which maps leave the call's context alone, so calls can share one read-only context.</summary>
/// <remarks>Built once per configuration; a pair it does not know uses the context.</remarks>
[RequiresUnreferencedCode(RuntimeMapMessages.Reflects)]
[RequiresDynamicCode(RuntimeMapMessages.Reflects)]
internal sealed class ContextUseAnalysis
{
    private readonly IReadOnlyDictionary<(Type, Type), TypeMapPlan> _plans;
    private readonly InlinableChildren _children;
    private readonly IdentityAnalysis _identity;
    private readonly Dictionary<(Type, Type), bool> _usesContext = [];

    private ContextUseAnalysis(
        IReadOnlyDictionary<(Type, Type), TypeMapPlan> plans, InlinableChildren children, IdentityAnalysis identity)
    {
        _plans = plans;
        _children = children;
        _identity = identity;
    }

    /// <summary>Decides every pair of <paramref name="plans"/>, given the <paramref name="children"/>.</summary>
    internal static ContextUseAnalysis For(
        IReadOnlyDictionary<(Type, Type), TypeMapPlan> plans, InlinableChildren children, IdentityAnalysis identity)
    {
        var analysis = new ContextUseAnalysis(plans, children, identity);
        foreach (var pair in plans.Keys)
            analysis.Decide(pair);
        return analysis;
    }

    /// <summary>True unless the pair's map, direct children and derived maps never write to the context.</summary>
    /// <remarks>Writes record or guard a construction; services and parameter reads count; doubt is true.</remarks>
    internal bool Uses(Type sourceType, Type destinationType)
        => !_usesContext.TryGetValue((sourceType, destinationType), out var uses) || uses;

    /// <summary>Every pair on a cycle guards its construction, so the walk through children ends there.</summary>
    private bool Decide((Type, Type) pair)
    {
        if (_usesContext.TryGetValue(pair, out var known))
            return known;

        var plan = _plans[pair];
        var identity = _identity.IdentityOf(plan);
        return _usesContext[pair] = identity.Registration == IdentityRegistration.Always
                                    || identity.GuardsConstruction
                                    || plan.Members.Any(MemberUsesContext)
                                    || plan.Links.Any(Decide);
    }

    /// <summary>True when the member keeps a service or reads a parameter, or its child map or call does.</summary>
    private bool MemberUsesContext(MemberPlan member)
        => member.ServiceType is not null
           || member.Configuration is { ReadsParameters: true }
           || (TypeMapGraph.ChildMaps(member).Any()
               && (DirectChildCall.Of(member, _children) is not { } direct
                   || _identity.RepeatsOnlyInItsList(direct.Destination)
                   || Decide(direct.Pair)));
}
