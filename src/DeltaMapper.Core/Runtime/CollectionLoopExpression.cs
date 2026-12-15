using System.Diagnostics.CodeAnalysis;
using System.Collections;
using System.Linq.Expressions;

namespace DeltaMapper.Runtime;

/// <summary>Builds a typed loop that copies a <c>List&lt;T&gt;</c> or <c>T[]</c> into a new list or array.</summary>
/// <remarks>The typed twin of <see cref="CollectionMaterializer.MapCollection"/>, with no buffer.</remarks>
[RequiresUnreferencedCode(RuntimeMapMessages.Reflects)]
[RequiresDynamicCode(RuntimeMapMessages.Reflects)]
internal static class CollectionLoopExpression
{
    /// <summary>The new collection, each element mapped by <paramref name="mapElement"/> from a loop local.</summary>
    /// <remarks>A null source gives null; a list is walked by its enumerator, so a change mid-copy throws.</remarks>
    internal static Expression Copy(
        Expression source,
        Type destinationType,
        Func<Expression, Expression> mapElement,
        InListRepeats? repeats = null)
    {
        var items = Expression.Variable(source.Type, "items");
        var count = Expression.Variable(typeof(int), "count");
        var index = Expression.Variable(typeof(int), "i");
        var result = Expression.Variable(destinationType, "copy");
        var walk = ItemWalk.Of(items, index, count);
        var item = Expression.Variable(walk.Current.Type, "item");
        var done = Expression.Label("done");
        var mapped = mapElement(item);
        var element = repeats == null
            ? mapped
            : new RepeatedElementScan(repeats, new ListLoop(items, result, index, count)).Wrap(mapped, item);

        var loop = Expression.Loop(
            Expression.IfThenElse(
                walk.HasNext,
                Expression.Block(
                    [item],
                    Expression.Assign(item, walk.Current),
                    Store(result, index, element),
                    Expression.PreIncrementAssign(index)),
                Expression.Break(done)),
            done);

        List<Expression> body =
        [
            Expression.Assign(count, walk.Count),
            Expression.Assign(result, CreateEmpty(destinationType, count)),
            Expression.Assign(index, Expression.Constant(0)),
            .. walk.Start,
            loop,
            result,
        ];
        var copy = Expression.Block(destinationType, [count, index, result, .. walk.Locals], body);

        return Expression.Block(
            destinationType,
            [items],
            Expression.Assign(items, source),
            Expression.Condition(
                Expression.ReferenceEqual(items, Expression.Constant(null, source.Type)),
                Expression.Constant(null, destinationType),
                copy));
    }

    private static Expression Store(ParameterExpression result, Expression index, Expression element)
        => result.Type.IsArray
            ? Expression.Assign(Expression.ArrayAccess(result, index), element)
            : Expression.Call(result, nameof(List<>.Add), null, element);

    private static Expression CreateEmpty(Type collectionType, Expression count)
    {
        if (collectionType.IsArray)
            return Expression.NewArrayBounds(collectionType.GetElementType()!, count);

        var capacityConstructor = collectionType.GetConstructor([typeof(int)])
            ?? throw new InvalidOperationException($"'{collectionType}' has no constructor taking a capacity.");
        return Expression.New(capacityConstructor, count);
    }

    /// <summary>How the loop walks the source: an array by index, a list by its enumerator.</summary>
    [RequiresUnreferencedCode(RuntimeMapMessages.Reflects)]
    [RequiresDynamicCode(RuntimeMapMessages.Reflects)]
    private sealed record ItemWalk(
        Expression Count,
        Expression HasNext,
        Expression Current,
        IReadOnlyList<Expression> Start,
        IReadOnlyList<ParameterExpression> Locals)
    {
        internal static ItemWalk Of(ParameterExpression items, Expression index, Expression count)
        {
            if (items.Type.IsArray)
                return new ItemWalk(
                    Expression.ArrayLength(items),
                    Expression.LessThan(index, count),
                    Expression.ArrayIndex(items, index),
                    [],
                    []);

            var getEnumerator = Expression.Call(items, nameof(List<>.GetEnumerator), null);
            var enumerator = Expression.Variable(getEnumerator.Type, "enumerator");
            return new ItemWalk(
                Expression.Property(items, nameof(List<>.Count)),
                Expression.Call(enumerator, nameof(IEnumerator.MoveNext), null),
                Expression.Property(enumerator, nameof(IEnumerator<>.Current)),
                [Expression.Assign(enumerator, getEnumerator)],
                [enumerator]);
        }
    }
}
