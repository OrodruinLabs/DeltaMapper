namespace DeltaMapper;

/// <summary>Opt-in rules for <see cref="MapperConfiguration.AssertConfigurationIsValid(ValidationRules)"/>.</summary>
[Flags]
public enum ValidationRules
{
    /// <summary>Only the checks of the plain <c>AssertConfigurationIsValid()</c> call.</summary>
    Default = 0,

    /// <summary>The same source and destination pair is registered more than once; only the last counts.</summary>
    DuplicateMaps = 8
}
