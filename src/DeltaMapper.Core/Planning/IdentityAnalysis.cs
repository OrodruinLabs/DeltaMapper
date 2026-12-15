using System.Diagnostics.CodeAnalysis;
using DeltaMapper.Runtime;

namespace DeltaMapper.Planning;

/// <summary>When a map records the destination it builds, so a later map of the same source can reuse it.</summary>
internal enum IdentityRegistration
{
    /// <summary>Only a context that tracks every map records it.</summary>
    WhenTrackingAll,

    /// <summary>The same source object may be mapped again in one call.</summary>
    Always,
}

/// <summary>What a map needs so one call meets the same source object twice safely.</summary>
/// <param name="Registration">When the map records the destination it builds.</param>
/// <param name="GuardsConstruction">True when a constructor map marks its source while its arguments are read.</param>
/// <param name="RecordedUnder">The destination types it records under: its own, then those of its base maps.</param>
internal readonly record struct MapIdentity(
    IdentityRegistration Registration, bool GuardsConstruction, IReadOnlyList<Type> RecordedUnder);

/// <summary>Decides which destination types one call can map the same source to twice, or reach again.</summary>
/// <remarks>The tracker key is the source object and the destination type, so this is per destination type.</remarks>
[RequiresUnreferencedCode(RuntimeMapMessages.Reflects)]
[RequiresDynamicCode(RuntimeMapMessages.Reflects)]
internal sealed class IdentityAnalysis
{
    private const int FewestCallsThatCanRepeat = 2;

    private readonly HashSet<Type> _mayRepeat;
    private readonly HashSet<Type> _onCycles;
    private readonly HashSet<Type> _repeatOnlyInTheirList;
    private readonly Dictionary<(Type, Type), (Type Source, Type Destination)> _linkedBase;

    private IdentityAnalysis(
        HashSet<Type> mayRepeat,
        HashSet<Type> onCycles,
        HashSet<Type> repeatOnlyInTheirList,
        Dictionary<(Type, Type), (Type Source, Type Destination)> linkedBase)
    {
        _mayRepeat = mayRepeat;
        _onCycles = onCycles;
        _repeatOnlyInTheirList = repeatOnlyInTheirList;
        _linkedBase = linkedBase;
    }

    /// <summary>One member of a map calling the map of <see cref="Child"/>.</summary>
    /// <param name="Parent">The destination type of the map holding the member.</param>
    /// <param name="Child">The map the member calls.</param>
    /// <param name="IsOpaque">True when the member is a MapFrom, or its map runs custom code or a constructor.</param>
    /// <param name="IsDirectClassListCopy">True for a typed list copy of classes that calls its child directly.</param>
    private readonly record struct Call(Type Parent, ChildMap Child, bool IsOpaque, bool IsDirectClassListCopy);

    /// <summary>Analyses each pair's latest plan; a list scans only for <paramref name="children"/> it calls.</summary>
    /// <remarks>Repeats: cycle, collection bar a lone list, opaque code, no map, two calls, repeating parent.</remarks>
    internal static IdentityAnalysis For(IReadOnlyDictionary<(Type, Type), TypeMapPlan> plans, InlinableChildren children)
    {
        var calls = plans.Values.SelectMany(plan => CallsOf(plan, children)).ToList();
        var mayRepeat = DestinationsAnEdgeCanRepeat(calls, plans);
        var onCycles = DestinationsOnCycles(calls);
        mayRepeat.UnionWith(onCycles);
        SpreadToChildren(mayRepeat, calls.ToLookup(call => call.Parent));
        var repeatOnlyInTheirList = DestinationsRepeatingOnlyInTheirList(calls, mayRepeat);
        var linkedBase = plans.Values
            .SelectMany(plan => plan.Links.Select(link => (Derived: link, Base: (plan.SourceType, plan.DestinationType))))
            .ToDictionary(link => link.Derived, link => link.Base);
        return new IdentityAnalysis(mayRepeat, onCycles, repeatOnlyInTheirList, linkedBase);
    }

    /// <summary>The registration, the construction guard and the record keys the map of the plan needs.</summary>
    internal MapIdentity IdentityOf(TypeMapPlan plan)
        => new(
            RegistrationFor(plan.SourceType, plan.DestinationType),
            CanReachItself(plan.DestinationType),
            DestinationsRecordedFor(plan));

