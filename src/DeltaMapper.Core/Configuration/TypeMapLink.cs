namespace DeltaMapper.Configuration;

/// <summary>A declared link from a base map to a derived map, as Include or IncludeBase states it.</summary>
/// <param name="Base">The base pair.</param>
/// <param name="Derived">The derived pair.</param>
internal sealed record TypeMapLink((Type Source, Type Destination) Base, (Type Source, Type Destination) Derived)
{
    /// <summary>The link between the reverse maps: each pair's source and destination trade places.</summary>
    internal TypeMapLink Swapped()
        => new((Base.Destination, Base.Source), (Derived.Destination, Derived.Source));
}
