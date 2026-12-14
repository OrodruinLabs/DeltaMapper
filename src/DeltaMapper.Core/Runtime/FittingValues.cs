using System.Linq.Expressions;
using System.Reflection;
using static DeltaMapper.Planning.TypeInspection;
using static DeltaMapper.Runtime.BoxedCasts;

namespace DeltaMapper.Runtime;

/// <summary>Expressions that pass a boxed value typed when it fits its target, as reflection would take it.</summary>
internal static class FittingValues
{
    private static readonly ConstructorInfo InvocationExceptionConstructor =
        typeof(TargetInvocationException).GetConstructor([typeof(Exception)])!;

    private static readonly Expression Null = Expression.Constant(null);

    /// <summary>True for a null, or a value of the type itself: a boxed value type must match exactly.</summary>
    internal static Expression Fits(Expression boxed, Type type)
    {
        var typeMatches = type.IsValueType
            ? Expression.TypeEqual(boxed, Nullable.GetUnderlyingType(type) ?? type)
            : Expression.TypeIs(boxed, type);
        return Expression.OrElse(Expression.ReferenceEqual(boxed, Null), typeMatches);
    }

    /// <summary>The value as <paramref name="type"/>; a null becomes the default of a non-nullable struct.</summary>
    internal static Expression As(Expression value, Type type)
    {
        if (value.Type == type)
            return value;

        var cast = CastValue(value, type);
        return IsNonNullableValueType(type)
            ? Expression.Condition(Expression.ReferenceEqual(value, Null), Expression.Default(type), cast)
            : cast;
    }

    /// <summary>Throws a <see cref="TargetInvocationException"/> for a failure in the call.</summary>
    internal static Expression WrappingExceptions(Expression call)
    {
        var failure = Expression.Parameter(typeof(Exception), "failure");
        var wrapped = Expression.New(InvocationExceptionConstructor, failure);
        return Expression.TryCatch(call, Expression.Catch(failure, Expression.Throw(wrapped, call.Type)));
    }
}
