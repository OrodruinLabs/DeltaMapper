namespace DeltaMapper.Runtime;

/// <summary>The words of a mapping failure; the generator links this file, so both paths agree.</summary>
internal static class MappingMessage
{
    /// <summary>The message of a value that cannot map; it names the member and the reason, never the value.</summary>
    internal static string ValueNotMappable(string member, string detail)
        => $"Cannot map a value of member '{member}'. {detail}";

    /// <summary>The message of an enum value that has no matching name in the destination enum.</summary>
    internal static string NoMatchingEnumName(string member, string sourceEnumName, string destinationEnumName)
        => ValueNotMappable(member, $"No matching name found from '{sourceEnumName}' to '{destinationEnumName}'.");

    /// <summary>The message of a null enum value that has no non-nullable member to go into.</summary>
    internal static string NullIntoNonNullableEnum(string member, string destinationEnumName)
        => $"Cannot map null enum value to non-nullable member '{member}' of type '{destinationEnumName}'.";

    /// <summary>The message of a text that is not a valid value of the destination type.</summary>
    internal static string TextNotValid(string member, string destinationTypeName)
        => ValueNotMappable(member, $"The text is not a valid '{destinationTypeName}'.");

    /// <summary>The message of a number or an enum value that does not fit the destination type.</summary>
    internal static string ValueDoesNotFit(string member, string destinationTypeName)
        => ValueNotMappable(member, $"The value does not fit '{destinationTypeName}'.");

    /// <summary>The message of an enum value that has no name to write as text.</summary>
    internal static string NoNameForValue(string member, string enumName)
        => ValueNotMappable(member, $"The value has no name in '{enumName}'.");
}
