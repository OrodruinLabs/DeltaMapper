namespace DeltaMapper;

/// <summary>Opt-in rules for <see cref="MapperConfiguration.AssertConfigurationIsValid(ValidationRules)"/>.</summary>
[Flags]
public enum ValidationRules
{
    /// <summary>Only the checks of the plain <c>AssertConfigurationIsValid()</c> call.</summary>
    Default = 0,

    /// <summary>The same source and destination pair is registered more than once; only the last counts.</summary>
    DuplicateMaps = 8,

    /// <summary>A nested member, collection element or dictionary entry maps through a pair with no map.</summary>
    MissingNestedMaps = 32,

    /// <summary>A map has more than one ForMember call for a member; only the first is used.</summary>
    DuplicateMemberConfiguration = 64
}
