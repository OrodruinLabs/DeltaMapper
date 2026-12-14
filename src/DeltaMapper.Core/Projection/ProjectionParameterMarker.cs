using System.Linq.Expressions;

namespace DeltaMapper.Projection;

/// <summary>Recognises <see cref="ProjectionParameter.Of{T}"/> calls in expression trees.</summary>
internal static class ProjectionParameterMarker
{
    private static readonly System.Reflection.MethodInfo OfDefinition =
        typeof(ProjectionParameter).GetMethod(nameof(ProjectionParameter.Of))!;

    internal static bool IsMarker(MethodCallExpression call)
        => call.Method.IsGenericMethod && call.Method.GetGenericMethodDefinition() == OfDefinition;

    /// <summary>The marker's name and type; throws on a name that is not a constant string.</summary>
    internal static (string Name, Type Type) Read(MethodCallExpression marker)
        => (marker.Arguments[0] as ConstantExpression)?.Value is string name
            ? (name, marker.Method.GetGenericArguments()[0])
            : throw new DeltaMapperException(
                "ProjectionParameter.Of needs a constant string name, so the projection can be built once: " + marker);
}
