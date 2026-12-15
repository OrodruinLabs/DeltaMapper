namespace DeltaMapper;

/// <summary>Declares a value that is fixed per call or query and supplied when the call is made.</summary>
public static class ProjectionParameter
{
    /// <summary>Marks a parameter named <paramref name="name"/> inside a MapFrom or Condition expression.</summary>
    /// <typeparam name="T">The parameter's type.</typeparam>
    /// <param name="name">The constant name the caller supplies a value under.</param>
    /// <returns>Never returns: a projection, MapWithParameters or Patch replaces it with the caller's value.</returns>
    /// <exception cref="NotSupportedException">Always: a call the mapper did not replace.</exception>
    public static T Of<T>(string name)
        => throw new NotSupportedException(
            $"ProjectionParameter.Of('{name}') was evaluated directly. " +
            "Use it inside a MapFrom or Condition lambda, with a constant name.");

    /// <summary>The error for a parameter read in a call that carries no values.</summary>
    internal static NotSupportedException WithoutValue(string name)
        => new($"Projection parameter '{name}' has no value in this call; " +
               "pass it to MapWithParameters or Patch, or use ProjectTo.");
}
