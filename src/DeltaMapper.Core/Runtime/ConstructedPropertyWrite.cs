using System.Linq.Expressions;
using System.Reflection;
using static DeltaMapper.Runtime.FittingValues;

namespace DeltaMapper.Runtime;

/// <summary>Builds the write of one property of a constructor-built destination, which may be init-only.</summary>
/// <remarks>The write is typed when the value fits, else <c>SetValue</c> on the boxed destination.</remarks>
internal static class ConstructedPropertyWrite
{
    private static readonly MethodInfo SetPropertyValue =
        typeof(PropertyInfo).GetMethod(nameof(PropertyInfo.SetValue), [typeof(object), typeof(object)])!;

    /// <summary>Sets <paramref name="member"/> of the destination to <paramref name="value"/>, read first.</summary>
    internal static Expression Create(Expression boxedDestination, MemberExpression member, Expression value)
    {
        var read = Expression.Variable(value.Type, "read");
        Expression typedWrite = WrappingExceptions(Expression.Assign(member, As(read, member.Type)));
        Expression write = read.Type == member.Type
            ? typedWrite
            : Expression.IfThenElse(
                Fits(read, member.Type),
                typedWrite,
                Expression.Call(Expression.Constant(member.Member), SetPropertyValue, boxedDestination, read));
        return Expression.Block([read], Expression.Assign(read, value), write);
    }
}
