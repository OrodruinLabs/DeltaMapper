using DeltaMapper.Runtime;
using System.Diagnostics.CodeAnalysis;
using System.Linq.Expressions;

namespace DeltaMapper;

/// <summary>Defines the contract for object mapping operations.</summary>
public interface IMapper
{
    /// <summary>Maps the source object to a new instance of TDestination. Source type is inferred at runtime.</summary>
    TDestination Map<TDestination>(object source);

    /// <summary>Maps from TSource to a new instance of TDestination.</summary>
    TDestination Map<TSource, TDestination>(TSource source);

    /// <summary>Maps from TSource onto an existing TDestination instance, updating its properties.</summary>
    /// <remarks>Records, init-only and constructor-only types may be created new; use the returned instance.</remarks>
    TDestination Map<TSource, TDestination>(TSource source, TDestination destination);

    /// <summary>Maps each element in the source enumerable to TDestination, returning a list.</summary>
    List<TDestination> Map<TSource, TDestination>(IEnumerable<TSource> source);

    /// <summary>Maps the source object to the destination type; the overload for dynamic scenarios.</summary>
    object Map(object source, Type sourceType, Type destinationType);

    /// <summary>Maps the source object onto an existing destination; both types are inferred at runtime.</summary>
    /// <remarks>Records, init-only and constructor-only types may be created new; use the returned instance.</remarks>
    object Map(object source, object destination);

    /// <summary>Maps the source object onto an existing TDestination; the source type is inferred at runtime.</summary>
    /// <remarks>Records, init-only and constructor-only types may be created new; use the returned instance.</remarks>
    TDestination Map<TDestination>(object source, TDestination destination);

    /// <summary>Maps TSource onto the existing TDestination and returns a diff of changed properties.</summary>
    /// <remarks>A constructor-built type yields a new <see cref="MappingDiff{T}.Result"/> to compare.</remarks>
    [RequiresUnreferencedCode(RuntimeMapMessages.Patch)]
    [RequiresDynamicCode(RuntimeMapMessages.Patch)]
    MappingDiff<TDestination> Patch<TSource, TDestination>(TSource source, TDestination destination);

    /// <summary>Maps TSource to a new TDestination; lambdas read <paramref name="parameters"/> by name.</summary>
    /// <remarks>A lambda reads a value with <see cref="ProjectionParameter.Of{T}"/>; a wrong value throws.</remarks>
    TDestination MapWithParameters<TSource, TDestination>(TSource source, IReadOnlyDictionary<string, object?> parameters)
        => throw new NotSupportedException("This IMapper implementation does not support per-call values.");

    /// <summary>Maps the source to a new TDestination, binding <paramref name="parameters"/>.</summary>
    TDestination MapWithParameters<TDestination>(object source, IReadOnlyDictionary<string, object?> parameters)
        => throw new NotSupportedException("This IMapper implementation does not support per-call values.");

    /// <summary>Maps TSource onto an existing TDestination, binding <paramref name="parameters"/>.</summary>
    TDestination MapWithParameters<TSource, TDestination>(
        TSource source, TDestination destination, IReadOnlyDictionary<string, object?> parameters)
        => throw new NotSupportedException("This IMapper implementation does not support per-call values.");

    /// <summary>Patches the destination and returns the diff, binding <paramref name="parameters"/>.</summary>
    [RequiresUnreferencedCode(RuntimeMapMessages.Patch)]
    [RequiresDynamicCode(RuntimeMapMessages.Patch)]
    MappingDiff<TDestination> Patch<TSource, TDestination>(
        TSource source, TDestination destination, IReadOnlyDictionary<string, object?> parameters)
        => throw new NotSupportedException("This IMapper implementation does not support per-call values.");

    /// <summary>Projects the query to <typeparamref name="TDestination"/> with the registered map.</summary>
    /// <remarks>Throws <see cref="DeltaMapperException"/> for a member a projection cannot express.</remarks>
    IQueryable<TDestination> ProjectTo<TSource, TDestination>(IQueryable<TSource> source)
        => throw new NotSupportedException("This IMapper implementation does not support ProjectTo.");

    /// <summary>Projects the query to <typeparamref name="TDestination"/>; the source is the element type.</summary>
    IQueryable<TDestination> ProjectTo<TDestination>(IQueryable source)
        => throw new NotSupportedException("This IMapper implementation does not support ProjectTo.");

    /// <summary>Projects the query to <paramref name="destinationType"/>, which is the result's element type.</summary>
    IQueryable ProjectTo(IQueryable source, Type destinationType)
        => throw new NotSupportedException("This IMapper implementation does not support ProjectTo.");

    /// <summary>Returns the cached projection expression of a registered map, for use with a LINQ Select.</summary>
    /// <remarks>Throws <see cref="DeltaMapperException"/> when the map is missing or cannot be projected.</remarks>
    Expression<Func<TSource, TDestination>> GetProjection<TSource, TDestination>()
        => throw new NotSupportedException("This IMapper implementation does not support GetProjection.");

    /// <summary>Returns the projection expression of a registered map for the given types.</summary>
    LambdaExpression GetProjection(Type sourceType, Type destinationType)
        => throw new NotSupportedException("This IMapper implementation does not support GetProjection.");

    /// <summary>Projects the query, binding the map's parameters to <paramref name="parameters"/>.</summary>
    IQueryable<TDestination> ProjectTo<TSource, TDestination>(IQueryable<TSource> source, IReadOnlyDictionary<string, object?> parameters)
        => throw new NotSupportedException("This IMapper implementation does not support ProjectTo.");

    /// <summary>Projects to <typeparamref name="TDestination"/>, inferring the source; binds parameters.</summary>
    IQueryable<TDestination> ProjectTo<TDestination>(IQueryable source, IReadOnlyDictionary<string, object?> parameters)
        => throw new NotSupportedException("This IMapper implementation does not support ProjectTo.");

    /// <summary>Projects to <paramref name="destinationType"/>, binding <paramref name="parameters"/>.</summary>
    IQueryable ProjectTo(IQueryable source, Type destinationType, IReadOnlyDictionary<string, object?> parameters)
        => throw new NotSupportedException("This IMapper implementation does not support ProjectTo.");

    /// <summary>Returns the map's projection with its parameters bound to <paramref name="parameters"/>.</summary>
    Expression<Func<TSource, TDestination>> GetProjection<TSource, TDestination>(IReadOnlyDictionary<string, object?> parameters)
        => throw new NotSupportedException("This IMapper implementation does not support GetProjection.");

    /// <summary>Returns the projection for the types, binding <paramref name="parameters"/>.</summary>
    LambdaExpression GetProjection(Type sourceType, Type destinationType, IReadOnlyDictionary<string, object?> parameters)
        => throw new NotSupportedException("This IMapper implementation does not support GetProjection.");
}
