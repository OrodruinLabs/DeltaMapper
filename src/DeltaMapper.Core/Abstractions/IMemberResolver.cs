namespace DeltaMapper;

/// <summary>Computes a destination member from the source with services the mapper takes from its provider.</summary>
/// <typeparam name="TSource">The source type of the map that uses the resolver.</typeparam>
/// <typeparam name="TMember">The type of the destination member it computes.</typeparam>
public interface IMemberResolver<in TSource, out TMember>
{
    /// <summary>Returns the value of the destination member for <paramref name="source"/>.</summary>
    /// <param name="source">The object being mapped.</param>
    TMember Resolve(TSource source);
}
