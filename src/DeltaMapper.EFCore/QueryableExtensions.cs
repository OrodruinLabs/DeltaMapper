using DeltaMapper.Projection;

namespace DeltaMapper.EFCore;

/// <summary>
/// Extension methods for projecting IQueryable sources using DeltaMapper configuration.
/// Translates mapping profiles into expression trees that database providers can convert to SQL.
/// The projection itself is built by <see cref="MapperConfiguration.GetProjection{TSource, TDestination}"/>
/// in the core package; these methods apply it.
/// </summary>
public static class QueryableExtensions
{
    /// <summary>
    /// Projects the queryable source to <typeparamref name="TDst"/> using the mapping
    /// configuration. The projection is translated to an expression tree that database
    /// providers can convert to SQL.
    /// </summary>
    public static IQueryable<TDst> ProjectTo<TSrc, TDst>(
        this IQueryable<TSrc> source, MapperConfiguration config)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(config);

        return source.Select(config.GetProjection<TSrc, TDst>());
    }

    /// <summary>
    /// Projects the queryable source to <typeparamref name="TDst"/> by inferring the source
    /// element type from the IQueryable. Convenience overload for common usage patterns.
    /// </summary>
    public static IQueryable<TDst> ProjectTo<TDst>(
        this IQueryable source, MapperConfiguration config)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(config);

        var projection = config.GetProjection(source.ElementType, typeof(TDst));
        return (IQueryable<TDst>)QueryableProjection.Select(source, projection);
    }
}
