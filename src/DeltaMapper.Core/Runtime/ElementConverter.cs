using DeltaMapper.Configuration.Strict;
using DeltaMapper.Planning;

namespace DeltaMapper.Runtime;

/// <summary>Converts an item or a value by a converter or a simple conversion, if no map serves.</summary>
internal sealed class ElementConverter(ValueResolver convert, string member, Type destination)
{
    private readonly bool _refusesNull = TypeInspection.IsNonNullableValueType(destination);

    /// <summary>The converted item; a null stays null, and is an error where the destination holds no null.</summary>
    internal object? Convert(object? item, MapperContext ctx)
    {
        if (item != null)
            return convert(item, ctx);

        return _refusesNull ? throw NullElement(member, destination) : null;
    }

    /// <summary>The error for a null item of a member whose items hold no null.</summary>
    internal static DeltaMapperException NullElement(string member, Type destination)
        => new(MappingMessage.ValueNotMappable(
            member, $"A null element cannot map to non-nullable type '{TypeDisplay.Name(destination)}'."));
}
