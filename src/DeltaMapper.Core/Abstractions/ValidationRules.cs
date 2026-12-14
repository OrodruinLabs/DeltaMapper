namespace DeltaMapper;

/// <summary>Opt-in rules for <see cref="MapperConfiguration.AssertConfigurationIsValid(ValidationRules)"/>.</summary>
[Flags]
public enum ValidationRules
{
    /// <summary>Only the checks of the plain <c>AssertConfigurationIsValid()</c> call.</summary>
    Default = 0,

    /// <summary>A <see cref="Nullable{T}"/> source member is read by name into a non-nullable value member.</summary>
    NullableToNonNullable = 1,

    /// <summary>A by-name source of a property or a parameter with no default has no conversion to its type.</summary>
    IncompatibleMemberTypes = 2,

    /// <summary>A constructor parameter with no declared default is ignored, so it receives <c>default</c>.</summary>
    IgnoredConstructorParameter = 4,

    /// <summary>The same source and destination pair is registered more than once; only the last counts.</summary>
    DuplicateMaps = 8,

    /// <summary>A source enum value has no destination member of its name, so Map throws for that value.</summary>
    EnumMembersMissing = 16,

    /// <summary>A nested member, collection element or dictionary entry maps through a pair with no map.</summary>
    MissingNestedMaps = 32,

    /// <summary>A map has more than one ForMember call for a member; only the first is used.</summary>
    DuplicateMemberConfiguration = 64,

    /// <summary>A <c>NullSubstitute</c> value has a type the member cannot hold, so Map throws for a null.</summary>
    NullSubstituteType = 512
}
