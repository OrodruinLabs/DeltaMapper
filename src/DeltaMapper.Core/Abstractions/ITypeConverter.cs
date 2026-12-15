namespace DeltaMapper;

/// <summary>Converts a value of one type to another with services the mapper takes from its provider.</summary>
/// <typeparam name="TSource">The type of the value a member reads.</typeparam>
/// <typeparam name="TDestination">The type the destination member holds.</typeparam>
public interface ITypeConverter<in TSource, out TDestination>
{
    /// <summary>Returns <paramref name="source"/> as a <typeparamref name="TDestination"/>.</summary>
    /// <param name="source">The value read from the source; never null.</param>
    TDestination Convert(TSource source);
}
