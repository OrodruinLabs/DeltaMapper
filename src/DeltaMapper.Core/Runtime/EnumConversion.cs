using System.Collections.Concurrent;
using System.Collections.Frozen;

namespace DeltaMapper.Runtime;

/// <summary>Maps an enum value to a destination enum by member name, including composite [Flags] values.</summary>
internal static class EnumConversion
{
    private static readonly ConcurrentDictionary<Type, FrozenSet<string>> _enumNameCache = new();
    private static readonly ConcurrentDictionary<Type, (string Name, ulong Value)[]> _enumMembersCache = new();

    internal static FrozenSet<string> GetOrCreateEnumNameMap(Type enumType)
    {
        return _enumNameCache.GetOrAdd(enumType, t => Enum.GetNames(t).ToFrozenSet());
    }

    private static (string Name, ulong Value)[] GetOrCreateEnumMembers(Type enumType)
    {
        return _enumMembersCache.GetOrAdd(enumType, t =>
            Enum.GetNames(t)
                .Select(n => (Name: n, Value: ToUInt64(Enum.Parse(t, n))))
                .Where(m => m.Value != 0)
                .OrderByDescending(m => m.Value)
                .ToArray());
    }

    internal static object? ResolveEnumValue(
        object? value, FrozenSet<string> dstNames, Type dstEnumType, bool dstIsNullable, string propertyName)
    {
        if (value == null)
        {
            if (!dstIsNullable)
                throw new DeltaMapperException(MappingMessage.NullIntoNonNullableEnum(propertyName, dstEnumType.Name));
            return null;
        }

        return TryResolveEnumValue(value, dstNames, dstEnumType, out var resolved, out _)
            ? resolved
            : throw new DeltaMapperException(MappingMessage.NoMatchingEnumName(propertyName, value.GetType().Name, dstEnumType.Name));
    }

    /// <summary>Resolves a non-null enum value to the destination by name; false when a name has no match.</summary>
    /// <param name="value">The source enum value.</param>
    /// <param name="dstNames">The destination enum's names.</param>
    /// <param name="dstEnumType">The destination enum type.</param>
    /// <param name="resolved">The destination value when found, else null.</param>
    /// <param name="name">The name Map matches the value by: its member name, or its composite or numeric text.</param>
    internal static bool TryResolveEnumValue(
        object value, FrozenSet<string> dstNames, Type dstEnumType, out object? resolved, out string name)
    {
        var srcEnumType = value.GetType();
        var memberName = Enum.GetName(srcEnumType, value);
        if (memberName != null)
        {
            name = memberName;
            if (dstNames.Contains(memberName))
            {
                resolved = Enum.Parse(dstEnumType, memberName);
                return true;
            }

            return TryDecomposeFlags(value, srcEnumType, dstNames, dstEnumType, out resolved);
        }

        name = ((Enum)value).ToString();
        if (string.IsNullOrWhiteSpace(name) || long.TryParse(name, out _) || !AllPartsNamed(name, dstNames))
            return NoMatch(out resolved);

        resolved = Enum.Parse(dstEnumType, name);
        return true;
    }

    /// <summary>The name of an enum value as text; a [Flags] value gives its names joined by a comma.</summary>
    /// <remarks>False for a value, or a part of one, that has no name.</remarks>
    internal static bool TryFormatName(object value, out object? result)
    {
        var text = ((Enum)value).ToString();
        var named = AllPartsNamed(text, GetOrCreateEnumNameMap(value.GetType()));
        result = named ? text : null;
        return named;
    }

