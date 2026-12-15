namespace DeltaMapper.Configuration;

/// <summary>A declared link from a base map to a derived map, as Include or IncludeBase states it.</summary>
/// <param name="Base">The base pair.</param>
/// <param name="Derived">The derived pair.</param>
internal sealed record TypeMapLink((Type Source, Type Destination) Base, (Type Source, Type Destination) Derived)
{
    /// <summary>True when the derived map takes the base map's source type, which dispatch cannot tell apart.</summary>
    internal bool KeepsBaseSource => Base.Source == Derived.Source;

    /// <summary>The link between the reverse maps: each pair's source and destination trade places.</summary>
    internal TypeMapLink Swapped()
        => new((Base.Destination, Base.Source), (Derived.Destination, Derived.Source));
}
