using System.Linq;
using Microsoft.CodeAnalysis;

namespace DeltaMapper.SourceGen
{
    /// <summary>Classifies member types by how the emitter maps them: collection, nested object or value.</summary>
    internal static class TypeShapes
    {
        /// <summary>True for <c>List&lt;T&gt;</c> and the collection interfaces mapped element by element.</summary>
        public static bool IsListType(INamedTypeSymbol type)
        {
            if (!type.IsGenericType) return false;
            var fullName = type.ConstructedFrom.ToDisplayString();
            return fullName == "System.Collections.Generic.List<T>" ||
                   fullName == "System.Collections.Generic.IList<T>" ||
                   fullName == "System.Collections.Generic.IEnumerable<T>" ||
                   fullName == "System.Collections.Generic.ICollection<T>" ||
                   fullName == "System.Collections.Generic.IReadOnlyList<T>";
        }

        /// <summary>The element type of an array or a generic that enumerates its type argument, else null.</summary>
        /// <remarks>A generic counts only if it implements IEnumerable{T} of its argument; a string does not.</remarks>
        public static ITypeSymbol? GetEnumerableElementType(ITypeSymbol type)
        {
            if (type is IArrayTypeSymbol array) return array.ElementType;
            if (type is not INamedTypeSymbol { IsGenericType: true, TypeArguments.Length: 1 } named) return null;

            var argument = named.TypeArguments[0];
            return IsEnumerableOf(named, argument) || named.AllInterfaces.Any(i => IsEnumerableOf(i, argument))
                ? argument
                : null;
        }

        private static bool IsEnumerableOf(INamedTypeSymbol type, ITypeSymbol element)
            => type.OriginalDefinition.SpecialType == SpecialType.System_Collections_Generic_IEnumerable_T &&
               SymbolEqualityComparer.Default.Equals(type.TypeArguments[0], element);

        /// <summary>True for a class or struct that is not a primitive, collection, enum or nullable.</summary>
        public static bool IsComplexType(INamedTypeSymbol type)
        {
            if (type.SpecialType != SpecialType.None) return false; // primitives, string, etc.
            if (IsListType(type)) return false;
            if (type.TypeKind == TypeKind.Enum) return false;
            if (ValueConversion.IsNullable(type)) return false;
            return type.TypeKind == TypeKind.Class || type.TypeKind == TypeKind.Struct;
        }
    }
}
