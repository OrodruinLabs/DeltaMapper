using System.Collections.Concurrent;
using DeltaMapper.Runtime;

namespace DeltaMapper.Configuration;

/// <summary>Remembers, for one interface member, which map serves each instance type it has held.</summary>
/// <remarks>The choices are dropped when the generated registry is written, as a write can change them.</remarks>
internal sealed class InstanceMapChoice
{
    private readonly Type _declared;
    private readonly Type _destination;
    // Last writer wins: a stale generation that overwrites a newer one is rebuilt by the next call's mismatch.
    private Generation? _current;

    internal InstanceMapChoice(Type declared, Type destination)
    {
        _declared = declared;
        _destination = destination;
    }

    /// <summary>The type whose map serves the instance type; null when none does.</summary>
    internal Type? For(Type instanceType, MapperConfiguration config)
        => CurrentGeneration().Choices.GetOrAdd(
            instanceType,
            // GetOrAdd can run this twice for one type, so SelectMapSource must stay side-effect free.
            static (type, state) => state.Config.SelectMapSource(state.Declared, state.Destination).For(type),
            (Config: config, Declared: _declared, Destination: _destination));

    private Generation CurrentGeneration()
    {
        // Read before any choice is computed: a write during the computation leaves the choices tagged stale.
        var writeGeneration = GeneratedMapRegistry.WriteGeneration;
        var current = _current;
        if (current != null && current.WriteGeneration == writeGeneration)
            return current;

        return _current = new Generation(writeGeneration);
    }

    private sealed class Generation(int writeGeneration)
    {
        internal int WriteGeneration { get; } = writeGeneration;

        internal ConcurrentDictionary<Type, Type?> Choices { get; } = new();
    }
}
