using System.Globalization;
using System.Reflection;
using System.Runtime.ExceptionServices;
using System.Text.RegularExpressions;
using DeltaMapper.Configuration;
using FluentAssertions;
using Xunit;
using static DeltaMapper.UnitTests.TestMappers;

namespace DeltaMapper.UnitTests;

/// <summary>Each row of the ConvertSimpleTypes table, at its limits, under two cultures.</summary>
public class SimpleConversionTableTests
{
    public enum Level { Low, High }

    public enum Wide : long { Huge = 5_000_000_000 }

    public enum Small : byte { A = 1, B = 255 }

    public enum Signed : sbyte { Minus = -1 }

    public enum Casing { Lower = 1, LOWER = 2 }

    [Flags]
    public enum Perm { None = 0, Read = 1, Write = 2 }

    public class Holder<T> { public T? Value { get; set; } }

    private static readonly string[] Cultures = ["en-US", "de-DE"];

    private static readonly Guid SomeGuid = new("3f2504e0-4f89-11d3-9a0c-0305e82c3301");

    private static readonly Regex NamesNoData = new(@"^Cannot map a value of member 'Value'\. [A-Za-z ]+ '[A-Za-z0-9]+'\.$");

    public static TheoryData<Type, object?, Type, object?> Conversions() => new()
    {
        // enum to string
        { typeof(Level), Level.High, typeof(string), "High" },
        { typeof(Level?), Level.Low, typeof(string), "Low" },
        { typeof(Perm), Perm.Read | Perm.Write, typeof(string), "Read, Write" },
        { typeof(Perm), Perm.None, typeof(string), "None" },
        // string to enum: exact case first, then ignoring case; lists only for flags
        { typeof(string), "High", typeof(Level), Level.High },
        { typeof(string), "high", typeof(Level), Level.High },
        { typeof(string), "LOWER", typeof(Casing), Casing.LOWER },
        { typeof(string), "Lower", typeof(Casing), Casing.Lower },
        { typeof(string), "lower", typeof(Casing), Casing.Lower },
        { typeof(string), "Read, Write", typeof(Perm), Perm.Read | Perm.Write },
        { typeof(string), "read,WRITE", typeof(Perm), Perm.Read | Perm.Write },
        { typeof(string), "High", typeof(Level?), Level.High },
        // enum to integral and back, by number
        { typeof(Level), Level.High, typeof(byte), (byte)1 },
        { typeof(Wide), Wide.Huge, typeof(long), 5_000_000_000L },
        { typeof(Small), Small.B, typeof(int), 255 },
        { typeof(Signed), Signed.Minus, typeof(short), (short)-1 },
        { typeof(int), 1, typeof(Level), Level.High },
        { typeof(int), 99, typeof(Level), (Level)99 },
        { typeof(int), 255, typeof(Small), Small.B },
        { typeof(int), -1, typeof(Signed), Signed.Minus },
        { typeof(long), 5_000_000_000L, typeof(Wide), Wide.Huge },
        // integral to another integral, at both limits
        { typeof(int), 255, typeof(byte), (byte)255 },
        { typeof(int), 0, typeof(byte), (byte)0 },
        { typeof(int), -128, typeof(sbyte), (sbyte)-128 },
        { typeof(long), 127L, typeof(sbyte), (sbyte)127 },
        { typeof(int), 65535, typeof(ushort), (ushort)65535 },
        { typeof(long), long.MaxValue, typeof(ulong), (ulong)long.MaxValue },
        { typeof(ulong), (ulong)long.MaxValue, typeof(long), long.MaxValue },
        { typeof(long), int.MinValue, typeof(int), int.MinValue },
        { typeof(int?), 7, typeof(short), (short)7 },
        // any number to float and double: the nearest value
        { typeof(long), long.MaxValue, typeof(double), 9.223372036854775807E18 },
        { typeof(ulong), ulong.MaxValue, typeof(float), 1.8446744E+19f },
        { typeof(int), 16777217, typeof(float), 16777216f },
        { typeof(decimal), 1.5m, typeof(double), 1.5d },
        { typeof(decimal), 1.5m, typeof(float), 1.5f },
        { typeof(double), 0.1d, typeof(float), 0.1f },
        { typeof(double), double.PositiveInfinity, typeof(float), float.PositiveInfinity },
        { typeof(decimal), 7068.167319785547045364202040m, typeof(double), 7068.167319785547d },
        { typeof(decimal), 1.0000000596046448m, typeof(float), 1.0000001f },
        { typeof(long), 18014399583223809L, typeof(float), 1.80144E+16f },
        // float and double to decimal: a whole number keeps its value, a fraction its shortest text
        { typeof(double), 9007199254740991d, typeof(decimal), 9007199254740991m },
        { typeof(double), 1152921504606846976d, typeof(decimal), 1152921504606846976m },
        { typeof(double), 1e28d, typeof(decimal), 9999999999999999583119736832m },
        { typeof(float), 16777216f, typeof(decimal), 16777216m },
        { typeof(float), 1234567.9f, typeof(decimal), 1234567.9m },
        { typeof(float), 0.1f, typeof(decimal), 0.1m },
        { typeof(double), 1.5d, typeof(decimal), 1.5m },
        { typeof(float), 1.5f, typeof(decimal), 1.5m },
        { typeof(double), 0.1d, typeof(decimal), 0.1m },
        // anything to string, in the invariant culture
        { typeof(int), 42, typeof(string), "42" },
        { typeof(double), -1234567.5d, typeof(string), "-1234567.5" },
        { typeof(decimal), 1.50m, typeof(string), "1.50" },
        { typeof(float), 1.5f, typeof(string), "1.5" },
        { typeof(double), double.NaN, typeof(string), "NaN" },
        { typeof(bool), true, typeof(string), "True" },
        { typeof(char), 'x', typeof(string), "x" },
        { typeof(Guid), SomeGuid, typeof(string), "3f2504e0-4f89-11d3-9a0c-0305e82c3301" },
        { typeof(DateTime), new DateTime(2024, 5, 1, 10, 30, 0, DateTimeKind.Utc), typeof(string), "2024-05-01T10:30:00.0000000Z" },
        { typeof(DateTimeOffset), new DateTimeOffset(2024, 5, 1, 10, 30, 0, TimeSpan.FromHours(2)), typeof(string), "2024-05-01T10:30:00.0000000+02:00" },
        { typeof(DateOnly), new DateOnly(2024, 5, 1), typeof(string), "2024-05-01" },
        { typeof(TimeOnly), new TimeOnly(10, 30), typeof(string), "10:30:00.0000000" },
        { typeof(TimeSpan), new TimeSpan(1, 2, 3, 4), typeof(string), "1.02:03:04" },
        // string to the same types, in the invariant culture
        { typeof(string), "42", typeof(int), 42 },
        { typeof(string), "-42", typeof(short), (short)-42 },
        { typeof(string), "1e3", typeof(double), 1000d },
        { typeof(string), "1.5", typeof(decimal), 1.5m },
        { typeof(string), "1.5", typeof(float), 1.5f },
        { typeof(string), "NaN", typeof(double), double.NaN },
        { typeof(string), "42", typeof(int?), 42 },
        { typeof(string), "true", typeof(bool), true },
        { typeof(string), "x", typeof(char), 'x' },
        { typeof(string), "3f2504e0-4f89-11d3-9a0c-0305e82c3301", typeof(Guid), SomeGuid },
        { typeof(string), "2024-05-01", typeof(DateTime), new DateTime(2024, 5, 1, 0, 0, 0, DateTimeKind.Utc) },
        { typeof(string), "2024-05-01T10:30:00Z", typeof(DateTime), new DateTime(2024, 5, 1, 10, 30, 0, DateTimeKind.Utc) },
        { typeof(string), "2024-05-01T10:30:00+02:00", typeof(DateTime), new DateTime(2024, 5, 1, 8, 30, 0, DateTimeKind.Utc) },
        { typeof(string), "2024-05-01T10:30:00.5", typeof(DateTime), new DateTime(2024, 5, 1, 10, 30, 0, 500, DateTimeKind.Utc) },
        { typeof(string), "2024-05-01T10:30:00", typeof(DateTimeOffset), new DateTimeOffset(2024, 5, 1, 10, 30, 0, TimeSpan.Zero) },
        { typeof(string), "2024-05-01T10:30:00+02:00", typeof(DateTimeOffset), new DateTimeOffset(2024, 5, 1, 10, 30, 0, TimeSpan.FromHours(2)) },
        { typeof(string), "2024-05-01", typeof(DateOnly), new DateOnly(2024, 5, 1) },
        { typeof(string), "10:30", typeof(TimeOnly), new TimeOnly(10, 30) },
        { typeof(string), "10:30:15.5", typeof(TimeOnly), new TimeOnly(10, 30, 15, 500) },
        { typeof(string), "1.02:03:04", typeof(TimeSpan), new TimeSpan(1, 2, 3, 4) },
        { typeof(string), "0001-01-01T02:00:00+02:00", typeof(DateTime), DateTime.MinValue },
        { typeof(string), "9999-12-31T23:59:59.9999999Z", typeof(DateTime), DateTime.SpecifyKind(DateTime.MaxValue, DateTimeKind.Utc) },
    };

