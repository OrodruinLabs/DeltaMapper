using System.Diagnostics.CodeAnalysis;
using DeltaMapper.Runtime;
using System.Collections;
using System.Collections.Concurrent;

namespace DeltaMapper.Diff;

/// <summary>How a value is compared in a diff: by its entries in one of four ways, or by its properties.</summary>
internal enum CollectionKind
{
    /// <summary>Not a collection: compared by its public properties.</summary>
    Properties,

    /// <summary>An array of rank two or more, compared element by element at <c>Member[i,j]</c>.</summary>
    MultiDimensional,

    /// <summary>A list or other materialized collection, compared by position.</summary>
    Positional,

    /// <summary>An <see cref="IDictionary"/>, compared by key.</summary>
    Dictionary,

    /// <summary>An <see cref="ISet{T}"/> or <c>IReadOnlySet&lt;T&gt;</c>, compared by membership.</summary>
    Set,
}

/// <summary>Classifies a type once as a <see cref="CollectionKind"/>.</summary>
[RequiresUnreferencedCode(RuntimeMapMessages.Reflects)]
[RequiresDynamicCode(RuntimeMapMessages.Reflects)]
internal static class CollectionKinds
{
    private static readonly ConcurrentDictionary<Type, CollectionKind> Kinds = new();

    private static readonly Type[] SetDefinitions = [typeof(ISet<>), typeof(IReadOnlySet<>)];

    private static readonly Type[] GenericDictionaryDefinitions =
        [typeof(IDictionary<,>), typeof(IReadOnlyDictionary<,>)];

    private static readonly Type[] PositionalDefinitions =
        [typeof(ICollection<>), typeof(IReadOnlyCollection<>)];

    /// <summary>Gets the kind of a value's type.</summary>
    /// <param name="value">The value to classify.</param>
    /// <returns>The way the value is compared.</returns>
    internal static CollectionKind Of(object value) => Kinds.GetOrAdd(value.GetType(), Classify);

    private static CollectionKind Classify(Type type)
    {
        if (type.IsArray && type.GetArrayRank() > 1)
            return CollectionKind.MultiDimensional;
        if (typeof(IList).IsAssignableFrom(type))
            return CollectionKind.Positional;
        if (typeof(IDictionary).IsAssignableFrom(type))
            return CollectionKind.Dictionary;
        if (ImplementsAny(type, SetDefinitions))
            return CollectionKind.Set;
        if (ImplementsAny(type, GenericDictionaryDefinitions))
            return CollectionKind.Properties;
        if (typeof(ICollection).IsAssignableFrom(type) || ImplementsAny(type, PositionalDefinitions))
            return CollectionKind.Positional;

        return CollectionKind.Properties;
    }

    private static bool ImplementsAny(Type type, Type[] genericDefinitions)
        => type.GetInterfaces().Any(i => i.IsGenericType && genericDefinitions.Contains(i.GetGenericTypeDefinition()));
}
