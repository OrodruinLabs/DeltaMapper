using DeltaMapper.Configuration.Strict;

namespace DeltaMapper.Projection;

/// <summary>What a supplied parameter value must be, and the errors for a value that is missing or wrong.</summary>
internal static class ProjectionParameterValue
{
    /// <summary>True when <paramref name="value"/> can be a parameter of type <typeparamref name="T"/>.</summary>
    /// <remarks>An instance of the type, or null for a type that can hold null.</remarks>
    internal static bool Fits<T>(object? value) => value is T || (value is null && default(T) is null);

    /// <summary>The error for a parameter the caller did not supply; it names the parameter, never a value.</summary>
    internal static DeltaMapperException Missing(string owner, string name, Type type)
        => new($"{owner} needs the parameter '{name}' ({TypeDisplay.Name(type)}); supply it.");

    /// <summary>The error for a value of another type; it names the value's type, never the value.</summary>
    internal static DeltaMapperException Mistyped(string owner, string name, Type type, object? value)
        => new($"{owner} needs the parameter '{name}' ({TypeDisplay.Name(type)}), " +
               $"but the value is {(value is null ? "null" : "a " + TypeDisplay.Name(value.GetType()))}.");
}
