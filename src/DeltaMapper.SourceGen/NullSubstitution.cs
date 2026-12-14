using System.Linq;
using Microsoft.CodeAnalysis;

namespace DeltaMapper.SourceGen
{
    /// <summary>The one rule that decides when a [NullSubstitute] reads a member.</summary>
    /// <remarks>The emitter writes the expression; the analyzer treats a null result as no substitute.</remarks>
    internal static class NullSubstitution
    {
        /// <summary>The expression <c>src.Member ?? value</c>, or null when the members take no substitute.</summary>
        /// <remarks>A widened pair takes a value whose type is the destination's or widens to it.</remarks>
        public static string? Read(IPropertySymbol srcProp, IPropertySymbol dstProp, NullSubstituteConfig substitute)
            => Read($"src.{srcProp.Name}", srcProp.Type, CanBeNull(srcProp.Type), dstProp, substitute);

        /// <summary>The expression <c>access ?? value</c>, or null when the members take no substitute.</summary>
        /// <remarks>access reads a value of type source, which is null when sourceCanBeNull.</remarks>
        public static string? Read(
            string access,
            ITypeSymbol source,
            bool sourceCanBeNull,
            IPropertySymbol dstProp,
            NullSubstituteConfig substitute)
        {
            if (substitute.Value is not { } value || substitute.ValueType is not { } constantType)
                return null; // `x ?? null` is `x`: a null substitute leaves the member's plain copy

            var destination = dstProp.Type;
            var valueType = ValueConversion.Unwrap(destination);

            if (!sourceCanBeNull || !ValueConversion.IsSameOrWidenedValue(source, destination))
                return null;

            if (valueType is IArrayTypeSymbol || (valueType is INamedTypeSymbol named && IsStructuredType(named)))
                return null;

            var widened = !SymbolEqualityComparer.Default.Equals(ValueConversion.Unwrap(source), valueType);
            if (!LiteralFits(value, constantType, valueType, widened))
                return null; // the literal's type is not the destination's: the expression would not compile

            return $"{access} ?? {Literal(value, valueType, widened)}";
        }

        /// <summary>The constant a member takes whatever its source holds, or null when it takes none.</summary>
        /// <remarks>A null substitute is the member's default; the runtime sets a flattened member this way.</remarks>
        public static string? Constant(IPropertySymbol dstProp, NullSubstituteConfig substitute)
        {
            var destination = dstProp.Type;
            if (substitute.Value is not { } value || substitute.ValueType is not { } constantType)
                return CanBeNull(destination) ? "null!" : $"default({destination.ToDisplayString()})";

            var valueType = ValueConversion.Unwrap(destination);
            if (valueType is IArrayTypeSymbol || (valueType is INamedTypeSymbol named && IsStructuredType(named)))
                return null;

            var widened = !SymbolEqualityComparer.Default.Equals(constantType, valueType);
            return LiteralFits(value, constantType, valueType, widened) ? Literal(value, valueType, widened) : null;
        }

        /// <summary>True when a member of this type can be null: a reference type or a Nullable.</summary>
        public static bool CanBeNull(ITypeSymbol type) => type.IsReferenceType || ValueConversion.IsNullable(type);

        /// <summary>True when the constant can be the destination's value.</summary>
        /// <remarks>A reference member takes the constant a boxing or reference conversion reaches.</remarks>
        private static bool LiteralFits(object value, ITypeSymbol constantType, ITypeSymbol valueType, bool widened)
        {
            if (valueType.TypeKind == TypeKind.Enum)
                return ValueConversion.IsEnumConstant(value, valueType);

            if (!valueType.IsValueType)
                return IsConvertedByReference(constantType, valueType);

            return widened
                ? ValueConversion.IsSameOrWidenedConstant(value, valueType)
                : ValueConversion.IsImplicitConstant(value, valueType);
        }

        /// <summary>True when the constant's type is the member's type, or derives from or implements it.</summary>
        private static bool IsConvertedByReference(ITypeSymbol constantType, ITypeSymbol memberType)
        {
            if (memberType.SpecialType == SpecialType.System_Object || memberType.TypeKind == TypeKind.Dynamic)
                return true;

            for (var type = constantType; type is not null; type = type.BaseType)
            {
                if (SymbolEqualityComparer.Default.Equals(type, memberType))
                    return true;
            }

            return constantType.AllInterfaces.Contains(memberType, SymbolEqualityComparer.Default);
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
