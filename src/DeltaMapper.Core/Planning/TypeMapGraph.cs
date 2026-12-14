using static DeltaMapper.Planning.TypeInspection;

namespace DeltaMapper.Planning;

/// <summary>A map a member calls: the pair it runs, and whether the member can call it more than once.</summary>
internal readonly record struct ChildMap(Type Source, Type Destination, bool IsMany)
{
    internal (Type, Type) Pair => (Source, Destination);
}

/// <summary>The graph of type pairs a map reaches through its nested, collection and dictionary members.</summary>
internal static class TypeMapGraph
{
    /// <summary>The pairs from which a chain of member maps leads back to the same pair.</summary>
    internal static HashSet<(Type, Type)> PairsOnCycles(IReadOnlyDictionary<(Type, Type), TypeMapPlan> plans)
    {
        var edges = plans.ToDictionary(
            plan => plan.Key,
            plan => ChildMaps(plan.Value).Select(child => child.Pair).Where(plans.ContainsKey).ToList());
        return CycleFinder.NodesOnCycles(edges);
    }

    /// <summary>The maps the members of <paramref name="plan"/> call: the one rule for an edge of the graph.</summary>
    internal static IEnumerable<ChildMap> ChildMaps(TypeMapPlan plan)
        => plan.Members.SelectMany(ChildMaps);

    /// <summary>The maps <paramref name="member"/> calls; none when its value is copied or converted.</summary>
    internal static IEnumerable<ChildMap> ChildMaps(MemberPlan member)
    {
        switch (member.Conversion)
        {
            case ConversionKind.NestedMap:
                yield return new ChildMap(member.SourceValueType!, member.Type, IsMany: false);
                break;
            case ConversionKind.Collection:
                yield return ManyMaps(member.SourceElementType!, member.DestinationElementType!);
                break;
            case ConversionKind.Dictionary
                when IsDictionaryMapping(member.SourceValueType!, member.Type, out var srcKey, out var srcVal, out var dstKey, out var dstVal):
                yield return new ChildMap(srcKey!, dstKey!, IsMany: true);
                yield return ManyMaps(srcVal!, dstVal!);
                break;
        }
    }

    /// <summary>The map of an element or value a member calls for each item, as the runtime runs it.</summary>
    private static ChildMap ManyMaps(Type source, Type destination)
    {
        var pair = ElementMapPair(source, destination);
        return new ChildMap(pair.Source, pair.Destination, IsMany: true);
    }
}