    public static TheoryData<Type, object?, Type> Failures() => new()
    {
        // string to a number: text that is not one, a thousands separator, a fraction, no text, overflow
        { typeof(string), "abc", typeof(int) },
        { typeof(string), "1,5", typeof(int) },
        { typeof(string), "1,5", typeof(double) },
        { typeof(string), "1.5", typeof(int) },
        { typeof(string), "-1.5", typeof(int?) },
        { typeof(string), "", typeof(int) },
        { typeof(string), "", typeof(int?) },
        { typeof(string), "256", typeof(byte) },
        { typeof(string), "-1", typeof(byte) },
        { typeof(string), "1e999", typeof(float) },
        { typeof(string), "1e999", typeof(double) },
        { typeof(string), "1e999", typeof(decimal) },
        // string to the other types
        { typeof(string), "yes", typeof(bool) },
        { typeof(string), "xy", typeof(char) },
        { typeof(string), "not-a-guid", typeof(Guid) },
        { typeof(string), "05/01/2024", typeof(DateTime) },
        { typeof(string), "May 1 2024", typeof(DateTimeOffset) },
        { typeof(string), "2024-5-1", typeof(DateOnly) },
        { typeof(string), "25:00", typeof(TimeOnly) },
        { typeof(string), "1:2:3:4:5", typeof(TimeSpan) },
        { typeof(string), "5", typeof(TimeSpan) },
        // hour 24 is no time on any framework, and an offset past the first or last instant is no date
        { typeof(string), "2024-05-01T24:00:00", typeof(DateTime) },
        { typeof(string), "2024-05-01T24:00:00", typeof(DateTimeOffset) },
        { typeof(string), "24:00", typeof(TimeOnly) },
        { typeof(string), "0001-01-01T00:00:00+02:00", typeof(DateTime) },
        { typeof(string), "0001-01-01T00:00:00+02:00", typeof(DateTimeOffset) },
        // string to an enum: digits, a list for a non-flags enum, an unknown name, a list with an unknown name
        { typeof(string), "1", typeof(Level) },
        { typeof(string), "Low, High", typeof(Level) },
        { typeof(string), "Nope", typeof(Level) },
        { typeof(string), "", typeof(Level) },
        { typeof(string), "Read, Nope", typeof(Perm) },
        // enum to string: a value with no name
        { typeof(Level), (Level)99, typeof(string) },
        { typeof(Perm), (Perm)8, typeof(string) },
        { typeof(Perm), Perm.Read | (Perm)8, typeof(string) },
        // integral out of range
        { typeof(int), 256, typeof(byte) },
        { typeof(int), -1, typeof(byte) },
        { typeof(int), -129, typeof(sbyte) },
        { typeof(long), long.MaxValue, typeof(int) },
        { typeof(ulong), ulong.MaxValue, typeof(long) },
        { typeof(Wide), Wide.Huge, typeof(int) },
        { typeof(int), 256, typeof(Small) },
        { typeof(int), -2, typeof(Small) },
        { typeof(long), 5_000_000_000L, typeof(Level) },
        // floating point out of range
        { typeof(double), double.MaxValue, typeof(float) },
        { typeof(double), 8e28d, typeof(decimal) },
        { typeof(double), double.NaN, typeof(decimal) },
        { typeof(float), float.PositiveInfinity, typeof(decimal) },
    };

