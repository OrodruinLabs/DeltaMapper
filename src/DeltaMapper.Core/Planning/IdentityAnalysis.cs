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
internal readonly record struct MapIdentity(IdentityRegistration Registration, bool GuardsConstruction);

/// <summary>Decides which destination types one call can map the same source to twice, or reach again.</summary>
/// <remarks>The tracker key is the source object and the destination type, so this is per destination type.</remarks>
internal sealed class IdentityAnalysis
{
    private const int FewestCallsThatCanRepeat = 2;

    private readonly HashSet<Type> _mayRepeat;
    private readonly HashSet<Type> _onCycles;

    private IdentityAnalysis(HashSet<Type> mayRepeat, HashSet<Type> onCycles)
    {
        _mayRepeat = mayRepeat;
        _onCycles = onCycles;
    }

    /// <summary>One member of a map calling the map of <see cref="Child"/>.</summary>
    /// <param name="Parent">The destination type of the map holding the member.</param>
    /// <param name="Child">The map the member calls.</param>
    /// <param name="IsOpaque">True when the member is a MapFrom, or its map runs custom code or a constructor.</param>
    private readonly record struct Call(Type Parent, ChildMap Child, bool IsOpaque);

    /// <summary>Analyses the latest plan of every pair.</summary>
    /// <remarks>Repeats: on a cycle, from a collection, opaque code or no map, twice, or below a repeat.</remarks>
    internal static IdentityAnalysis For(IReadOnlyDictionary<(Type, Type), TypeMapPlan> plans)
    {
        var calls = plans.Values.SelectMany(CallsOf).ToList();
        var mayRepeat = DestinationsAnEdgeCanRepeat(calls, plans);
        var onCycles = DestinationsOnCycles(calls);
        mayRepeat.UnionWith(onCycles);
        SpreadToChildren(mayRepeat, calls.ToLookup(call => call.Parent));
        return new IdentityAnalysis(mayRepeat, onCycles);
    }

    /// <summary>The registration and the construction guard the map of the plan needs.</summary>
    internal MapIdentity IdentityOf(TypeMapPlan plan)
        => new(RegistrationFor(plan.SourceType, plan.DestinationType), CanReachItself(plan.DestinationType));

    /// <summary>When the map of the pair records its destination.</summary>
    /// <remarks>A struct source is boxed afresh on each read, so only a tracking context can find it again.</remarks>
    internal IdentityRegistration RegistrationFor(Type sourceType, Type destinationType)
        => !sourceType.IsValueType && _mayRepeat.Contains(destinationType)
            ? IdentityRegistration.Always
            : IdentityRegistration.WhenTrackingAll;

    /// <summary>True when a chain of member maps leads from the destination type back to itself.</summary>
    /// <remarks>A pair with no plan is a leaf: generated maps, ConstructUsing, hooks, MapFrom get no context.</remarks>
    internal bool CanReachItself(Type destinationType) => _onCycles.Contains(destinationType);

    private static IEnumerable<Call> CallsOf(TypeMapPlan plan)
    {
        var planIsOpaque = plan.RunsCustomCode || plan.Constructor != null;
        return plan.Members.SelectMany(member => TypeMapGraph.ChildMaps(member).Select(child =>
            new Call(plan.DestinationType, child, planIsOpaque || member.Kind == MemberMapKind.Explicit)));
    }

    private static HashSet<Type> DestinationsAnEdgeCanRepeat(
        List<Call> calls, IReadOnlyDictionary<(Type, Type), TypeMapPlan> plans)
        => calls
            .GroupBy(call => call.Child.Destination)
            .Where(group => group.Count() >= FewestCallsThatCanRepeat
                            || group.Any(call => call.Child.IsMany || call.IsOpaque || !plans.ContainsKey(call.Child.Pair)))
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
