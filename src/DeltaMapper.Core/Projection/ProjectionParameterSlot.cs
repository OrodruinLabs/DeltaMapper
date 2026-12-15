using System.Diagnostics.CodeAnalysis;
using DeltaMapper.Runtime;
using System.Linq.Expressions;

namespace DeltaMapper.Projection;

/// <summary>One named parameter of a map: its type, its template placeholder, a fresh holder per call.</summary>
[RequiresUnreferencedCode(RuntimeMapMessages.Reflects)]
[RequiresDynamicCode(RuntimeMapMessages.Reflects)]
internal abstract class ProjectionParameterSlot(string name, Type type)
{
    public string Name { get; } = name;

    public Type Type { get; } = type;

    /// <summary>The constant the template holds in the parameter's place; each call swaps it for a fresh one.</summary>
    public abstract ConstantExpression Placeholder { get; }

    /// <summary>The template's read of the parameter: a member access on the placeholder.</summary>
    public Expression Read() => Expression.Property(Placeholder, nameof(ProjectionParameterHolder<int>.Value));

    /// <summary>A fresh holder carrying <paramref name="value"/>; false when it is not a <see cref="Type"/>.</summary>
    public abstract bool TryBind(object? value, [NotNullWhen(true)] out ConstantExpression? holder);

    /// <summary>Creates the slot for <paramref name="type"/>; runs once per parameter, at build.</summary>
    public static ProjectionParameterSlot Create(string name, Type type)
        => (ProjectionParameterSlot)Activator.CreateInstance(typeof(ProjectionParameterSlot<>).MakeGenericType(type), name)!;
}

/// <summary>The typed slot: the factory is a plain cast and constructor, with no reflection per call.</summary>
[RequiresUnreferencedCode(RuntimeMapMessages.Reflects)]
[RequiresDynamicCode(RuntimeMapMessages.Reflects)]
internal sealed class ProjectionParameterSlot<T>(string name) : ProjectionParameterSlot(name, typeof(T))
{
    public override ConstantExpression Placeholder { get; } = Expression.Constant(new ProjectionParameterHolder<T>(default));

    public override bool TryBind(object? value, [NotNullWhen(true)] out ConstantExpression? holder)
    {
        var isNullForNullable = value is null && default(T) is null;
        if (value is not T && !isNullForNullable)
        {
            holder = null;
            return false;
        }

        holder = Expression.Constant(new ProjectionParameterHolder<T>(value is T typed ? typed : default));
        return true;
    }
}
