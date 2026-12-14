using DeltaMapper.Planning;

namespace DeltaMapper.Configuration.Strict;

/// <summary>Rules about how maps are registered and configured, not about the values they produce.</summary>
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
    internal static void MissingNestedMaps(StrictInput input, MapperConfiguration config, List<string> errors)
    {
        var maps = new AvailableMaps(config);
        errors.AddRange(input.Plans.SelectMany(plan => plan.Members.SelectMany(member =>
            maps.MissingPairs(member).Select(pair => MissingMapMessage(plan, member, pair.Source, pair.Destination)))));
    }

    /// <summary>A member configured by more than one ForMember call: only the first is used.</summary>
    internal static void DuplicateMemberConfiguration(StrictInput input, List<string> errors)
    {
        foreach (var plan in input.Plans)
        {
            foreach (var group in plan.Configuration.RepeatedMemberConfigurations())
                errors.Add($"Member '{group.Key}' on destination type '{TypeDisplay.Name(plan.DestinationType)}' " +
                           $"(source: '{TypeDisplay.Name(plan.SourceType)}') is configured by {group.Count()} ForMember calls; " +
                           "only the first is used. Remove the others, or combine them into one ForMember call.");
        }
    }

    private static string MissingMapMessage(TypeMapPlan plan, MemberPlan member, Type source, Type destination)
    {
        var pair = $"'{TypeDisplay.Name(source)}' to '{TypeDisplay.Name(destination)}'";
        var where = $"Member '{member.Name}' on destination type '{TypeDisplay.Name(plan.DestinationType)}' " +
                    $"(source: '{TypeDisplay.Name(plan.SourceType)}') maps {pair}, ";
        return TypeInspection.IsTraversableType(source) && TypeInspection.IsTraversableType(destination)
            ? $"{where}but no map for that pair is registered or generated, so Map throws. " +
              $"Add CreateMap<{TypeDisplay.Name(source)}, {TypeDisplay.Name(destination)}>()."
            : $"{where}but there is no map or element conversion for that pair, so Map throws.";
    }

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