    /// <summary>The map's own destination type, then those of the base maps whose dispatch can reach it.</summary>
    /// <remarks>A member typed as a base destination looks the source up under that type.</remarks>
    private List<Type> DestinationsRecordedFor(TypeMapPlan plan)
    {
        List<Type> recorded = [plan.DestinationType];
        for (var pair = (plan.SourceType, plan.DestinationType); _linkedBase.TryGetValue(pair, out var baseMap); pair = baseMap)
            recorded.Add(baseMap.Destination);
        return recorded;
    }

    /// <summary>When the map of the pair records its destination.</summary>
    /// <remarks>A struct source is boxed afresh on each read, so only a tracking context can find it again.</remarks>
    internal IdentityRegistration RegistrationFor(Type sourceType, Type destinationType)
        => !sourceType.IsValueType && _mayRepeat.Contains(destinationType) && !RepeatsOnlyInItsList(destinationType)
            ? IdentityRegistration.Always
            : IdentityRegistration.WhenTrackingAll;

    /// <summary>True when the destination type can repeat only inside the one typed list copy to it.</summary>
    /// <remarks>The list copy finds a repeat among its own elements; a tracking context still records it.</remarks>
    internal bool RepeatsOnlyInItsList(Type destinationType) => _repeatOnlyInTheirList.Contains(destinationType);

    /// <summary>True when a chain of member maps leads from the destination type back to itself.</summary>
    /// <remarks>A pair with no plan is a leaf: the code behind it gets no context.</remarks>
    internal bool CanReachItself(Type destinationType) => _onCycles.Contains(destinationType);

    /// <summary>True when the map can recurse: it reaches itself or runs user code.</summary>
    internal bool CanRecurse(TypeMapPlan plan) => CanReachItself(plan.DestinationType) || plan.RunsUserCode;

    private static IEnumerable<Call> CallsOf(TypeMapPlan plan, InlinableChildren children)
    {
        var planIsOpaque = plan.RunsCustomCode || plan.Constructor != null;
        // DirectChildCall alone also passes a list into Nullable<T> elements, which IsCopyOfClasses rules out.
        var memberCalls = plan.Members.SelectMany(member => TypeMapGraph.ChildMaps(member).Select(child =>
            new Call(
                plan.DestinationType,
                child,
                planIsOpaque || member.Kind == MemberMapKind.Explicit,
                TypedListCopy.IsCopyOfClasses(member) && DirectChildCall.Of(member, children) is not null)));

        // A base map runs a linked derived map in place of its own body, so it calls that map once.
        var dispatches = plan.Links.Select(link => new Call(
            plan.DestinationType, new ChildMap(link.Source, link.Destination, IsMany: false), IsOpaque: false, IsDirectClassListCopy: false));
        return memberCalls.Concat(dispatches);
    }

    private static HashSet<Type> DestinationsAnEdgeCanRepeat(
        List<Call> calls, IReadOnlyDictionary<(Type, Type), TypeMapPlan> plans)
        => calls
            .GroupBy(call => call.Child.Destination)
            .Where(group => group.Count() >= FewestCallsThatCanRepeat
                            || group.Any(call => call.Child.IsMany || call.IsOpaque || !plans.ContainsKey(call.Child.Pair)))
            .Select(group => group.Key)
            .ToHashSet();

    /// <summary>The destinations whose only call is a typed list copy, under a parent that cannot repeat.</summary>
    /// <remarks>A cycle through the destination enters by that one call, so its parent is on it and repeats.</remarks>
    private static HashSet<Type> DestinationsRepeatingOnlyInTheirList(List<Call> calls, HashSet<Type> mayRepeat)
        => calls
            .GroupBy(call => call.Child.Destination)
            .Where(group => group.ToArray() is [{ IsDirectClassListCopy: true, IsOpaque: false } call]
                            && !mayRepeat.Contains(call.Parent))
            .Select(group => group.Key)
            .ToHashSet();

    private static HashSet<Type> DestinationsOnCycles(List<Call> calls)
    {
        var edges = calls
            .SelectMany(call => new[] { call.Parent, call.Child.Destination })
            .Distinct()
            .ToDictionary(type => type, _ => new List<Type>());
        foreach (var call in calls)
            edges[call.Parent].Add(call.Child.Destination);
        return CycleFinder.NodesOnCycles(edges);
    }

    private static void SpreadToChildren(HashSet<Type> mayRepeat, ILookup<Type, Call> callsByParent)
    {
        var pending = new Queue<Type>(mayRepeat);
        while (pending.Count > 0)
            foreach (var call in callsByParent[pending.Dequeue()])
                if (mayRepeat.Add(call.Child.Destination))
                    pending.Enqueue(call.Child.Destination);
    }
}
