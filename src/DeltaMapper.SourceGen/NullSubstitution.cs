using Microsoft.CodeAnalysis;

namespace DeltaMapper.SourceGen
{
    /// <summary>The one rule that decides when a [NullSubstitute] reads a member, as the runtime does.</summary>
    /// <remarks>The emitter writes the expression; the analyzer treats a null result as no substitute.</remarks>
    internal static class NullSubstitution
    {
        /// <summary>The expression <c>src.Member ?? value</c>, or null when the members take no substitute.</summary>
        /// <remarks>A widened pair takes a value of the destination's own type: <c>int?</c> into <c>long</c>.</remarks>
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
            if (widened && value.GetType().Name != valueType.MetadataName)
                return null; // `??` would take the literal's type, which may not convert to the destination's

            return $"src.{srcProp.Name} ?? {Literal(value, valueType, widened)}";
        }

        private static bool IsStructuredType(INamedTypeSymbol type)
            => TypeShapes.IsComplexType(type) || TypeShapes.IsListType(type);

        /// <summary>The constant as C# source, cast to the destination type for an enum and a widened pair.</summary>
        private static string Literal(object? value, ITypeSymbol valueType, bool widened)
        {
            var literal = EmitHelper.FormatConstantLiteral(value);
            var needsCast = widened || valueType.TypeKind == TypeKind.Enum;
            return needsCast ? $"({valueType.ToDisplayString()})({literal})" : literal;
        }
    }
}
