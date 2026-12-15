using System.Diagnostics.CodeAnalysis;
using DeltaMapper.Projection;
using DeltaMapper.Runtime;

namespace DeltaMapper.EFCore;

/// <summary>Projects IQueryable sources with the core projection, which database providers translate to SQL.</summary>
public static class QueryableExtensions
{
    /// <summary>Projects the queryable source to <typeparamref name="TDst"/> using the mapping configuration.</summary>
    public static IQueryable<TDst> ProjectTo<TSrc, TDst>(
        this IQueryable<TSrc> source, MapperConfiguration config)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(config);

        return source.Select(config.GetProjection<TSrc, TDst>());
    }

    /// <summary>Projects to <typeparamref name="TDst"/>, binding <paramref name="parameters"/>.</summary>
    public static IQueryable<TDst> ProjectTo<TSrc, TDst>(
        this IQueryable<TSrc> source, MapperConfiguration config, IReadOnlyDictionary<string, object?> parameters)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(config);

        return source.Select(config.GetProjection<TSrc, TDst>(parameters));
    }

    /// <summary>Projects the queryable source to <typeparamref name="TDst"/>, inferring the element type.</summary>
    [UnconditionalSuppressMessage("Trimming", "IL2026", Justification = RuntimeMapMessages.ReachedOnlyForCreateMap)]
    [UnconditionalSuppressMessage("AOT", "IL3050", Justification = RuntimeMapMessages.ReachedOnlyForCreateMap)]
    public static IQueryable<TDst> ProjectTo<TDst>(
        this IQueryable source, MapperConfiguration config)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(config);

        var projection = config.GetProjection(source.ElementType, typeof(TDst));
        return (IQueryable<TDst>)QueryableProjection.Select(source, projection);
    }

    /// <summary>Projects to <typeparamref name="TDst"/> with <paramref name="parameters"/>, source inferred.</summary>
    [UnconditionalSuppressMessage("Trimming", "IL2026", Justification = RuntimeMapMessages.ReachedOnlyForCreateMap)]
    [UnconditionalSuppressMessage("AOT", "IL3050", Justification = RuntimeMapMessages.ReachedOnlyForCreateMap)]
    public static IQueryable<TDst> ProjectTo<TDst>(
        this IQueryable source, MapperConfiguration config, IReadOnlyDictionary<string, object?> parameters)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(config);

        var projection = config.GetProjection(source.ElementType, typeof(TDst), parameters);
        return (IQueryable<TDst>)QueryableProjection.Select(source, projection);
    }
}
