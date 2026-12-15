namespace DeltaMapper.Planning;

/// <summary>The collection types a map can build and the element type they declare, read with no reflection.</summary>
internal static class CollectionShape
{
    /// <summary>The element type an array or a one-type-argument generic states itself; none otherwise.</summary>
    internal static Type? DeclaredElement(Type type)
        => type.IsArray
            ? type.GetElementType()
            : type.IsGenericType && type.GetGenericArguments() is [var argument] ? argument : null;

    /// <summary>True for <c>HashSet&lt;T&gt;</c>, <c>ISet&lt;T&gt;</c> and <c>IReadOnlySet&lt;T&gt;</c>.</summary>
    internal static bool IsSet(Type type)
        => type.IsGenericType
           && type.GetGenericTypeDefinition() is var definition
           && (definition == typeof(HashSet<>) || definition == typeof(ISet<>) || definition == typeof(IReadOnlySet<>));

    /// <summary>True for a single-dimension array or a type the list type is assignable to.</summary>
    internal static bool Fits(Type collectionType, Type listType)
        => (collectionType.IsArray && collectionType.GetArrayRank() == 1)
           || collectionType.IsAssignableFrom(listType);
}
