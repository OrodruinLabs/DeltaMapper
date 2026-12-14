using DeltaMapper.Planning;

namespace DeltaMapper.Configuration;

/// <summary>What the opt-in rules read: plans, duplicate registrations, the configuration and the rules on.</summary>
internal sealed record StrictInput(
    IReadOnlyList<TypeMapPlan> Plans,
    IReadOnlyList<DuplicateRegistration> DuplicateRegistrations,
    MapperConfiguration Configuration,
    ValidationRules Enabled);

/// <summary>A source and destination pair registered more than once, with the profile type of each.</summary>
internal sealed record DuplicateRegistration(Type SourceType, Type DestinationType, IReadOnlyList<Type> ProfileTypes);
