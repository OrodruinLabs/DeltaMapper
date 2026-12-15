namespace DeltaMapper.Configuration.Strict;

/// <summary>Finds the pairs the profiles register more than once.</summary>
internal static class DuplicateRegistrationFinder
{
    /// <summary>Each pair registered more than once, with the profile type of each counted registration.</summary>
    /// <remarks>A convention reverse map is no registration: an explicit map of the reverse pair replaces it.</remarks>
    internal static List<DuplicateRegistration> Find(IEnumerable<AddedProfile> profiles)
        => profiles
            .SelectMany(added => added.Profile.TypeMaps.Select(map => (Pair: (map.SourceType, map.DestinationType), Added: added)))
            .GroupBy(registration => registration.Pair, registration => registration.Added)
            .Select(group => new DuplicateRegistration(group.Key.SourceType, group.Key.DestinationType, CountedProfileTypes(group)))
            .Where(registration => registration.ProfileTypes.Count > 1)
            .ToList();

    /// <summary>The profile types of one pair; a type that several calls added counts as in one call.</summary>
    /// <remarks>Two modules that share a profile are no mistake; repeats inside one call still count.</remarks>
    private static List<Type> CountedProfileTypes(IEnumerable<AddedProfile> registrations)
        => registrations
            .GroupBy(added => added.Profile.GetType())
            .SelectMany(sameType => Enumerable.Repeat(sameType.Key, sameType.GroupBy(added => added.Call).Max(call => call.Count())))
            .ToList();
}
