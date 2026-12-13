using System.Linq.Expressions;

namespace DeltaMapper;

/// <summary>
/// Fluent interface for configuring a mapping between TSrc and TDst.
/// </summary>
public interface IMappingExpression<TSrc, TDst>
{
    /// <summary>
    /// Configure a specific destination member.
    /// </summary>
    IMappingExpression<TSrc, TDst> ForMember<TMember>(
        Expression<Func<TDst, TMember>> destinationMember,
        Action<IMemberOptions<TSrc>> options);

    /// <summary>
    /// Execute an action before mapping properties.
    /// </summary>
    IMappingExpression<TSrc, TDst> BeforeMap(Action<TSrc, TDst> beforeAction);

    /// <summary>
    /// Execute an action after mapping properties.
    /// </summary>
    IMappingExpression<TSrc, TDst> AfterMap(Action<TSrc, TDst> afterAction);

    /// <summary>
    /// Specify a custom factory to construct the destination object.
    /// Useful for DDD entities with private constructors and static factory methods.
    /// </summary>
    IMappingExpression<TSrc, TDst> ConstructUsing(Func<TSrc, TDst> factory);

    /// <summary>
    /// Automatically register the reverse mapping (TDst to TSrc) using convention matching.
    /// </summary>
    IMappingExpression<TSrc, TDst> ReverseMap();

    /// <summary>
    /// Lets the members of the given source members fill destination members by name, as if they were
    /// the source's own (for example a command built from an envelope's <c>Body</c>).
    /// A destination member that both an included member and another source (the source's own property,
    /// flattening or unflattening, or another included member) could fill makes the configuration fail to
    /// build until ForMember states which one is meant; so does a member configured by more than one
    /// ForMember call on this map. Unflattening reads the source's own members only.
    /// Each argument must be a member read straight off the source (<c>s =&gt; s.Body</c>) whose type
    /// is an object, not a string, primitive, enum or collection. Including a member twice has no effect.
    /// </summary>
    IMappingExpression<TSrc, TDst> IncludeMembers(params Expression<Func<TSrc, object?>>[] members)
        => throw new NotSupportedException("This IMappingExpression implementation does not support IncludeMembers.");
}
