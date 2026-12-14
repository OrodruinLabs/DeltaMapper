using DeltaMapper.Configuration.Strict;

namespace DeltaMapper.Configuration;

/// <summary>Runs the rules a caller opted into with <see cref="ValidationRules"/>; builds no projections.</summary>
internal static class StrictValidator
{
    /// <summary>Every rule with its flag, in the order its errors are reported.</summary>
    private static readonly (ValidationRules Rule, Action<StrictInput, List<string>> Check)[] Rules =
    [
        (ValidationRules.DuplicateMaps, RegistrationRules.DuplicateMaps),
    ];

    /// <summary>Returns one line per error of the enabled rules; empty when none is enabled or all pass.</summary>
    internal static IReadOnlyList<string> Validate(ValidationRules enabled, StrictInput input)
    {
        var errors = new List<string>();
        foreach (var (rule, check) in Rules)
        {
            if (enabled.HasFlag(rule))
                check(input, errors);
        }

        return errors;
    }
}
