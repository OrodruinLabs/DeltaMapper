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
}
