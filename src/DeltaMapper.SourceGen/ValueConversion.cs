using System;
using System.Collections.Generic;
using Microsoft.CodeAnalysis;

namespace DeltaMapper.SourceGen
{
    /// <summary>The value-type conversions the generator applies, the ones the runtime's member plan makes.</summary>
    /// <remarks>Mirrors <c>TypeInspection.IsNumericWidening</c> and the nullable rules of the runtime.</remarks>
    internal static class ValueConversion
    {
        private static readonly double MaxDecimalMagnitude = (double)decimal.MaxValue;

        /// <summary>The numeric widening pairs of the runtime: the ones that lose no value or precision.</summary>
        private static readonly IReadOnlyDictionary<SpecialType, SpecialType[]> WideningTargets =
            new Dictionary<SpecialType, SpecialType[]>
            {
                [SpecialType.System_Byte] = new[]
                {
                    SpecialType.System_Int16, SpecialType.System_UInt16, SpecialType.System_Int32,
                    SpecialType.System_UInt32, SpecialType.System_Int64, SpecialType.System_UInt64,
                    SpecialType.System_Single, SpecialType.System_Double, SpecialType.System_Decimal,
                },
                [SpecialType.System_SByte] = new[]
                {
                    SpecialType.System_Int16, SpecialType.System_Int32, SpecialType.System_Int64,
                    SpecialType.System_Single, SpecialType.System_Double, SpecialType.System_Decimal,
                },
                [SpecialType.System_Int16] = new[]
                {
                    SpecialType.System_Int32, SpecialType.System_Int64, SpecialType.System_Single,
                    SpecialType.System_Double, SpecialType.System_Decimal,
                },
                [SpecialType.System_UInt16] = new[]
                {
                    SpecialType.System_Int32, SpecialType.System_UInt32, SpecialType.System_Int64,
                    SpecialType.System_UInt64, SpecialType.System_Single, SpecialType.System_Double,
                    SpecialType.System_Decimal,
                },
                [SpecialType.System_Int32] = new[]
                {
                    SpecialType.System_Int64, SpecialType.System_Double, SpecialType.System_Decimal,
                },
                [SpecialType.System_UInt32] = new[]
                {
                    SpecialType.System_Int64, SpecialType.System_UInt64, SpecialType.System_Double,
                    SpecialType.System_Decimal,
                },
                [SpecialType.System_Int64] = new[] { SpecialType.System_Decimal },
                [SpecialType.System_UInt64] = new[] { SpecialType.System_Decimal },
                [SpecialType.System_Single] = new[] { SpecialType.System_Double },
            };

        /// <summary>True for <c>Nullable&lt;T&gt;</c>.</summary>
        public static bool IsNullable(ITypeSymbol type)
            => type is INamedTypeSymbol named && named.OriginalDefinition.SpecialType == SpecialType.System_Nullable_T;

        /// <summary>True when two different enum types are the value types of the two members.</summary>
        /// <remarks>Nullability is ignored; runtime Map converts such a pair by name or by number.</remarks>
        public static bool IsEnumPair(ITypeSymbol source, ITypeSymbol destination)
        {
            var sourceValue = Unwrap(source);
            var destinationValue = Unwrap(destination);
            return sourceValue.TypeKind == TypeKind.Enum
                && destinationValue.TypeKind == TypeKind.Enum
                && !SymbolEqualityComparer.Default.Equals(sourceValue, destinationValue);
        }

        /// <summary>True when a <paramref name="source"/> member feeds a <paramref name="destination"/> one.</summary>
        public static bool IsAssignable(ITypeSymbol source, ITypeSymbol destination)
            => SymbolEqualityComparer.Default.Equals(source, destination) || IsConvertible(source, destination);

        /// <summary>True when the value of <paramref name="source"/> is the destination one or widens to it.</summary>
        /// <remarks>Nullability is ignored on both sides: <c>int?</c> into <c>long</c> holds.</remarks>
        public static bool IsSameOrWidenedValue(ITypeSymbol source, ITypeSymbol destination)
        {
            var sourceValue = Unwrap(source);
            var destinationValue = Unwrap(destination);
            return SymbolEqualityComparer.Default.Equals(sourceValue, destinationValue)
                || IsWidened(sourceValue.SpecialType, destinationValue.SpecialType);
        }

        /// <summary>True when the constant's own type is the destination's value type or widens to it.</summary>
        /// <remarks>The constant of an attribute argument is a CLR value: <c>int</c> is <c>System_Int32</c>.</remarks>
        public static bool IsSameOrWidenedConstant(object value, ITypeSymbol destination)
        {
            var destinationValue = Unwrap(destination);
            var constantName = value.GetType().Name;
            return constantName == destinationValue.MetadataName
                || (System.Enum.TryParse("System_" + constantName, out SpecialType constant)
                    && IsWidened(constant, destinationValue.SpecialType));
        }

        /// <summary>True when C# converts the constant to the destination's value type without a cast.</summary>
        /// <remarks>Widening pairs, an in-range integral constant, an integral one into a float, a char one.</remarks>
        public static bool IsImplicitConstant(object value, ITypeSymbol destination)
        {
            var destinationValue = Unwrap(destination);
            return IsSameOrWidenedConstant(value, destinationValue)
                || IsInRangeIntegralConstant(value, destinationValue.SpecialType)
                || (IsIntegral(value) && IsFloatingPoint(destinationValue.SpecialType))
                || (value is char && IsCharConversionTarget(destinationValue.SpecialType));
        }