    [Theory]
    [MemberData(nameof(Conversions))]
    public void Map_converts_the_pair_the_same_under_every_culture(Type source, object? value, Type destination, object? expected)
    {
        foreach (var culture in Cultures)
        {
            var result = WithCulture(culture, () => Convert(source, value, destination));

            result.Should().Be(expected, $"{source.Name} to {destination.Name} under {culture}");
        }
    }

    [Fact]
    public void Map_gives_a_date_time_in_UTC_from_text_with_or_without_an_offset()
    {
        var withOffset = (DateTime)Convert(typeof(string), "2024-05-01T10:30:00+02:00", typeof(DateTime))!;
        var withoutOffset = (DateTime)Convert(typeof(string), "2024-05-01T10:30:00", typeof(DateTime))!;

        withOffset.Kind.Should().Be(DateTimeKind.Utc);
        withoutOffset.Kind.Should().Be(DateTimeKind.Utc);
    }

    [Theory]
    [MemberData(nameof(Failures))]
    public void Map_throws_for_a_value_that_does_not_convert_and_the_message_holds_no_value(Type source, object? value, Type destination)
    {
        foreach (var culture in Cultures)
        {
            var act = () => WithCulture(culture, () => Convert(source, value, destination));

            var thrown = act.Should().Throw<DeltaMapperException>($"{source.Name} to {destination.Name}").Which;
            thrown.InnerException.Should().BeNull("a FormatException would carry the text");
            thrown.Message.Should().MatchRegex(NamesNoData);
            if (System.Convert.ToString(value, CultureInfo.InvariantCulture) is { Length: >= 3 } text)
                thrown.Message.Should().NotContain(text);
        }
    }

