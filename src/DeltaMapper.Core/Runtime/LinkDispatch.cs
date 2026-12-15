using System.Diagnostics.CodeAnalysis;
using System.Linq.Expressions;
using DeltaMapper.Planning;

namespace DeltaMapper.Runtime;

/// <summary>Makes the map of a base pair run the map of the linked derived pair that fits the instance.</summary>
/// <remarks>A derived pair that links further pairs dispatches in turn, so a grandchild reaches its own map.</remarks>
[RequiresUnreferencedCode(RuntimeMapMessages.Reflects)]
[RequiresDynamicCode(RuntimeMapMessages.Reflects)]
internal static class LinkDispatch
{
    /// <summary>The map as it is when the plan has no link; else it hands a derived instance to its own map.</summary>
    /// <remarks>An exact instance runs the body; any other type is tried against the links, nearest first.</remarks>
    internal static Expression<Func<object, object?, MapperContext, object>> Wrap(
        TypeMapPlan plan,
        Expression<Func<object, object?, MapperContext, object>> body,
        IReadOnlyDictionary<(Type, Type), CompiledMap> maps)
    {
        if (plan.Links.Count == 0)
            return body;

        var (source, existing, context) = (body.Parameters[0], body.Parameters[1], body.Parameters[2]);
        var done = Expression.Label(typeof(object));
        var derivedLinks = plan.Links.Select(link => Expression.IfThen(
            Applies(link, source, existing),
            Expression.Return(done, Expression.Call(
                Expression.Constant(maps[link]), nameof(CompiledMap.Execute), null, source, existing, context))));
        var isNotExact = Expression.ReferenceNotEqual(
            Expression.Call(source, nameof(GetType), null), Expression.Constant(plan.SourceType, typeof(Type)));

        return Expression.Lambda<Func<object, object?, MapperContext, object>>(
            Expression.Block(
                Expression.IfThen(isNotExact, Expression.Block(derivedLinks)),
                Expression.Label(done, body.Body)),
            body.Parameters);
    }

    /// <summary>True when the source is the derived type and a passed destination is the derived one.</summary>
    /// <remarks>A base destination passed in is filled by the base map, which a derived map cannot fill.</remarks>
    private static Expression Applies((Type Source, Type Destination) link, Expression source, Expression existing)
        => Expression.AndAlso(
            Expression.TypeIs(source, link.Source),
            Expression.OrElse(
                Expression.ReferenceEqual(existing, Expression.Constant(null)),
                Expression.TypeIs(existing, link.Destination)));
}
