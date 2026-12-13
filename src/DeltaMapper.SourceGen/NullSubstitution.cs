using Microsoft.CodeAnalysis;

namespace DeltaMapper.SourceGen
{
    /// <summary>The one rule that decides when a [NullSubstitute] reads a member.</summary>
    /// <remarks>The emitter writes the expression; the analyzer treats a null result as no substitute.</remarks>
    internal static class NullSubstitution
    {
        /// <summary>The expression <c>src.Member ?? value</c>, or null when the members take no substitute.</summary>
        /// <remarks>A widened pair takes a value whose type is the destination's or widens to it.</remarks>
        public static string? Read(IPropertySymbol srcProp, IPropertySymbol dstProp, object? value)
        {
            if (value is null)
                return null; // `x ?? null` is `x`: a null substitute leaves the member's plain copy

            var source = srcProp.Type;
            var destination = dstProp.Type;
            var sourceCanBeNull = source.IsReferenceType || ValueConversion.IsNullable(source);
            var valueType = ValueConversion.Unwrap(destination);

            if (!sourceCanBeNull || !ValueConversion.IsSameOrWidenedValue(source, destination))
                return null;

            if (valueType is IArrayTypeSymbol || (valueType is INamedTypeSymbol named && IsStructuredType(named)))
                return null;

            var widened = !SymbolEqualityComparer.Default.Equals(ValueConversion.Unwrap(source), valueType);
            if (!LiteralFits(value, valueType, widened))
                return null; // the literal's type is not the destination's: the expression would not compile

            return $"src.{srcProp.Name} ?? {Literal(value, valueType, widened)}";
        }

        /// <summary>True when the constant can be the destination's value, as an enum or as C# converts it.</summary>
        /// <remarks>A widened pair casts the constant, so a looser gate would change its result.</remarks>
        private static bool LiteralFits(object value, ITypeSymbol valueType, bool widened)
        {
            if (!valueType.IsValueType || valueType.TypeKind == TypeKind.Enum)
                return true;

            return widened
                ? ValueConversion.IsSameOrWidenedConstant(value, valueType)
                : ValueConversion.IsImplicitConstant(value, valueType);
        }

        /// <summary>True for a type a constant cannot stand for: a class, a struct or a collection.</summary>
        private static bool IsStructuredType(INamedTypeSymbol type)
            => TypeShapes.IsComplexType(type) || TypeShapes.GetEnumerableElementType(type) is not null;

        /// <summary>The constant as C# source, cast to the destination type for an enum and a widened pair.</summary>
        private static string Literal(object? value, ITypeSymbol valueType, bool widened)
        {
            var literal = EmitHelper.FormatConstantLiteral(value);
            var needsCast = widened || valueType.TypeKind == TypeKind.Enum;
            return needsCast ? $"({valueType.ToDisplayString()})({literal})" : literal;
        }
    }
}
