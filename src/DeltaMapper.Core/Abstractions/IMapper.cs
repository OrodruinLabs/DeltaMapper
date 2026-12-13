using System.Linq.Expressions;

namespace DeltaMapper;

/// <summary>
/// Defines the contract for object mapping operations.
/// </summary>
public interface IMapper
{
    /// <summary>
    /// Maps the source object to a new instance of TDestination. Source type is inferred at runtime.
    /// </summary>
    TDestination Map<TDestination>(object source);

    /// <summary>
    /// Maps from TSource to a new instance of TDestination.
    /// </summary>
    TDestination Map<TSource, TDestination>(TSource source);

    /// <summary>
    /// Maps from TSource onto an existing TDestination instance, updating its properties.
    /// Types built through a constructor (records, init-only types, classes without a parameterless
    /// constructor) are created new instead; use the returned instance.
    /// </summary>
    TDestination Map<TSource, TDestination>(TSource source, TDestination destination);

    /// <summary>
    /// Maps each element in the source enumerable to TDestination, returning a list.
    /// </summary>
    List<TDestination> Map<TSource, TDestination>(IEnumerable<TSource> source);

    /// <summary>
    /// Maps the source object to the specified destination type. Non-generic overload for dynamic scenarios.
    /// </summary>
    object Map(object source, Type sourceType, Type destinationType);

    /// <summary>
    /// Maps the source object onto an existing destination instance. Both types are inferred at runtime.
    /// Types built through a constructor (records, init-only types, classes without a parameterless
    /// constructor) are created new instead; use the returned instance.
    /// </summary>
    object Map(object source, object destination);

    /// <summary>
    /// Maps the source object onto an existing TDestination instance. Source type is inferred at runtime.
    /// Types built through a constructor (records, init-only types, classes without a parameterless
    /// constructor) are created new instead; use the returned instance.
    /// </summary>
    TDestination Map<TDestination>(object source, TDestination destination);

    /// <summary>
    /// Maps from TSource onto the existing TDestination instance and returns a diff of changed properties.
    /// For types built through a constructor, <see cref="MappingDiff{T}.Result"/> is the new instance and the
    /// diff compares it with the destination passed in.
    /// </summary>
    MappingDiff<TDestination> Patch<TSource, TDestination>(TSource source, TDestination destination);

    /// <summary>
    /// Projects the query to <typeparamref name="TDestination"/> using the registered map. The projection is an
    /// expression tree, so LINQ providers such as EF Core translate it (to SQL) instead of loading whole entities.
    /// Throws <see cref="DeltaMapperException"/> when the map has a member a projection cannot express.
    /// Implementations written against 1.2.0 inherit a body that throws <see cref="NotSupportedException"/>.
    /// </summary>
    IQueryable<TDestination> ProjectTo<TSource, TDestination>(IQueryable<TSource> source)
        => throw new NotSupportedException("This IMapper implementation does not support ProjectTo.");

    /// <summary>
    /// Projects the query to <typeparamref name="TDestination"/>, taking the source type from
    /// <see cref="IQueryable.ElementType"/>. See <see cref="ProjectTo{TSource, TDestination}(IQueryable{TSource})"/>.
    /// </summary>
    IQueryable<TDestination> ProjectTo<TDestination>(IQueryable source)
        => throw new NotSupportedException("This IMapper implementation does not support ProjectTo.");

    /// <summary>
    /// Projects the query to <paramref name="destinationType"/>; the result's element type is
    /// <paramref name="destinationType"/>. See <see cref="ProjectTo{TSource, TDestination}(IQueryable{TSource})"/>.
    /// </summary>
    IQueryable ProjectTo(IQueryable source, Type destinationType)
        => throw new NotSupportedException("This IMapper implementation does not support ProjectTo.");

    /// <summary>
    /// Returns the projection expression of a registered map, the one <see cref="ProjectTo{TSource, TDestination}(IQueryable{TSource})"/>
    /// applies, for use with <see cref="Queryable.Select{TSource, TResult}(IQueryable{TSource}, Expression{Func{TSource, TResult}})"/>
    /// or a provider's own projection API. It is built once per type pair and cached.
    /// Throws <see cref="DeltaMapperException"/> when no map is registered or the map has a member a projection cannot express.
    /// Implementations written against 1.2.0 inherit a body that throws <see cref="NotSupportedException"/>.
    /// </summary>
    Expression<Func<TSource, TDestination>> GetProjection<TSource, TDestination>()
        => throw new NotSupportedException("This IMapper implementation does not support GetProjection.");

    /// <summary>
    /// Returns the projection expression of a registered map. The result is an
    /// <c>Expression&lt;Func&lt;TSource, TDestination&gt;&gt;</c>; see <see cref="GetProjection{TSource, TDestination}"/>.
    /// </summary>
    LambdaExpression GetProjection(Type sourceType, Type destinationType)
        => throw new NotSupportedException("This IMapper implementation does not support GetProjection.");
}
