using System.Diagnostics.CodeAnalysis;
using System.Linq.Expressions;

namespace DeltaMapper.Projection;

/// <summary>Recognises <see cref="ProjectionParameter.Of{T}"/> calls in expression trees.</summary>
internal static class ProjectionParameterMarker
{
    private static readonly System.Reflection.MethodInfo OfDefinition =
        typeof(ProjectionParameter).GetMethod(nameof(ProjectionParameter.Of))!;

    internal static bool IsMarker(MethodCallExpression call)
        => call.Method.IsGenericMethod && call.Method.GetGenericMethodDefinition() == OfDefinition;

    /// <summary>The marker's name and type; false when the name is not a constant string.</summary>
    internal static bool TryRead(MethodCallExpression marker, [NotNullWhen(true)] out string? name, out Type type)
    {
        name = (marker.Arguments[0] as ConstantExpression)?.Value as string;
        type = marker.Method.GetGenericArguments()[0];
        return name is not null;
    }

    /// <summary>The marker's name and type; throws on a name that is not a constant string.</summary>
    internal static (string Name, Type Type) Read(MethodCallExpression marker)
        => TryRead(marker, out var name, out var type)
            ? (name, type)
            : throw new DeltaMapperException(
                "ProjectionParameter.Of needs a constant string name, so the projection can be built once: " + marker);
}
