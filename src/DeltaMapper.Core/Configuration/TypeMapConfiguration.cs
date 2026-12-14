namespace DeltaMapper.Configuration;

/// <summary>Stores all configuration for a single source-to-destination type pair.</summary>
internal sealed class TypeMapConfiguration
{
    public Type SourceType { get; init; } = null!;
    public Type DestinationType { get; init; } = null!;
    public List<MemberConfiguration> MemberConfigurations { get; } = [];
    public Action<object, object>? BeforeMapAction { get; set; }
    public Action<object, object>? AfterMapAction { get; set; }
    public Func<object, object>? CustomFactory { get; set; }
    public bool HasReverseMap { get; set; }

    /// <summary>The members that more than one ForMember call configures, grouped by name ignoring case.</summary>
    public IEnumerable<IGrouping<string, MemberConfiguration>> RepeatedMemberConfigurations()
        => MemberConfigurations
            .GroupBy(configuration => configuration.DestinationMemberName, StringComparer.OrdinalIgnoreCase)
            .Where(group => group.Count() > 1);

    /// <summary>Source members whose own members also feed destination members, in precedence order.</summary>
    public List<System.Reflection.PropertyInfo> IncludedMembers { get; } = [];

    /// <summary>Which members to validate for this type map. Defaults to Destination.</summary>
    public MemberList MemberValidation { get; set; } = MemberList.Destination;
}
