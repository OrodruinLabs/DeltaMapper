using System.Diagnostics.CodeAnalysis;
using System.Linq.Expressions;

namespace DeltaMapper.Runtime;

/// <summary>The calls a compiled map makes on the <see cref="MapperContext"/> that tracks mapped objects.</summary>
[RequiresUnreferencedCode(RuntimeMapMessages.Reflects)]
[RequiresDynamicCode(RuntimeMapMessages.Reflects)]
internal static class ContextExpressions
{
    /// <summary>Reads whether the context records every map.</summary>
    internal static MemberExpression TracksAll(Expression context)
        => Expression.Property(context, nameof(MapperContext.TracksAll));

    /// <summary>Records <paramref name="destination"/> as the object built for <paramref name="source"/>.</summary>
    internal static MethodCallExpression Register(
        Expression context, Expression source, Type destinationType, Expression destination)
        => Expression.Call(context, nameof(MapperContext.Register), null,
            source, Expression.Constant(destinationType, typeof(Type)), destination);
}
