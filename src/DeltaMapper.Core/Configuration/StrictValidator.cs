using DeltaMapper.Configuration.Strict;

namespace DeltaMapper.Configuration;

/// <summary>Runs the rules a caller opted into with <see cref="ValidationRules"/>; builds no projections.</summary>
internal static class StrictValidator
{
    /// <summary>Every rule with its flag, in the order its errors are reported.</summary>
    private static readonly (ValidationRules Rule, Action<StrictInput, MapperConfiguration, List<string>> Check)[] Rules =
    [
        (ValidationRules.DuplicateMaps, (input, _, errors) => RegistrationRules.DuplicateMaps(input, errors)),
        (ValidationRules.MissingNestedMaps, RegistrationRules.MissingNestedMaps),
        (ValidationRules.DuplicateMemberConfiguration, (input, _, errors) => RegistrationRules.DuplicateMemberConfiguration(input, errors)),
    ];

    /// <summary>Returns one line per error of the enabled rules; empty when none is enabled or all pass.</summary>
    /// <remarks>The configuration answers the rules that ask what Map can run, so they agree with it.</remarks>
    internal static IReadOnlyList<string> Validate(ValidationRules enabled, StrictInput input, MapperConfiguration config)
    {
        var errors = new List<string>();
        foreach (var (rule, check) in Rules)
        {
            if (enabled.HasFlag(rule))
                check(input, config, errors);
        }

        return errors;
    }
}
