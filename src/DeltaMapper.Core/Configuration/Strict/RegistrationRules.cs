namespace DeltaMapper.Configuration.Strict;

/// <summary>Rules about how maps are registered, not about what they map.</summary>
internal static class RegistrationRules
{
    /// <summary>A pair registered more than once: only the last registration is used.</summary>
    internal static void DuplicateMaps(StrictInput input, List<string> errors)
    {
        foreach (var duplicate in input.DuplicateRegistrations)
            errors.Add($"Map from '{duplicate.SourceType.Name}' to '{duplicate.DestinationType.Name}' is registered " +
                       $"{duplicate.ProfileNames.Count} times, in profiles {string.Join(", ", duplicate.ProfileNames.Select(n => $"'{n}'"))}. " +
                       "Only the last registration is used; remove the others.");
    }
}
