using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis;

namespace DeltaMapper.SourceGen
{
    /// <summary>Classifies member types by how the emitter maps them: collection, nested object or value.</summary>
    internal static class TypeShapes
    {
        private const int SingleDimension = 1;

        private const string ListName = "System.Collections.Generic.List<T>";

        private const string ReadOnlyCollectionName = "System.Collections.Generic.IReadOnlyCollection<T>";

        /// <summary>True for <c>List&lt;T&gt;</c> and the collection interfaces mapped element by element.</summary>
        public static bool IsListType(INamedTypeSymbol type)
        {
            if (!type.IsGenericType) return false;
            var fullName = type.ConstructedFrom.ToDisplayString();
            return fullName == ListName ||
                   fullName == "System.Collections.Generic.IList<T>" ||
                   fullName == "System.Collections.Generic.IEnumerable<T>" ||
                   fullName == "System.Collections.Generic.ICollection<T>" ||
                   fullName == "System.Collections.Generic.IReadOnlyList<T>";
        }

        /// <summary>True for <c>List&lt;T&gt;</c> itself, not a derived type or an interface it implements.</summary>
        public static bool IsExactList(ITypeSymbol type)
            => type is INamedTypeSymbol { IsGenericType: true } named && named.ConstructedFrom.ToDisplayString() == ListName;

        /// <summary>True for <c>List&lt;T&gt;</c> itself or a single-dimension array: a sized collection.</summary>
        public static bool IsExactListOrArray(ITypeSymbol type)
            => IsExactList(type) || GetSingleDimensionArrayElementType(type) is not null;

        /// <summary>True when a member of the source type is built into this destination element by element.</summary>
        /// <remarks>An IReadOnlyCollection is built only from a different type; the same type is shared.</remarks>
        public static bool IsBuiltFrom(INamedTypeSymbol destination, ITypeSymbol source)
            => IsListType(destination) ||
               (IsReadOnlyCollection(destination) && !SymbolEqualityComparer.Default.Equals(source, destination));

        private static bool IsReadOnlyCollection(INamedTypeSymbol type)
            => type.IsGenericType && type.ConstructedFrom.ToDisplayString() == ReadOnlyCollectionName;

        /// <summary>The element type of a 1-D array or an <c>IEnumerable&lt;T&gt;</c>; none for a string.</summary>
        /// <remarks>A generic enumerating its one argument gives it; else the sole IEnumerable{T}.</remarks>
        public static ITypeSymbol? GetEnumerableElementType(ITypeSymbol type)
        {
            if (type.SpecialType == SpecialType.System_String)
                return null;

            if (GetDeclaredElementType(type) is { } declared)
                return declared;

            var enumerables = EnumerableInterfaces(type);
            return enumerables.Count == 1 ? enumerables[0].TypeArguments[0] : null;
        }

        /// <summary>The element type a 1-D array or a one-type-argument generic states; none otherwise.</summary>
        private static ITypeSymbol? GetDeclaredElementType(ITypeSymbol type)
        {
            if (GetSingleDimensionArrayElementType(type) is { } arrayElement) return arrayElement;
            if (type is not INamedTypeSymbol { IsGenericType: true, TypeArguments.Length: 1 } named) return null;

            var argument = named.TypeArguments[0];
            return IsEnumerableOf(named, argument) || named.AllInterfaces.Any(i => IsEnumerableOf(i, argument))
                ? argument
                : null;
        }

        /// <summary>True when the type implements <c>IEnumerable&lt;T&gt;</c> for several T.</summary>
        public static bool EnumeratesSeveralTypes(ITypeSymbol type)
            => EnumerableInterfaces(type).Count > 1;

        private static IReadOnlyList<INamedTypeSymbol> EnumerableInterfaces(ITypeSymbol type)
            => type.AllInterfaces.Where(IsEnumerable).ToList();

        /// <summary>The element type of a single-dimension array; none for any other type.</summary>
        public static ITypeSymbol? GetSingleDimensionArrayElementType(ITypeSymbol type)
            => type is IArrayTypeSymbol { Rank: SingleDimension } array ? array.ElementType : null;

        private static bool IsEnumerable(INamedTypeSymbol type)
            => type.OriginalDefinition.SpecialType == SpecialType.System_Collections_Generic_IEnumerable_T;

        private static bool IsEnumerableOf(INamedTypeSymbol type, ITypeSymbol element)
            => IsEnumerable(type) && SymbolEqualityComparer.Default.Equals(type.TypeArguments[0], element);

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
