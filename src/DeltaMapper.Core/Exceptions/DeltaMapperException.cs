using DeltaMapper.Configuration.Strict;

namespace DeltaMapper;

/// <summary>Thrown when a mapping operation fails; includes the source type, destination type and a hint.</summary>
public sealed class DeltaMapperException : Exception
{
    /// <summary>Creates a new DeltaMapperException with the specified message.</summary>
    public DeltaMapperException(string message) : base(message) { }

    /// <summary>Creates a new DeltaMapperException with the specified message and inner exception.</summary>
    public DeltaMapperException(string message, Exception innerException) : base(message, innerException) { }

    /// <summary>Creates an exception for when no mapping is registered between source and destination types.</summary>
    public static DeltaMapperException ForMissingMapping(Type sourceType, Type destinationType)
    {
        var source = TypeDisplay.Name(sourceType);
        var destination = TypeDisplay.Name(destinationType);
        return new($"No mapping registered from '{source}' to '{destination}'. " +
                   $"Register a mapping in a Profile using CreateMap<{source}, {destination}>().");
    }
}
