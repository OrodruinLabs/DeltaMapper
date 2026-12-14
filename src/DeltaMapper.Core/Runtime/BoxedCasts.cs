using System.Linq.Expressions;
using static DeltaMapper.Planning.TypeInspection;

namespace DeltaMapper.Runtime;

/// <summary>Expressions that turn a boxed value or destination back into its declared type.</summary>
internal static class BoxedCasts
{
    /// <summary>Casts a boxed member value to its type; Convert, not Unbox, for a nullable so null survives.</summary>
    internal static Expression CastValue(Expression boxed, Type memberType)
        => IsNonNullableValueType(memberType) ? Expression.Unbox(boxed, memberType) : Expression.Convert(boxed, memberType);

    /// <summary>True when <see cref="CastValue"/> accepts the boxed value; the runtime decides.</summary>
    internal static bool Accepts(object value, Type memberType)
    {
        var boxed = Expression.Parameter(typeof(object), "boxed");
        var cast = Expression.Lambda<Func<object, object?>>(Expression.Convert(CastValue(boxed, memberType), typeof(object)), boxed);
        try
        {
            cast.Compile()(value);
            return true;
        }
        catch (InvalidCastException)
        {
            return false;
        }
    }

    /// <summary>Casts a boxed destination; a struct is unboxed by address, so writes land in the box.</summary>
    internal static Expression CastDestination(Expression boxed, Type declaringType)
        => declaringType.IsValueType ? Expression.Unbox(boxed, declaringType) : Expression.Convert(boxed, declaringType);
}
