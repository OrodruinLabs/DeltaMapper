using System.Collections;
using System.Diagnostics.CodeAnalysis;
using DeltaMapper.Planning;

namespace DeltaMapper.Runtime;

/// <summary>Builds the collections of one destination element type; a registered type needs no reflection.</summary>
internal abstract class DestinationKit
{
    /// <summary>The destination element type the kit builds collections of.</summary>
    internal abstract Type ElementType { get; }

    /// <summary>The <c>List&lt;T&gt;</c> of the destination type; it tells which collection types fit.</summary>
    internal abstract Type ListType { get; }

    /// <summary>A new list with room for <paramref name="capacity"/> elements.</summary>
    internal abstract IList NewList(int capacity);

    /// <summary>An array of the elements of a list this kit made.</summary>
    protected abstract Array ToArray(IList list);

    /// <summary>A <c>HashSet&lt;T&gt;</c> of the items, with the default comparer, so equal items collapse.</summary>
    internal abstract object SetOf(IEnumerable items);

    /// <summary>A list this kit made, as the collection type: an array, a set, or the list itself.</summary>
    internal object As(Type collectionType, IList list)
        => collectionType.IsArray ? ToArray(list) : CollectionShape.IsSet(collectionType) ? SetOf(list) : list;

    /// <summary>The kit of an element type known only at run time.</summary>
    [RequiresUnreferencedCode(RuntimeMapMessages.Reflects)]
    [RequiresDynamicCode(RuntimeMapMessages.Reflects)]
    internal static DestinationKit Reflected(Type elementType)
        => (DestinationKit)Activator.CreateInstance(typeof(DestinationKit<>).MakeGenericType(elementType))!;
}

/// <summary>The kit of one destination type, built where the type is registered or by reflection.</summary>
internal sealed class DestinationKit<TDestination> : DestinationKit
{
    internal override Type ElementType => typeof(TDestination);

    internal override Type ListType => typeof(List<TDestination>);

    internal override IList NewList(int capacity) => new List<TDestination>(capacity);

    protected override Array ToArray(IList list) => ((List<TDestination>)list).ToArray();

    internal override object SetOf(IEnumerable items) => new HashSet<TDestination>(items.Cast<TDestination>());
}
