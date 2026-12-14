namespace DeltaMapper;

/// <summary>Declares a value that is fixed per query and supplied when the projection is requested.</summary>
public static class ProjectionParameter
{
    /// <summary>Marks a parameter named <paramref name="name"/> inside a MapFrom expression.</summary>
    /// <typeparam name="T">The parameter's type.</typeparam>
    /// <param name="name">The constant name the caller supplies a value under.</param>
    /// <returns>Never returns: a projection replaces the call, and Map throws.</returns>
    /// <exception cref="NotSupportedException">Always: Map cannot evaluate a projection parameter.</exception>
    public static T Of<T>(string name)
        => throw new NotSupportedException(
            $"Projection parameter '{name}' has no value in Map; it works only in ProjectTo and GetProjection.");
}
