using System.Collections;

namespace DeltaMapper.Runtime;

/// <summary>What a root collection map builds from a registered destination element type, with no reflection.</summary>
internal abstract class DestinationKit
{
    /// <summary>The destination element type the kit builds collections of.</summary>
    internal abstract Type ElementType { get; }

    /// <summary>The <c>List&lt;T&gt;</c> of the destination type; it tells which collection types fit.</summary>
    internal abstract Type ListType { get; }

    /// <summary>A new list with room for <paramref name="capacity"/> elements.</summary>
    internal abstract IList NewList(int capacity);

    /// <summary>An array of the elements of a list this kit made.</summary>
    internal abstract Array ToArray(IList list);
}

/// <summary>The kit of one registered destination type, built where the type is registered.</summary>
internal sealed class DestinationKit<TDestination> : DestinationKit
{
    internal override Type ElementType => typeof(TDestination);

    internal override Type ListType => typeof(List<TDestination>);

    internal override IList NewList(int capacity) => new List<TDestination>(capacity);

    internal override Array ToArray(IList list) => ((List<TDestination>)list).ToArray();
}
