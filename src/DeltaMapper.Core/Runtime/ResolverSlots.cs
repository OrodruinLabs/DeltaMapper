using DeltaMapper.Configuration.Strict;
using DeltaMapper.Planning;

namespace DeltaMapper.Runtime;

/// <summary>The resolver types the maps use, each with the slot where a call keeps its instance.</summary>
/// <remarks>Slots follow the order the maps first use a type; every member that uses a type shares its slot.</remarks>
internal sealed class ResolverSlots
{
    /// <summary>The slots of a configuration whose maps use no resolver.</summary>
    internal static readonly ResolverSlots None = new([]);

    private readonly Type[] _types;

    private ResolverSlots(Type[] types) => _types = types;

    /// <summary>The resolver types of the members the plans map through a resolver.</summary>
    internal static ResolverSlots In(IEnumerable<TypeMapPlan> plans)
        => new([.. plans
            .SelectMany(plan => plan.Members)
            .Select(member => member.ResolverType)
            .OfType<Type>()
            .Distinct()]);

    /// <summary>The resolver types, in slot order.</summary>
    internal IReadOnlyList<Type> Types => _types;

    /// <summary>The number of resolver types, which is also the length of a call's instance array.</summary>
    internal int Count => _types.Length;

    /// <summary>The slot of the resolver type; a type the maps do not use is an error found at build time.</summary>
    internal int SlotOf(Type resolverType)
    {
        var slot = Array.IndexOf(_types, resolverType);
        return slot >= 0
            ? slot
            : throw new DeltaMapperException(
                $"{TypeDisplay.Name(resolverType)} is not a resolver of the configured maps. " +
                "Please report this with the map that names it.");
    }
}