    /// <summary>The conversion of text to an enum value by name: exact case first, then ignoring case.</summary>
    /// <remarks>A comma list is read only for a [Flags] enum; the text of a number is no name.</remarks>
    internal static ConversionAttempt NameParser(Type enumType)
    {
        var exact = new Dictionary<string, ulong>(StringComparer.Ordinal);
        var ignoringCase = new Dictionary<string, ulong>(StringComparer.OrdinalIgnoreCase);
        foreach (var name in Enum.GetNames(enumType))
        {
            var bits = ToUInt64(Enum.Parse(enumType, name));
            exact[name] = bits;
            ignoringCase.TryAdd(name, bits);
        }

        var readsLists = enumType.IsDefined(typeof(FlagsAttribute), false);
        return (object text, out object? result) =>
        {
            ulong combined = 0;
            var parts = readsLists ? ((string)text).Split(',') : [(string)text];
            foreach (var part in parts)
            {
                var name = part.Trim();
                if (!exact.TryGetValue(name, out var bits) && !ignoringCase.TryGetValue(name, out bits))
                {
                    result = null;
                    return false;
                }

                combined |= bits;
            }

            result = Enum.ToObject(enumType, combined);
            return true;
        };
    }

    /// <summary>True when each source name exists in the destination with the same number.</summary>
    internal static bool KeepsNumbers(Type srcEnumType, Type dstEnumType)
    {
        var numbers = Enum.GetNames(dstEnumType).ToDictionary(name => name, name => NumberOf(dstEnumType, name));
        return Enum.GetNames(srcEnumType).All(name => numbers.TryGetValue(name, out var number) && number == NumberOf(srcEnumType, name));
    }

    /// <summary>True when either enum is a <c>[Flags]</c> one, which a query converts by number.</summary>
    internal static bool EitherIsFlags(Type srcEnumType, Type dstEnumType)
        => srcEnumType.IsDefined(typeof(FlagsAttribute), false) || dstEnumType.IsDefined(typeof(FlagsAttribute), false);

    private static decimal NumberOf(Type enumType, string name) => System.Convert.ToDecimal(Enum.Parse(enumType, name));

    private static bool AllPartsNamed(string composite, FrozenSet<string> dstNames)
    {
        foreach (var part in composite.Split(',', StringSplitOptions.TrimEntries))
        {
            if (!dstNames.Contains(part))
                return false;
        }

        return true;
    }

    private static bool NoMatch(out object? resolved)
    {
        resolved = null;
        return false;
    }

    private static bool TryDecomposeFlags(
        object value, Type srcEnumType, FrozenSet<string> dstNames, Type dstEnumType, out object? resolved)
    {
        if (!srcEnumType.IsDefined(typeof(FlagsAttribute), false))
            return NoMatch(out resolved);

        var remaining = ToUInt64(value);
        List<string> parts = [];

        foreach (var (name, memberValue) in GetOrCreateEnumMembers(srcEnumType))
        {
            if ((remaining & memberValue) != memberValue) continue;
            if (!dstNames.Contains(name)) continue;
            parts.Add(name);
            remaining &= ~memberValue;
        }

        if (remaining != 0 || parts.Count == 0)
            return NoMatch(out resolved);

        resolved = Enum.Parse(dstEnumType, string.Join(", ", parts));
        return true;
    }

    private static ulong ToUInt64(object enumValue)
    {
        var underlyingType = Enum.GetUnderlyingType(enumValue.GetType());
        return Type.GetTypeCode(underlyingType) switch
        {
            TypeCode.SByte => unchecked((ulong)System.Convert.ToSByte(enumValue)),
            TypeCode.Int16 => unchecked((ulong)System.Convert.ToInt16(enumValue)),
            TypeCode.Int32 => unchecked((ulong)System.Convert.ToInt32(enumValue)),
            TypeCode.Int64 => unchecked((ulong)System.Convert.ToInt64(enumValue)),
            TypeCode.Byte => System.Convert.ToByte(enumValue),
            TypeCode.UInt16 => System.Convert.ToUInt16(enumValue),
            TypeCode.UInt32 => System.Convert.ToUInt32(enumValue),
            TypeCode.UInt64 => System.Convert.ToUInt64(enumValue),
            _ => unchecked((ulong)System.Convert.ToInt64(enumValue)),
        };
    }
}
