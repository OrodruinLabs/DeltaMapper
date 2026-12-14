using System.Linq.Expressions;
using System.Runtime.CompilerServices;

namespace DeltaMapper.Runtime;

/// <summary>Turns a stack that is running low on a deep graph into a <see cref="DeltaMapperException"/>.</summary>
/// <remarks>Counts no depth and caps nothing: it asks the runtime whether the thread has room to go deeper.</remarks>
internal static class StackHeadroom
{
    /// <summary>Throws when the thread has too little stack left to map the pair one level deeper.</summary>
    /// <exception cref="DeltaMapperException">The stack is too low; its message names both types.</exception>
    internal static void EnsureForMap(Type sourceType, Type destinationType)
    {
        if (!RuntimeHelpers.TryEnsureSufficientExecutionStack())
            throw TooDeepToMap(sourceType, destinationType);
    }

    /// <summary>Throws when the thread has too little stack left to compare one level deeper.</summary>
    /// <param name="root">The object being patched; its type is read only when the check fails.</param>
    /// <param name="memberPath">The path of the value being compared; its first member names the branch.</param>
    /// <exception cref="DeltaMapperException">The stack is too low; it names the type and the branch.</exception>
    internal static void EnsureForDiff(object root, string memberPath)
    {
        if (!RuntimeHelpers.TryEnsureSufficientExecutionStack())
            throw TooDeepToDiff(root.GetType(), memberPath);
    }

    /// <summary>The check as the first step of a compiled map: it reads no argument and allocates nothing.</summary>
    internal static Expression CheckOf(Type sourceType, Type destinationType)
        => Expression.IfThen(
            Expression.Not(Expression.Call(typeof(RuntimeHelpers), nameof(RuntimeHelpers.TryEnsureSufficientExecutionStack), null)),
            Expression.Throw(Expression.Call(
                typeof(StackHeadroom),
                nameof(TooDeepToMap),
                null,
                Expression.Constant(sourceType, typeof(Type)),
                Expression.Constant(destinationType, typeof(Type)))));

    /// <summary>The exception a compiled map throws; the expression of <see cref="CheckOf"/> calls it.</summary>
    internal static DeltaMapperException TooDeepToMap(Type sourceType, Type destinationType)
        => new(DeepGraphMessage.ForMap(sourceType.Name, destinationType.Name));

    private static DeltaMapperException TooDeepToDiff(Type destinationType, string memberPath)
        => new(DeepGraphMessage.ForDiff(destinationType.Name, RootMember(memberPath)));

    private static string RootMember(string memberPath)
    {
        var end = memberPath.AsSpan().IndexOfAny('.', '[');
        return end < 0 ? memberPath : memberPath[..end];
    }
}
