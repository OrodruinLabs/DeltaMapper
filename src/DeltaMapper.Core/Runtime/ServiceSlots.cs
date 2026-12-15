using DeltaMapper.Configuration.Strict;
using DeltaMapper.Planning;

namespace DeltaMapper.Runtime;

/// <summary>The service types the maps use, each with the slot where a call keeps its instance.</summary>
/// <remarks>Slots follow the order the maps first use a type; every member that uses a type shares its slot.</remarks>
internal sealed class ServiceSlots
{
    /// <summary>The slots of a configuration whose maps use no service.</summary>
    internal static readonly ServiceSlots None = new([]);

    private readonly Type[] _types;

    private ServiceSlots(Type[] types) => _types = types;

    /// <summary>The service types of the members the plans map through a resolver or a converter.</summary>
    internal static ServiceSlots In(IEnumerable<TypeMapPlan> plans)
        => new([.. plans
            .SelectMany(plan => plan.Members)
            .Select(member => member.ServiceType)
            .OfType<Type>()
            .Distinct()]);

    /// <summary>The service types, in slot order.</summary>
    internal IReadOnlyList<Type> Types => _types;

    /// <summary>The number of service types, which is also the length of a call's instance array.</summary>
    internal int Count => _types.Length;

    /// <summary>The slot of the service type; a type the maps do not use is an error found at build time.</summary>
    internal int SlotOf(Type serviceType)
    {
        var slot = Array.IndexOf(_types, serviceType);
        return slot >= 0
            ? slot
            : throw new DeltaMapperException(
                $"{TypeDisplay.Name(serviceType)} is not a service of the configured maps. " +
                "Please report this with the map that names it.");
    }
}
