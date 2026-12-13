using Microsoft.CodeAnalysis;

namespace DeltaMapper.SourceGen
{
    /// <summary>The one rule that decides when a [NullSubstitute] reads a member, as the runtime does.</summary>
    /// <remarks>The emitter writes the expression; the analyzer treats a null result as no substitute.</remarks>
    internal static class NullSubstitution
    {
        /// <summary>The expression <c>src.Member ?? value</c>, or null when the members take no substitute.</summary>
        /// <remarks>The members may differ only by nullability: <c>int?</c> into <c>int</c> takes it too.</remarks>
        public static string? Read(IPropertySymbol srcProp, IPropertySymbol dstProp, object? value)
        {
            if (value is null)
                return null; // `x ?? null` is `x`: a null substitute leaves the member's plain copy

            var source = srcProp.Type;
            var destination = dstProp.Type;
            var sourceCanBeNull = source.IsReferenceType || ValueConversion.IsNullable(source);
            var valueType = ValueConversion.Unwrap(destination);

            if (!sourceCanBeNull || !SymbolEqualityComparer.Default.Equals(ValueConversion.Unwrap(source), valueType))
                return null;

            if (valueType is IArrayTypeSymbol || (valueType is INamedTypeSymbol named && IsStructuredType(named)))
                return null;

            return $"src.{srcProp.Name} ?? {Literal(value, valueType)}";
        }

        private static bool IsStructuredType(INamedTypeSymbol type)
            => TypeShapes.IsComplexType(type) || TypeShapes.IsListType(type);

        /// <summary>The constant as C# source; an enum constant carries its integer, so it is cast back.</summary>
        private static string Literal(object? value, ITypeSymbol valueType)
        {
            var literal = EmitHelper.FormatConstantLiteral(value);
            return valueType.TypeKind == TypeKind.Enum ? $"({valueType.ToDisplayString()})({literal})" : literal;
        }
    }
}
