using System.Diagnostics.CodeAnalysis;
using System.Linq.Expressions;
using System.Reflection;
using static DeltaMapper.Runtime.FittingValues;

namespace DeltaMapper.Runtime;

/// <summary>Builds the call that creates a constructor-built destination.</summary>
/// <remarks>The call is typed when every argument fits; any other goes through reflection, as on 1.3.1.</remarks>
[RequiresUnreferencedCode(RuntimeMapMessages.Reflects)]
[RequiresDynamicCode(RuntimeMapMessages.Reflects)]
internal static class ConstructorCallExpression
{
    private static readonly MethodInfo InvokeConstructor =
        typeof(ConstructorInfo).GetMethod(nameof(ConstructorInfo.Invoke), [typeof(object[])])!;

    /// <summary>True when a value can be passed typed: not a by-ref, pointer, function pointer or ref struct.</summary>
    internal static bool CanBeTyped(Type parameterType)
        => !parameterType.IsByRef && !parameterType.IsByRefLike
           && !parameterType.IsPointer && !parameterType.IsFunctionPointer;

    /// <summary>Creates the destination, boxed, from <paramref name="arguments"/>, one per parameter.</summary>
    /// <remarks>An argument typed as its parameter is passed as it is; an object is checked to fit it first.</remarks>
    internal static Expression Create(ConstructorInfo constructor, IReadOnlyList<Expression> arguments)
    {
        var parameterTypes = constructor.GetParameters().Select(p => p.ParameterType).ToArray();
        if (!CanBeCalledTyped(constructor, parameterTypes))
            return Reflected(constructor, arguments);

        var typed = Expression.Convert(
            WrappingExceptions(Expression.New(constructor, arguments.Zip(parameterTypes, As))),
            typeof(object));
        var fits = arguments.Zip(parameterTypes)
            .Where(pair => pair.First.Type != pair.Second)
            .Select(pair => Fits(pair.First, pair.Second))
            .ToArray();
        if (fits.Length == 0)
            return typed;

        var allFit = fits.Aggregate((a, b) => Expression.AndAlso(a, b));
        return Expression.Condition(allFit, typed, Reflected(constructor, arguments));
    }

    /// <summary>True when the type is concrete and every parameter can be typed.</summary>
    /// <remarks>An abstract type has no typed call to compile; <c>Invoke</c> reports it when the map runs.</remarks>
    private static bool CanBeCalledTyped(ConstructorInfo constructor, IEnumerable<Type> parameterTypes)
        => constructor.DeclaringType is { IsAbstract: false } && parameterTypes.All(CanBeTyped);

    /// <summary>The call through <c>ConstructorInfo.Invoke</c>, which converts each argument as 1.3.1 did.</summary>
    private static Expression Reflected(ConstructorInfo constructor, IEnumerable<Expression> arguments)
        => Expression.Call(
            Expression.Constant(constructor),
            InvokeConstructor,
            Expression.NewArrayInit(typeof(object), arguments.Select(a => Expression.Convert(a, typeof(object)))));
}
