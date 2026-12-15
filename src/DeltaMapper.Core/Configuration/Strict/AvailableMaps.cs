using System.Diagnostics.CodeAnalysis;
using DeltaMapper.Runtime;
using DeltaMapper.Planning;

namespace DeltaMapper.Configuration.Strict;

/// <summary>Which source and destination pairs Map can run, answered by the configuration Map runs on.</summary>
[RequiresUnreferencedCode(RuntimeMapMessages.Reflects)]
[RequiresDynamicCode(RuntimeMapMessages.Reflects)]
internal sealed class AvailableMaps(MapperConfiguration config)
{
    /// <summary>The pairs a member maps through that no map serves; empty when Map can run the member.</summary>
    internal IEnumerable<(Type Source, Type Destination)> MissingPairs(MemberPlan member)
        => member.Conversion switch
        {
            ConversionKind.NestedMap => MissingNestedPair(member),
            ConversionKind.Collection => MissingElementPair(member, member.SourceElementType!, member.DestinationElementType!),
            ConversionKind.Dictionary => MissingEntryPairs(member),
            _ => []
        };

    private IEnumerable<(Type Source, Type Destination)> MissingNestedPair(MemberPlan member)
    {
        var declared = member.SourceValueType!;
        if (member.NestedSource == NestedSource.Declared && !config.CanMap(declared, member.Type))
            yield return (declared, member.Type);
    }

    /// <summary>The pair of items or values when no map serves it and no converter or simple conversion does.</summary>
    private IEnumerable<(Type Source, Type Destination)> MissingElementPair(MemberPlan member, Type sourceElement, Type destinationElement)
    {
        if (member.Element == null && !config.CanMapOrCopyElements(sourceElement, destinationElement))
            yield return (sourceElement, destinationElement);
    }

    private IEnumerable<(Type Source, Type Destination)> MissingEntryPairs(MemberPlan member)
    {
        if (!TypeInspection.IsDictionaryMapping(
                member.SourceValueType!, member.Type, out var sourceKey, out var sourceValue, out var destinationKey, out var destinationValue))
            yield break;

        if (!TypeInspection.IsDirectlyAssignable(sourceKey, destinationKey)
            && !config.CanMap(sourceKey, destinationKey))
            yield return (sourceKey, destinationKey);
        foreach (var pair in MissingElementPair(member, sourceValue, destinationValue))
            yield return pair;
    }
}
