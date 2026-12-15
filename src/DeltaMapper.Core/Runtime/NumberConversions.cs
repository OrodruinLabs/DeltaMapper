using System.Globalization;
using System.Numerics;

namespace DeltaMapper.Runtime;

/// <summary>Tries to convert a value that is not null; false when the value does not fit the destination.</summary>
internal delegate bool ConversionAttempt(object value, out object? result);

/// <summary>Conversions between the integral types, the enums by number, and the floating and decimal types.</summary>
internal static class NumberConversions
{
    /// <summary>2 to the power 96, the first magnitude a decimal cannot hold.</summary>
    private const double DecimalLimit = 79228162514264337593543950336d;

    /// <summary>The conversion into an integral type from any integral type or enum, checked for range.</summary>
    internal static ConversionAttempt ToIntegral(Type destination)
        => Type.GetTypeCode(destination) switch
        {
            TypeCode.SByte => Checked<sbyte>(),
            TypeCode.Byte => Checked<byte>(),
            TypeCode.Int16 => Checked<short>(),
            TypeCode.UInt16 => Checked<ushort>(),
            TypeCode.Int32 => Checked<int>(),
            TypeCode.UInt32 => Checked<uint>(),
            TypeCode.Int64 => Checked<long>(),
            _ => Checked<ulong>(),
        };

    /// <summary>The conversion into an enum from any integral type, by number, checked for range.</summary>
    internal static ConversionAttempt ToEnum(Type destination)
    {
        var toUnderlying = ToIntegral(Enum.GetUnderlyingType(destination));
        return (object value, out object? result) =>
        {
            var fits = toUnderlying(value, out var number);
            result = fits ? Enum.ToObject(destination, number!) : null;
            return fits;
        };
    }

    /// <summary>The conversion into a <see cref="float"/> or <see cref="double"/>: the nearest value.</summary>
    internal static ConversionAttempt ToFloating(Type destination)
        => destination == typeof(float) ? ToSingle : ToDouble;

    /// <summary>The conversion into a <see cref="decimal"/> from a floating point number.</summary>
    internal static ConversionAttempt ToDecimal() => ToDecimalValue;

    private static bool ToSingle(object value, out object? result)
    {
        if (value is not double wide)
        {
            result = NearestFloating<float>(value);
            return true;
        }

        var narrowed = (float)wide;
        var overflowed = float.IsInfinity(narrowed) && double.IsFinite(wide);
        result = overflowed ? null : narrowed;
        return !overflowed;
    }

    private static bool ToDouble(object value, out object? result)
    {
        result = NearestFloating<double>(value);
        return true;
    }

    /// <summary>The nearest value of a decimal or an integral number, read from its invariant text.</summary>
    /// <remarks>The text reads back the same on every runtime, which no cast of these types does.</remarks>
    private static T NearestFloating<T>(object value) where T : IFloatingPointIeee754<T>
        => T.Parse(value is decimal number ? number.ToString(CultureInfo.InvariantCulture) : ToInt128(value).ToString(CultureInfo.InvariantCulture),
            NumberStyles.Float, CultureInfo.InvariantCulture);

    private static bool ToDecimalValue(object value, out object? result)
        => value is float single ? ToDecimal(single, out result) : ToDecimal((double)value, out result);

    /// <summary>A whole number keeps its value; a fraction takes the shortest text that reads back as itself.</summary>
    private static bool ToDecimal<T>(T number, out object? result) where T : IFloatingPointIeee754<T>
    {
        result = null;
        if (T.IsInteger(number))
        {
            if (T.Abs(number) >= T.CreateChecked(DecimalLimit))
                return false;

            result = (decimal)Int128.CreateChecked(number);
            return true;
        }

        var parsed = decimal.TryParse(number.ToString("R", CultureInfo.InvariantCulture), NumberStyles.Float, CultureInfo.InvariantCulture, out var fraction);
        result = parsed ? fraction : null;
        return parsed;
    }

    private static ConversionAttempt Checked<T>() where T : IBinaryInteger<T>, IMinMaxValue<T>
    {
        var min = Int128.CreateChecked(T.MinValue);
        var max = Int128.CreateChecked(T.MaxValue);
        return (object value, out object? result) =>
        {
            var number = ToInt128(value);
            var fits = number >= min && number <= max;
            result = fits ? T.CreateChecked(number) : null;
            return fits;
        };
    }

    /// <summary>The number of an integral value or an enum value; every such number fits an Int128.</summary>
    private static Int128 ToInt128(object value)
        => (value is Enum member ? Convert.ChangeType(member, Enum.GetUnderlyingType(member.GetType())) : value) switch
        {
            sbyte number => number,
            byte number => number,
            short number => number,
            ushort number => number,
            int number => number,
            uint number => number,
            long number => number,
            ulong number => number,
            _ => throw new ArgumentException("The value is not an integral number.", nameof(value)),
        };
}
