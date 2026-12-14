using DeltaMapper.Planning;

namespace DeltaMapper.Configuration;

/// <summary>What the opt-in validation rules read: the resolved plans and the build's registration record.</summary>
internal sealed record StrictInput(
    IReadOnlyList<TypeMapPlan> Plans,
    IReadOnlyList<DuplicateRegistration> DuplicateRegistrations)
{
    internal static StrictInput Empty { get; } = new([], []);
}

/// <summary>A source and destination pair registered more than once, with the profile of each registration.</summary>
internal sealed record DuplicateRegistration(Type SourceType, Type DestinationType, IReadOnlyList<string> ProfileNames);
