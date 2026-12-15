namespace DeltaMapper.Configuration.Strict;

/// <summary>Type names as C# writes them, for the strict rules' messages.</summary>
internal static class TypeDisplay
{
    /// <summary>The simple name, generic arguments in angle brackets, a nullable with a question mark.</summary>
    /// <remarks>A type nested in a generic type is written after it: <c>Outer&lt;A&gt;.Inner&lt;B&gt;</c>.</remarks>
    internal static string Name(Type type)
        => type switch
        {
            _ when type.GetElementType() is { } element => $"{Name(element)}{ElementSuffix(type)}",
            _ when Nullable.GetUnderlyingType(type) is { } underlying => $"{Name(underlying)}?",
            _ => Qualified(type, type.GetGenericArguments())
        };

    /// <summary>The name as <see cref="Name"/> writes it; a question mark for a type that is not known.</summary>
    internal static string NameOrUnknown(Type? type) => type == null ? "?" : Name(type);

    /// <summary>The brackets, ampersand or asterisk of an array, by-ref or pointer type.</summary>
    private static string ElementSuffix(Type type)
        => type switch
        {
            { IsArray: true } => $"[{new string(',', type.GetArrayRank() - 1)}]",
            { IsByRef: true } => "&",
            _ => "*"
        };

    /// <summary>The type's name after its generic declaring type; the type takes the last arguments.</summary>
    private static string Qualified(Type type, Type[] allArguments)
    {
        var ownCount = OwnArgumentCount(type);
        var outerCount = allArguments.Length - ownCount;
        var outer = type.DeclaringType is { IsGenericType: true } declaring
            ? $"{Qualified(declaring, allArguments[..outerCount])}."
            : "";
        if (ownCount == 0)
            return $"{outer}{type.Name}";

        var arguments = string.Join(", ", allArguments[outerCount..].Select(Name));
        return $"{outer}{type.Name[..type.Name.IndexOf('`')]}<{arguments}>";
    }

    /// <summary>How many generic arguments the type declares itself, apart from those of its declaring types.</summary>
    private static int OwnArgumentCount(Type type)
    {
        var backtick = type.Name.IndexOf('`');
        return backtick < 0 ? 0 : int.Parse(type.Name[(backtick + 1)..]);
    }
}
