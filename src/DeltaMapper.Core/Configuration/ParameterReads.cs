using System.Diagnostics.CodeAnalysis;
using System.Linq.Expressions;
using System.Reflection;
using DeltaMapper.Projection;
using DeltaMapper.Runtime;

namespace DeltaMapper.Configuration;

/// <summary>Compiles a lambda that reads <see cref="ProjectionParameter.Of{T}"/> against the call's context.</summary>
internal static class ParameterReads
{
    private static readonly MethodInfo ParameterOfContext =
        typeof(MapperContext).GetMethod(nameof(MapperContext.Parameter), BindingFlags.Instance | BindingFlags.NonPublic)!;

    /// <summary>The lambda with each parameter read taken from a context it receives; null if none.</summary>
    /// <remarks>A read with a non-constant name stays as it is and throws when the call runs, as in 1.5.0.</remarks>
    internal static Func<TSource, MapperContext, TResult>? CompileAgainstContext<TSource, TResult>(
        Expression<Func<TSource, TResult>> lambda)
    {
        var context = Expression.Parameter(typeof(MapperContext), "context");
        var reader = new ContextReader(context);
        var body = reader.Visit(lambda.Body);
        return reader.ReadsParameters
            ? Expression.Lambda<Func<TSource, MapperContext, TResult>>(body, lambda.Parameters[0], context).Compile()
            : null;
    }

    private sealed class ContextReader(ParameterExpression context) : ExpressionVisitor
    {
        public bool ReadsParameters { get; private set; }

        [UnconditionalSuppressMessage("Trimming", "IL2060", Justification = RuntimeMapMessages.ReachedOnlyForCreateMap)]
        [UnconditionalSuppressMessage("AOT", "IL3050", Justification = RuntimeMapMessages.ReachedOnlyForCreateMap)]
        protected override Expression VisitMethodCall(MethodCallExpression node)
        {
            if (!ProjectionParameterMarker.IsMarker(node) || !ProjectionParameterMarker.TryRead(node, out var name, out var type))
                return base.VisitMethodCall(node);

            ReadsParameters = true;
            return Expression.Call(context, ParameterOfContext.MakeGenericMethod(type), Expression.Constant(name));
        }
    }
}
