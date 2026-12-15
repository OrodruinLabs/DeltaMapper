using System.Diagnostics.CodeAnalysis;
using DeltaMapper.Runtime;
using DeltaMapper.Planning;

namespace DeltaMapper.Configuration.Strict;

/// <summary>Rules about how maps are registered and configured, not about the values they produce.</summary>
[RequiresUnreferencedCode(RuntimeMapMessages.Reflects)]
[RequiresDynamicCode(RuntimeMapMessages.Reflects)]
internal static class RegistrationRules
{
    /// <summary>A pair registered more than once: only the last registration is used.</summary>
    internal static void DuplicateMaps(StrictInput input, List<string> errors)
    {
        foreach (var duplicate in input.DuplicateRegistrations)
            errors.Add($"Map from '{TypeDisplay.Name(duplicate.SourceType)}' to '{TypeDisplay.Name(duplicate.DestinationType)}' " +
                       $"is registered {duplicate.ProfileTypes.Count} times, in profiles {ProfileList(duplicate.ProfileTypes)}. " +
                       "Only the last registration is used; remove the others.");
    }

    /// <summary>A member whose value Map needs a map for, where none is registered or generated.</summary>
    internal static void MissingNestedMaps(StrictInput input, List<string> errors)
    {
        var maps = new AvailableMaps(input.Configuration);
        errors.AddRange(input.Plans.SelectMany(plan => plan.Members.SelectMany(member =>
            maps.MissingPairs(member).Select(pair => MissingMapMessage(plan, member, pair.Source, pair.Destination)))));
    }

    /// <summary>A member configured by more than one ForMember call: only the first is used.</summary>
    internal static void DuplicateMemberConfiguration(StrictInput input, List<string> errors)
    {
        foreach (var plan in input.Plans)
        {
            foreach (var group in plan.Configuration.RepeatedMemberConfigurations())
                errors.Add($"{StrictMessage.Member(plan, group.Key)} is configured by {group.Count()} ForMember calls; " +
                           "only the first is used. Remove the others, or combine them into one ForMember call.");
        }
    }

    /// <summary>A pair strictly derived on both sides that no Include or IncludeBase links to a base.</summary>
    internal static void DerivedMapNotIncluded(StrictInput input, List<string> errors)
    {
        errors.AddRange(UnlinkedDerivedMaps(input.Plans)
            .GroupBy(unlinked => (unlinked.BaseMap, unlinked.Derived.SourceType))
            .Select(group => UnlinkedMessage(group.Key.BaseMap, group.Select(unlinked => unlinked.Derived).ToList())));
    }

    /// <summary>Each unlinked derived map with its nearest base, when that base has no link for its source.</summary>
    private static IEnumerable<(TypeMapPlan Derived, TypeMapPlan BaseMap)> UnlinkedDerivedMaps(IReadOnlyList<TypeMapPlan> plans)
    {
        var linked = plans.SelectMany(plan => plan.Links).ToHashSet();
        foreach (var plan in plans.Where(plan => !linked.Contains((plan.SourceType, plan.DestinationType))))
        {
            if (NearestBase(plan, plans) is { } baseMap && baseMap.Links.All(link => link.Source != plan.SourceType))
                yield return (plan, baseMap);
        }
    }

    /// <summary>The registered map the plan derives from on both sides, closest source first.</summary>
    /// <remarks>A shared source cannot select the map; a shared destination marks a per-source map.</remarks>
    private static TypeMapPlan? NearestBase(TypeMapPlan plan, IReadOnlyList<TypeMapPlan> plans)
    {
        var bases = plans.Where(candidate => candidate.SourceType != plan.SourceType
                                             && candidate.DestinationType != plan.DestinationType
                                             && candidate.SourceType.IsAssignableFrom(plan.SourceType)
                                             && candidate.DestinationType.IsAssignableFrom(plan.DestinationType)).ToList();
        return bases
            .OrderBy(candidate => bases.Count(other => candidate.SourceType.IsAssignableFrom(other.SourceType)))
            .ThenBy(candidate => bases.Count(other => candidate.DestinationType.IsAssignableFrom(other.DestinationType)))
            .ThenBy(candidate => candidate.SourceType.FullName, StringComparer.Ordinal)
            .ThenBy(candidate => candidate.DestinationType.FullName, StringComparer.Ordinal)
            .FirstOrDefault();
    }

    private static string UnlinkedMessage(TypeMapPlan baseMap, IReadOnlyList<TypeMapPlan> derived)
    {
        var baseDescription = $"the map from '{TypeDisplay.Name(baseMap.SourceType)}' to '{TypeDisplay.Name(baseMap.DestinationType)}'";
        if (derived.Count == 1)
            return $"{StrictMessage.Map(derived[0])} derives from {baseDescription} but is not linked to it, " +
                   "so it takes none of that map's configuration and mapping through the base pair does not use it. " +
                   $"Call Include<{PairArguments(derived[0])}>() on the base map or IncludeBase<{PairArguments(baseMap)}>() on the derived map.";
        return $"Maps {string.Join(", ", derived.Select(plan => $"'{TypeDisplay.Name(plan.SourceType)}' to '{TypeDisplay.Name(plan.DestinationType)}'"))} derive from {baseDescription} but are not linked to it, " +
               "so they take none of that map's configuration and mapping through the base pair does not use them. " +
               "A base map links each source to one destination; call Include or IncludeBase for one of them.";
    }

    private static string PairArguments(TypeMapPlan plan)
        => $"{TypeDisplay.Name(plan.SourceType)}, {TypeDisplay.Name(plan.DestinationType)}";

    private static string MissingMapMessage(TypeMapPlan plan, MemberPlan member, Type source, Type destination)
    {
        var pair = $"'{TypeDisplay.Name(source)}' to '{TypeDisplay.Name(destination)}'";
        var where = $"{StrictMessage.Member(plan, member.Name)} maps {pair}, ";
        return CanBeMappedByCreateMap(source) && CanBeMappedByCreateMap(destination)
            ? $"{where}but no map for that pair is registered or generated, so Map throws. " +
              $"Add CreateMap<{TypeDisplay.Name(source)}, {TypeDisplay.Name(destination)}>()."
            : $"{where}but there is no map or element conversion for that pair, so Map throws.";
    }

    private static bool CanBeMappedByCreateMap(Type type) => type.IsClass || type.IsInterface;

    /// <summary>Each profile type once, in order of first registration, with its count when above one.</summary>
    private static string ProfileList(IReadOnlyList<Type> profileTypes)
    {
        var simpleNameCounts = profileTypes.Distinct().GroupBy(type => type.Name).ToDictionary(group => group.Key, group => group.Count());
        return string.Join(", ", profileTypes
            .GroupBy(type => type)
            .Select(group => group.Count() == 1
                ? $"'{ProfileName(group.Key, simpleNameCounts)}'"
                : $"'{ProfileName(group.Key, simpleNameCounts)}' ({group.Count()} registrations)"));
    }

    private static string ProfileName(Type profile, Dictionary<string, int> simpleNameCounts)
        => simpleNameCounts[profile.Name] > 1 ? profile.FullName ?? profile.Name : profile.Name;
}
