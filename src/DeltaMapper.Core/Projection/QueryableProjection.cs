using System.Diagnostics.CodeAnalysis;
using DeltaMapper.Runtime;
using System.Linq.Expressions;

namespace DeltaMapper.Projection;

/// <summary>Applies a projection lambda to an <see cref="IQueryable"/> with a runtime element type.</summary>
[RequiresUnreferencedCode(RuntimeMapMessages.Reflects)]
[RequiresDynamicCode(RuntimeMapMessages.Reflects)]
internal static class QueryableProjection
{
    internal static IQueryable Select(IQueryable source, LambdaExpression projection)
    {
        var call = Expression.Call(
            typeof(Queryable),
            nameof(Queryable.Select),
            [source.ElementType, projection.ReturnType],
            source.Expression,
            Expression.Quote(projection));
        return source.Provider.CreateQuery(call);
    }
}
