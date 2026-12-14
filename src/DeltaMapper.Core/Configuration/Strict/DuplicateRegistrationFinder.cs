namespace DeltaMapper.Configuration.Strict;

/// <summary>Finds the pairs the profiles register more than once.</summary>
internal static class DuplicateRegistrationFinder
{
    /// <summary>Each pair registered more than once, with the profile of each registration, in order.</summary>
    /// <remarks>A convention reverse map is no registration: an explicit map of the reverse pair replaces it.</remarks>
    internal static List<DuplicateRegistration> Find(IEnumerable<Profile> profiles)
        => profiles
            .SelectMany(profile => profile.TypeMaps.Select(map => (map.SourceType, map.DestinationType, ProfileType: profile.GetType())))
            .GroupBy(registration => (registration.SourceType, registration.DestinationType))
            .Where(group => group.Count() > 1)
            .Select(group => new DuplicateRegistration(
                group.Key.SourceType, group.Key.DestinationType, group.Select(r => r.ProfileType).ToList()))
            .ToList();
}
