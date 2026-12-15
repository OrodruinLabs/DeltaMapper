using DeltaMapper.Planning;

namespace DeltaMapper.Configuration;

/// <summary>Stores all configuration for a single source-to-destination type pair.</summary>
internal sealed class TypeMapConfiguration
{
    // A field added here must be added to InheritFrom, which copies this configuration field by field.
    public Type SourceType { get; init; } = null!;
    public Type DestinationType { get; init; } = null!;
    public List<MemberConfiguration> MemberConfigurations { get; } = [];
    public Action<object, object>? BeforeMapAction { get; set; }
    public Action<object, object>? AfterMapAction { get; set; }
    public Func<object, object>? CustomFactory { get; set; }
    public bool HasReverseMap { get; set; }

    /// <summary>Whether the map skips null source members; null leaves it to a base map, then the builder.</summary>
    public bool? SkipsNullSourceMembers { get; set; }

    /// <summary>The Include and IncludeBase links this map declares, as written.</summary>
    public List<TypeMapLink> DeclaredLinks { get; } = [];

    /// <summary>The members that more than one ForMember call configures, grouped by name ignoring case.</summary>
    public IEnumerable<IGrouping<string, MemberConfiguration>> RepeatedMemberConfigurations()
        => MemberConfigurations
            .GroupBy(configuration => configuration.DestinationMemberName, StringComparer.OrdinalIgnoreCase)
            .Where(group => group.Count() > 1);

    /// <summary>Source members whose own members also feed destination members, in precedence order.</summary>
    public List<System.Reflection.PropertyInfo> IncludedMembers { get; } = [];

    /// <summary>Which members to validate for this type map. Defaults to Destination.</summary>
    public MemberList MemberValidation { get; set; } = MemberList.Destination;

    /// <summary>A copy of this configuration plus the base's first ForMember per member this map omits.</summary>
    /// <remarks>Hooks run base first; ConstructUsing, MemberList, IncludeMembers and ReverseMap stay own.</remarks>
    internal TypeMapConfiguration InheritFrom(TypeMapConfiguration baseMap)
    {
        var inherited = new TypeMapConfiguration
        {
            SourceType = SourceType,
            DestinationType = DestinationType,
            MemberValidation = MemberValidation,
            HasReverseMap = HasReverseMap,
            SkipsNullSourceMembers = SkipsNullSourceMembers ?? baseMap.SkipsNullSourceMembers,
            CustomFactory = CustomFactory,
            BeforeMapAction = Both(baseMap.BeforeMapAction, BeforeMapAction),
            AfterMapAction = Both(baseMap.AfterMapAction, AfterMapAction),
        };
        inherited.DeclaredLinks.AddRange(DeclaredLinks);
        inherited.IncludedMembers.AddRange(IncludedMembers);
        inherited.MemberConfigurations.AddRange(MemberConfigurations);
        foreach (var member in baseMap.MemberConfigurations)
        {
            if (!inherited.MemberConfigurations.Any(
                    kept => TypeInspection.NamesMatch(kept.DestinationMemberName, member.DestinationMemberName)))
                inherited.MemberConfigurations.Add(member);
        }

        return inherited;
    }

    private static Action<object, object>? Both(Action<object, object>? first, Action<object, object>? second)
        => first == null ? second
            : second == null ? first
            : (source, destination) =>
            {
                first(source, destination);
                second(source, destination);
            };
}
