using System.Globalization;
using System.Numerics;

namespace DeltaMapper.Runtime;

/// <summary>Conversions between text and the values that have an invariant text form; no culture applies.</summary>
internal static class TextConversions
{
    private const string DateFormat = "yyyy-MM-dd";
    private const string RoundTripFormat = "O";
    private const string TimeSpanFormat = "c";
    private const string GuidFormat = "D";
    private const string HourTwentyFour = "24";
    private const string HourTwentyFourOfDate = "T" + HourTwentyFour;
    private const char TimeSeparator = ':';
    private const NumberStyles IntegerText = NumberStyles.Integer;
    private const NumberStyles FloatingText = NumberStyles.Float;

    private static readonly string[] DateTimeFormats =
        [.. new[] { DateFormat, "yyyy-MM-ddTHH:mm", "yyyy-MM-ddTHH:mm:ss", "yyyy-MM-ddTHH:mm:ss.FFFFFFF" }.SelectMany(date => new[] { date, date + "K" })];

    private static readonly string[] TimeOnlyFormats = ["HH:mm", "HH:mm:ss", "HH:mm:ss.FFFFFFF"];

    /// <summary>The invariant text of a number, bool, char, Guid, date or time.</summary>
    internal static string Format(object value)
        => value switch
        {
            DateTime or DateTimeOffset or DateOnly or TimeOnly => ((IFormattable)value).ToString(RoundTripFormat, CultureInfo.InvariantCulture),
            TimeSpan span => span.ToString(TimeSpanFormat, CultureInfo.InvariantCulture),
            Guid guid => guid.ToString(GuidFormat, CultureInfo.InvariantCulture),
            IFormattable formattable => formattable.ToString(null, CultureInfo.InvariantCulture),
            _ => value.ToString()!,
        };

    /// <summary>The parse of invariant text into the destination type; false when the text is not valid.</summary>
    internal static ConversionAttempt Parse(Type destination)
    {
        var parse = ParserOf(destination);
        return (object value, out object? result) => parse((string)value, out result);
    }

    private delegate bool TextParser(string text, out object? result);

    private static TextParser ParserOf(Type destination)
        => Type.GetTypeCode(destination) switch
        {
            TypeCode.SByte => Number<sbyte>(IntegerText),
            TypeCode.Byte => Number<byte>(IntegerText),
            TypeCode.Int16 => Number<short>(IntegerText),
            TypeCode.UInt16 => Number<ushort>(IntegerText),
            TypeCode.Int32 => Number<int>(IntegerText),
            TypeCode.UInt32 => Number<uint>(IntegerText),
            TypeCode.Int64 => Number<long>(IntegerText),
            TypeCode.UInt64 => Number<ulong>(IntegerText),
            TypeCode.Single => FloatingPoint<float>(),
            TypeCode.Double => FloatingPoint<double>(),
            TypeCode.Decimal => Number<decimal>(FloatingText),
            TypeCode.Boolean => (string text, out object? result) => Wrap(bool.TryParse(text, out var parsed), parsed, out result),
            TypeCode.Char => (string text, out object? result) => Wrap(char.TryParse(text, out var parsed), parsed, out result),
            TypeCode.DateTime => (string text, out object? result) => Wrap(TryParseInstant(text, out var parsed), parsed.UtcDateTime, out result),
            _ => ParserOfStructure(destination),
        };

    private static TextParser ParserOfStructure(Type destination)
        => destination switch
        {
            _ when destination == typeof(Guid) => (string text, out object? result) => Wrap(Guid.TryParse(text, out var parsed), parsed, out result),
            _ when destination == typeof(DateTimeOffset) => (string text, out object? result) => Wrap(TryParseInstant(text, out var parsed), parsed, out result),
            _ when destination == typeof(DateOnly) => (string text, out object? result) => Wrap(
                DateOnly.TryParseExact(text, DateFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed), parsed, out result),
            _ when destination == typeof(TimeOnly) => (string text, out object? result) => Wrap(
                TryParseTimeOnly(text, out var parsed), parsed, out result),
            _ => (string text, out object? result) => Wrap(TryParseTimeSpan(text, out var parsed), parsed, out result),
        };

    /// <summary>An ISO 8601 instant; text without an offset is UTC, and hour 24 is no time.</summary>
    private static bool TryParseInstant(string text, out DateTimeOffset instant)
        => DateTimeOffset.TryParseExact(text, DateTimeFormats, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out instant)
           && !text.Contains(HourTwentyFourOfDate, StringComparison.Ordinal);

    private static bool TryParseTimeOnly(string text, out TimeOnly time)
        => TimeOnly.TryParseExact(text, TimeOnlyFormats, CultureInfo.InvariantCulture, DateTimeStyles.None, out time)
           && !text.StartsWith(HourTwentyFour, StringComparison.Ordinal);

    /// <summary>A duration in the "c" form; a bare number is no duration, as it would read as days.</summary>
    private static bool TryParseTimeSpan(string text, out TimeSpan span)
        => TimeSpan.TryParseExact(text, TimeSpanFormat, CultureInfo.InvariantCulture, out span)
           && text.Contains(TimeSeparator);

    private static TextParser Number<T>(NumberStyles styles) where T : INumber<T>
        => (string text, out object? result) => Wrap(T.TryParse(text, styles, CultureInfo.InvariantCulture, out var parsed), parsed, out result);

    /// <summary>A float or double; text that overflows is no value, but NaN and the infinities are.</summary>
    private static TextParser FloatingPoint<T>() where T : INumber<T>, IFloatingPointIeee754<T>
        => (string text, out object? result) =>
        {
            result = null;
            if (!T.TryParse(text, FloatingText, CultureInfo.InvariantCulture, out var number))
                return false;

            var overflowed = !T.IsFinite(number) && text.Any(char.IsAsciiDigit);
            result = overflowed ? null : number;
            return !overflowed;
        };

    private static bool Wrap<T>(bool parsed, T value, out object? result)
    {
        result = parsed ? value : null;
        return parsed;
    }
}
