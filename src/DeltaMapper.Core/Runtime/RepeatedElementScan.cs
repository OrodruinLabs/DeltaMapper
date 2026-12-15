using System.Diagnostics.CodeAnalysis;
using System.Linq.Expressions;

namespace DeltaMapper.Runtime;

/// <summary>What a list copy needs to share one destination between repeats of an element.</summary>
/// <param name="Context">The context the map runs with.</param>
/// <param name="DestinationElement">The type of the destination element.</param>
internal sealed record InListRepeats(Expression Context, Type DestinationElement);

/// <summary>The locals of one list copy loop.</summary>
/// <param name="Items">The source list or array.</param>
/// <param name="Result">The destination being filled.</param>
/// <param name="Index">The position of the element being copied.</param>
/// <param name="Count">The number of elements in the source.</param>
internal sealed record ListLoop(Expression Items, Expression Result, Expression Index, Expression Count);

/// <summary>Finds the element of a list copy whose source object an earlier element already mapped.</summary>
/// <remarks>A short list is scanned by reference; a longer one registers each element in the context's table.</remarks>
[RequiresUnreferencedCode(RuntimeMapMessages.Reflects)]
[RequiresDynamicCode(RuntimeMapMessages.Reflects)]
internal sealed class RepeatedElementScan(InListRepeats repeats, ListLoop loop)
{
    /// <summary>The longest list searched for a repeated element; a longer one uses the context's table.</summary>
    /// <remarks>Small-collection practice: a linear scan of a few references beats a hash lookup for each.</remarks>
    internal const int LongestListScannedForRepeats = 16;

    /// <summary>The element's destination: from the context's table, the earlier twin, or newly mapped.</summary>
    internal Expression Wrap(Expression mapped, ParameterExpression item)
        => Expression.Condition(
            ContextExpressions.TracksAll(repeats.Context),
            mapped,
            Expression.Condition(
                Expression.GreaterThan(loop.Count, Expression.Constant(LongestListScannedForRepeats)),
                MapAndRegister(mapped, item),
                EarlierOrMapped(mapped, item)));

    private Expression MapAndRegister(Expression mapped, ParameterExpression item)
    {
        var value = Expression.Variable(mapped.Type, "mapped");
        return Expression.Block(
            [value],
            Expression.Assign(value, mapped),
            Expression.IfThen(
                Expression.ReferenceNotEqual(item, Expression.Constant(null, item.Type)),
                ContextExpressions.Register(repeats.Context, item, repeats.DestinationElement, value)),
            value);
    }

    private Expression EarlierOrMapped(Expression mapped, ParameterExpression item)
    {
        var earlier = Expression.Variable(typeof(int), "earlier");
        var found = Expression.Label("found");
        var scan = Expression.Loop(
            Expression.IfThenElse(
                Expression.AndAlso(
                    Expression.LessThan(earlier, loop.Index),
                    Expression.ReferenceNotEqual(ElementAt(loop.Items, earlier), item)),
                Expression.PreIncrementAssign(earlier),
                Expression.Break(found)),
            found);
        return Expression.Block(
            mapped.Type,
            [earlier],
            Expression.Assign(earlier, Expression.Constant(0)),
            scan,
            Expression.Condition(Expression.LessThan(earlier, loop.Index), ElementAt(loop.Result, earlier), mapped));
    }

    private static Expression ElementAt(Expression collection, Expression index)
        => collection.Type.IsArray
            ? Expression.ArrayIndex(collection, index)
            : Expression.Property(collection, "Item", index);
}
