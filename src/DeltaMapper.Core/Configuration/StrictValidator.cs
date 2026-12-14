using DeltaMapper.Configuration.Strict;

namespace DeltaMapper.Configuration;

/// <summary>Runs the rules a caller opted into with <see cref="ValidationRules"/>; builds no projections.</summary>
internal static class StrictValidator
{
    /// <summary>Every rule with its flag, in the order its errors are reported.</summary>
    private static readonly (ValidationRules Rule, StrictRule Check)[] Rules =
    [
        (ValidationRules.NullableToNonNullable, ValueRules.NullableToNonNullable),
        (ValidationRules.IncompatibleMemberTypes, ValueRules.IncompatibleMemberTypes),
        (ValidationRules.IgnoredConstructorParameter, ValueRules.IgnoredConstructorParameter),
        (ValidationRules.DuplicateMaps, RegistrationRules.DuplicateMaps),
        (ValidationRules.EnumMembersMissing, ValueRules.EnumMembersMissing),
        (ValidationRules.MissingNestedMaps, RegistrationRules.MissingNestedMaps),
        (ValidationRules.DuplicateMemberConfiguration, RegistrationRules.DuplicateMemberConfiguration),
        (ValidationRules.NullSubstituteType, ValueRules.NullSubstituteType),
        (ValidationRules.ProjectionDiffersFromMap, MatchingRules.ProjectionDiffersFromMap),
        (ValidationRules.NonPublicAccessors, MatchingRules.NonPublicAccessors),
        (ValidationRules.StructDestinationCallbacks, MatchingRules.StructDestinationCallbacks),
        (ValidationRules.CaseCollidingMembers, MatchingRules.CaseCollidingMembers),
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
