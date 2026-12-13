namespace DeltaMapper.Configuration;

/// <summary>Picks the type whose map serves a value held as a declared type, for one destination.</summary>
internal readonly struct MapSourceSelector
{
    private readonly MapperConfiguration _config;
    private readonly bool _byInstance;

    internal MapSourceSelector(MapperConfiguration config, Type declared, Type destination, bool byInstance)
    {
        _config = config;
        Declared = declared;
        Destination = destination;
        _byInstance = byInstance;
    }

    /// <summary>The type the value is held as.</summary>
    internal Type Declared { get; }

    /// <summary>The type the value maps to.</summary>
    internal Type Destination { get; }

    /// <summary>The declared type, or for an interface with no map of its own the instance's; null when none.</summary>
    internal Type? For(Type instanceType)
        => _byInstance ? _config.InstanceMapSource(Declared, instanceType, Destination) : Declared;
}