        /// <summary>True when a cast of the constant to the enum compiles: a number or char within its range.</summary>
        /// <remarks>A fraction is cut off first, as the cast does.</remarks>
        public static bool IsEnumConstant(object value, ITypeSymbol enumType)
            => enumType is INamedTypeSymbol { EnumUnderlyingType: { } underlying }
                && TryGetWholeNumber(value, out var number)
                && IsInRange(number, underlying.SpecialType);

        /// <summary>The expression that reads <paramref name="sourceAccess"/> as the destination type.</summary>
        /// <remarks>A null nullable source read into a non-nullable destination gives its default value.</remarks>
        public static string Read(string sourceAccess, ITypeSymbol source, ITypeSymbol destination)
            => IsNullable(source) && !IsNullable(destination)
                ? sourceAccess + ".GetValueOrDefault()"
                : sourceAccess;

        private static bool IsConvertible(ITypeSymbol source, ITypeSymbol destination)
            => IsSameOrWidenedValue(source, destination) && Unwrap(source).IsValueType
                && !IsNullEnumIntoNonNullableEnum(source, destination);

        // The runtime throws on a null enum into a non-nullable enum.
        private static bool IsNullEnumIntoNonNullableEnum(ITypeSymbol source, ITypeSymbol destination)
            => IsNullable(source) && !IsNullable(destination) && Unwrap(source).TypeKind == TypeKind.Enum;

        // C# converts an int constant to a smaller or unsigned integral type, and a long one to ulong, within range.
        private static bool IsInRangeIntegralConstant(object value, SpecialType destination)
        {
            if (value is int intValue)
                return IsInRange(intValue, destination);

            return value is long longValue && destination == SpecialType.System_UInt64 && IsInRange(longValue, destination);
        }

        private static bool IsInRange(decimal number, SpecialType integral)
        {
            switch (integral)
            {
                case SpecialType.System_SByte: return number >= sbyte.MinValue && number <= sbyte.MaxValue;
                case SpecialType.System_Byte: return number >= byte.MinValue && number <= byte.MaxValue;
                case SpecialType.System_Int16: return number >= short.MinValue && number <= short.MaxValue;
                case SpecialType.System_UInt16: return number >= ushort.MinValue && number <= ushort.MaxValue;
                case SpecialType.System_Int32: return number >= int.MinValue && number <= int.MaxValue;
                case SpecialType.System_UInt32: return number >= uint.MinValue && number <= uint.MaxValue;
                case SpecialType.System_Int64: return number >= long.MinValue && number <= long.MaxValue;
                case SpecialType.System_UInt64: return number >= ulong.MinValue && number <= ulong.MaxValue;
                default: return false;
            }
        }

        // A number or char constant as the whole number a cast to an integral type keeps; false for NaN and infinity.
        private static bool TryGetWholeNumber(object value, out decimal number)
        {
            number = 0;
            switch (value)
            {
                case char character:
                    number = character;
                    return true;
                case float _:
                case double _:
                    var real = Convert.ToDouble(value);
                    if (double.IsNaN(real) || double.IsInfinity(real) || Math.Abs(real) >= MaxDecimalMagnitude)
                        return false;
                    number = (decimal)Math.Truncate(real);
                    return true;
                case string _:
                case bool _:
                    return false;
                case IConvertible convertible:
                    number = convertible.ToDecimal(null);
                    return true;
                default:
                    return false;
            }
        }

        private static bool IsIntegral(object value)
            => value is int || value is uint || value is long || value is ulong;

        // C# converts a char constant implicitly to these types.
        private static bool IsCharConversionTarget(SpecialType type)
        {
            switch (type)
            {
                case SpecialType.System_UInt16:
                case SpecialType.System_Int32:
                case SpecialType.System_UInt32:
                case SpecialType.System_Int64:
                case SpecialType.System_UInt64:
                case SpecialType.System_Single:
                case SpecialType.System_Double:
                case SpecialType.System_Decimal:
                    return true;
                default:
                    return false;
            }
        }

        private static bool IsFloatingPoint(SpecialType type)
            => type == SpecialType.System_Single || type == SpecialType.System_Double;

        private static bool IsWidened(SpecialType source, SpecialType destination)
            => WideningTargets.TryGetValue(source, out var targets)
                && System.Array.IndexOf(targets, destination) >= 0;

        /// <summary>The element pair to map; a Nullable destination element and its Nullable source unwrap.</summary>
        public static (ITypeSymbol Source, ITypeSymbol Destination) ElementMapPair(ITypeSymbol source, ITypeSymbol destination)
            => IsNullable(destination) ? (Unwrap(source), Unwrap(destination)) : (source, destination);

        /// <summary>The type inside <c>Nullable&lt;T&gt;</c>, or the type itself.</summary>
        public static ITypeSymbol Unwrap(ITypeSymbol type)
            => IsNullable(type) ? ((INamedTypeSymbol)type).TypeArguments[0] : type;
    }
}
