namespace DeltaMapper.Configuration.Strict;

/// <summary>Type names as C# writes them, for the strict rules' messages.</summary>
internal static class TypeDisplay
{
    /// <summary>The simple name, with generic arguments in angle brackets: <c>Wrapper&lt;Order&gt;</c>.</summary>
    internal static string Name(Type type)
        => type.IsGenericType
            ? $"{type.Name[..type.Name.IndexOf('`')]}<{string.Join(", ", type.GetGenericArguments().Select(Name))}>"
            : type.Name;
}
