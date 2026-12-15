using System.Diagnostics.CodeAnalysis;
using DeltaMapper.Runtime;
using static DeltaMapper.Planning.TypeInspection;

namespace DeltaMapper.Planning;

/// <summary>A map a member calls: the pair it runs, and whether the member can call it more than once.</summary>
internal readonly record struct ChildMap(Type Source, Type Destination, bool IsMany)
{
    internal (Type, Type) Pair => (Source, Destination);
}

/// <summary>The child maps a member calls, the one rule for an edge of the identity analysis graph.</summary>
[RequiresUnreferencedCode(RuntimeMapMessages.Reflects)]
[RequiresDynamicCode(RuntimeMapMessages.Reflects)]
internal static class TypeMapGraph
{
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
