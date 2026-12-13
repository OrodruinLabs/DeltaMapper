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
