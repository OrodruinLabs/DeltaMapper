using System.Linq;
using Microsoft.CodeAnalysis;

namespace DeltaMapper.SourceGen
{
    /// <summary>The one rule set for null: which values can be null, and when generated code forgives it.</summary>
    /// <remarks>Shared by <see cref="PropertyAssignment"/> and <see cref="FlattenedCopy"/>.</remarks>
    internal static class NullHandling
    {
        /// <summary>True for a struct member that cannot hold null, so a null source leaves it as it is.</summary>
        internal static bool IsNonNullableValueType(ITypeSymbol type)
            => type.IsValueType && !ValueConversion.IsNullable(type);

        /// <summary>The member value with `!` when null enters a non-null member or type arguments differ.</summary>
        internal static string ForgiveMember(string value, ITypeSymbol srcType, ITypeSymbol dstType, bool maybeNull)
            => Forgive(value, NullIntoNonNullable(maybeNull, dstType) || TypeArgumentsDiffer(srcType, dstType));

        /// <summary>The value with `!` appended when the compiler would otherwise warn.</summary>
        internal static string Forgive(string value, bool wouldWarn) => wouldWarn ? value + "!" : value;

        /// <summary>True when a value that may be null feeds a destination that is not annotated nullable.</summary>
        internal static bool NullIntoNonNullable(bool maybeNull, ITypeSymbol dstType)
            => maybeNull && dstType.NullableAnnotation == NullableAnnotation.NotAnnotated;

        /// <summary>True when two types equal but for nullability differ in it below the top level.</summary>
        /// <remarks>An oblivious type argument differs from an annotated one; a numeric conversion does not.</remarks>
        internal static bool TypeArgumentsDiffer(ITypeSymbol srcType, ITypeSymbol dstType)
            => SymbolEqualityComparer.Default.Equals(srcType, dstType)
                && !SymbolEqualityComparer.IncludeNullability.Equals(
                    srcType.WithNullableAnnotation(NullableAnnotation.NotAnnotated),
                    dstType.WithNullableAnnotation(NullableAnnotation.NotAnnotated));

        /// <summary>True when a read of this type can be null: a reference type annotated nullable.</summary>
        internal static bool IsNullableReference(ITypeSymbol type)
            => type.IsReferenceType && type.NullableAnnotation == NullableAnnotation.Annotated;

        /// <summary>True when a type argument, at any depth, is a reference type annotated nullable.</summary>
        /// <remarks>A generated factory returns its pair's type without such arguments.</remarks>
        internal static bool HasNullableTypeArgument(ITypeSymbol type)
        {
            switch (type)
            {
                case IArrayTypeSymbol array:
                    return IsOrContainsNullableReference(array.ElementType);
                case INamedTypeSymbol named:
                    return named.TypeArguments.Any(IsOrContainsNullableReference);
                default:
                    return false;
            }
        }

        /// <summary>True when the type is a reference type annotated nullable, or has such a type argument.</summary>
        private static bool IsOrContainsNullableReference(ITypeSymbol type)
            => IsNullableReference(type) || HasNullableTypeArgument(type);
    }
}
