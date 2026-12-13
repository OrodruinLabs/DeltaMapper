using System.Collections.Generic;
using Microsoft.CodeAnalysis;

namespace DeltaMapper.SourceGen
{
    /// <summary>The value-type conversions the generator applies, the ones the runtime's member plan makes.</summary>
    /// <remarks>Mirrors <c>TypeInspection.IsNumericWidening</c> and the nullable rules of the runtime.</remarks>
    internal static class ValueConversion
    {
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

        /// <summary>True when a <paramref name="source"/> member feeds a <paramref name="destination"/> one.</summary>
        public static bool IsAssignable(ITypeSymbol source, ITypeSymbol destination)
            => SymbolEqualityComparer.Default.Equals(source, destination) || IsConvertible(source, destination);

        /// <summary>The expression that reads <paramref name="sourceAccess"/> as the destination type.</summary>
        /// <remarks>A null nullable source read into a non-nullable destination gives its default value.</remarks>
        public static string Read(string sourceAccess, ITypeSymbol source, ITypeSymbol destination)
            => IsNullable(source) && !IsNullable(destination)
                ? sourceAccess + ".GetValueOrDefault()"
                : sourceAccess;

        private static bool IsConvertible(ITypeSymbol source, ITypeSymbol destination)
        {
            var sourceValue = Unwrap(source);
            var destinationValue = Unwrap(destination);

            if (SymbolEqualityComparer.Default.Equals(sourceValue, destinationValue))
            {
                // Only the nullability differs; the runtime throws on a null enum into a non-nullable enum.
                var nullEnumIntoEnum = IsNullable(source) && !IsNullable(destination)
                    && sourceValue.TypeKind == TypeKind.Enum;
                return sourceValue.IsValueType && !nullEnumIntoEnum;
            }

            return WideningTargets.TryGetValue(sourceValue.SpecialType, out var targets)
                && System.Array.IndexOf(targets, destinationValue.SpecialType) >= 0;
        }

        /// <summary>The type inside <c>Nullable&lt;T&gt;</c>, or the type itself.</summary>
        public static ITypeSymbol Unwrap(ITypeSymbol type)
            => IsNullable(type) ? ((INamedTypeSymbol)type).TypeArguments[0] : type;
    }
}
