using static DeltaMapper.Planning.TypeInspection;

namespace DeltaMapper.Planning;

/// <summary>The graph of type pairs a map reaches through its nested, collection and dictionary members.</summary>
internal static class TypeMapGraph
{
    /// <summary>The pairs from which a chain of member maps leads back to the same pair.</summary>
    internal static HashSet<(Type, Type)> PairsOnCycles(IReadOnlyDictionary<(Type, Type), TypeMapPlan> plans)
    {
        var edges = plans.ToDictionary(
            plan => plan.Key,
            plan => ChildPairs(plan.Value).Where(plans.ContainsKey).ToList());
        return [.. plans.Keys.Where(pair => Reaches(edges, pair, pair))];
    }

    private static bool Reaches(Dictionary<(Type, Type), List<(Type, Type)>> edges, (Type, Type) from, (Type, Type) target)
    {
        var visited = new HashSet<(Type, Type)>();
        var pending = new Stack<(Type, Type)>(edges[from]);
        while (pending.Count > 0)
        {
            var pair = pending.Pop();
            if (pair == target)
                return true;
            if (visited.Add(pair))
                foreach (var next in edges[pair])
                    pending.Push(next);
        }
        return false;
    }

    private static IEnumerable<(Type, Type)> ChildPairs(TypeMapPlan plan)
        => plan.Members.SelectMany(ChildPairs);

    private static IEnumerable<(Type, Type)> ChildPairs(MemberPlan member)
    {
        switch (member.Conversion)
        {
            case ConversionKind.NestedMap:
                yield return (member.SourceValueType!, member.Type);
                break;
            case ConversionKind.Collection:
                yield return (member.SourceElementType!, member.DestinationElementType!);
                break;
            case ConversionKind.Dictionary
                when IsDictionaryMapping(member.SourceValueType!, member.Type, out var srcKey, out var srcVal, out var dstKey, out var dstVal):
                yield return (srcKey!, dstKey!);
                yield return (srcVal!, dstVal!);
                break;
        }
    }
}
