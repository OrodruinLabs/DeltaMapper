using System.Linq.Expressions;

namespace DeltaMapper;

/// <summary>Options for configuring how a specific destination member is mapped.</summary>
public interface IMemberOptions<TSrc>
{
    /// <summary>Map this member using a custom expression.</summary>
    void MapFrom<TResult>(Expression<Func<TSrc, TResult>> resolver);

    /// <summary>Map this member with a resolver the mapper takes from its service provider.</summary>
    /// <typeparam name="TResolver">The resolver; the provider must be able to build it.</typeparam>
    /// <typeparam name="TMember">The type the resolver returns.</typeparam>
    /// <remarks>One instance serves a root call; <c>ProjectTo</c> does not support a resolver member.</remarks>
    void MapFrom<TResolver, TMember>() where TResolver : class, IMemberResolver<TSrc, TMember>
        => throw new NotSupportedException("This IMemberOptions implementation does not support resolvers.");

    /// <summary>Ignore this destination member (do not map it).</summary>
    void Ignore();

    /// <summary>Use the specified value when the source value is null.</summary>
    /// <param name="value">The substitute; null applies no substitute.</param>
    void NullSubstitute(object? value);

    /// <summary>Only map this member when the condition is true.</summary>
    void Condition(Expression<Func<TSrc, bool>> predicate);

    /// <summary>Lets this member take a null source value although its map skips null source members.</summary>
    void AllowNull()
        => throw new NotSupportedException("This IMemberOptions implementation does not support AllowNull.");
}
