using DeltaMapper.Runtime;
using static DeltaMapper.Planning.TypeInspection;

namespace DeltaMapper.Planning;

/// <summary>The conversions ConvertSimpleTypes adds: which pairs convert, how, and which a query can run.</summary>
/// <remarks>The one owner of the table; every planner, validator and projection asks it.</remarks>
internal static class SimpleConversions
{
    private static readonly HashSet<Type> Integral =
        [typeof(sbyte), typeof(byte), typeof(short), typeof(ushort), typeof(int), typeof(uint), typeof(long), typeof(ulong)];

    private static readonly HashSet<Type> Floating = [typeof(float), typeof(double)];

    private static readonly HashSet<Type> NonNumberWithText =
        [typeof(bool), typeof(char), typeof(Guid), typeof(DateTime), typeof(DateTimeOffset), typeof(DateOnly), typeof(TimeOnly), typeof(TimeSpan)];

    /// <summary>True when the table converts the pair; a nullable on either side counts as its value type.</summary>
    internal static bool Handles(Type source, Type destination)
        => RowOf(UnderlyingOrSame(source), UnderlyingOrSame(destination)) is not null;

    /// <summary>True when a query can run the pair: an enum into text as a CASE over its names.</summary>
    /// <remarks>A [Flags] enum is left out: its combined values have no name a CASE could list.</remarks>
    internal static bool RunsInQuery(Type source, Type destination)
        => UnderlyingOrSame(source) is { IsEnum: true } from
           && !from.IsDefined(typeof(FlagsAttribute), false)
           && UnderlyingOrSame(destination) == typeof(string);

    /// <summary>The conversion of a value that is not null; it throws a <see cref="DeltaMapperException"/>.</summary>
    /// <remarks>The message names the member and the type, never the value.</remarks>
    /// <exception cref="ArgumentException">The table does not convert the pair.</exception>
    internal static Func<object, object> Build(Type source, Type destination, string member)
        => (RowOf(UnderlyingOrSame(source), UnderlyingOrSame(destination))
            ?? throw new ArgumentException("The table does not convert this pair.", nameof(source)))(member);

    /// <summary>The table row of a pair: a member name in, the conversion out; null for no row.</summary>
    private static Func<string, Func<object, object>>? RowOf(Type from, Type to)
        => from == to
            ? null
            : (from, to) switch
            {
                _ when from.IsEnum && to == typeof(string)
                    => Throwing(EnumConversion.TryFormatName, member => MappingMessage.NoNameForValue(member, from.Name)),
                _ when from.IsEnum && Integral.Contains(to)
                    => Throwing(NumberConversions.ToIntegral(to), member => MappingMessage.ValueDoesNotFit(member, to.Name)),
                _ when to.IsEnum && from == typeof(string)
                    => Throwing(EnumConversion.NameParser(to), member => MappingMessage.TextNotValid(member, to.Name)),
                _ when to.IsEnum && Integral.Contains(from)
                    => Throwing(NumberConversions.ToEnum(to), member => MappingMessage.ValueDoesNotFit(member, to.Name)),
                _ when Integral.Contains(from) && Integral.Contains(to)
                    => Throwing(NumberConversions.ToIntegral(to), member => MappingMessage.ValueDoesNotFit(member, to.Name)),
                _ when IsNumber(from) && Floating.Contains(to)
                    => Throwing(NumberConversions.ToFloating(to), member => MappingMessage.ValueDoesNotFit(member, to.Name)),
                _ when Floating.Contains(from) && to == typeof(decimal)
                    => Throwing(NumberConversions.ToDecimal(), member => MappingMessage.ValueDoesNotFit(member, to.Name)),
                _ when to == typeof(string) && HasText(from)
                    => _ => TextConversions.Format,
                _ when from == typeof(string) && HasText(to)
                    => Throwing(TextConversions.Parse(to), member => MappingMessage.TextNotValid(member, to.Name)),
                _ => null,
            };

    /// <summary>A row that throws a <see cref="DeltaMapperException"/> for a value that does not fit.</summary>
    private static Func<string, Func<object, object>> Throwing(ConversionAttempt attempt, Func<string, string> failureOf)
        => member =>
        {
            var failure = failureOf(member);
            return value => attempt(value, out var result) ? result! : throw new DeltaMapperException(failure);
        };

    private static bool IsNumber(Type type) => Integral.Contains(type) || Floating.Contains(type) || type == typeof(decimal);

    private static bool HasText(Type type) => IsNumber(type) || NonNumberWithText.Contains(type);
}