    [Fact]
    public void Map_names_the_member_and_the_text_that_is_not_valid()
    {
        var act = () => Convert(typeof(string), "SECRET", typeof(int));

        act.Should().Throw<DeltaMapperException>()
            .WithMessage("Cannot map a value of member 'Value'. The text is not a valid 'Int32'.");
    }

    private static T WithCulture<T>(string name, Func<T> action)
    {
        var saved = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(name);
        try
        {
            return action();
        }
        finally
        {
            CultureInfo.CurrentCulture = saved;
        }
    }

    private static object? Convert(Type source, object? value, Type destination)
    {
        var run = typeof(SimpleConversionTableTests)
            .GetMethod(nameof(Run), BindingFlags.NonPublic | BindingFlags.Static)!
            .MakeGenericMethod(source, destination);
        try
        {
            return run.Invoke(null, [value]);
        }
        catch (TargetInvocationException thrown)
        {
            ExceptionDispatchInfo.Capture(thrown.InnerException!).Throw();
            throw;
        }
    }

    private static TDestination? Run<TSource, TDestination>(TSource? value)
    {
        var mapper = ConfigurationFor(maps => maps.Add<Holder<TSource>, Holder<TDestination>>(), cfg => cfg.ConvertSimpleTypes())
            .CreateMapper();
        return mapper.Map<Holder<TSource>, Holder<TDestination>>(new Holder<TSource> { Value = value }).Value;
    }
}
