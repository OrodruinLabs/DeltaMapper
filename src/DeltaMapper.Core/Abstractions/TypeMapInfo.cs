namespace DeltaMapper;

/// <summary>
/// A registered map, as resolved at configuration build: how the destination is built and how each
/// of its members is bound. Returned by <see cref="MapperConfiguration.GetTypeMaps"/>; read-only.
/// </summary>
public sealed class TypeMapInfo
{
    internal TypeMapInfo(
        Type sourceType,
        Type destinationType,
        MemberList memberValidation,
        bool usesConstructor,
        bool isProjectable,
        bool runsCustomCode,
        IReadOnlyList<string> includedMembers,
        IReadOnlyList<MemberMapInfo> members)
    {
        SourceType = sourceType;
        DestinationType = destinationType;
        MemberValidation = memberValidation;
        UsesConstructor = usesConstructor;
        IsProjectable = isProjectable;
        RunsCustomCode = runsCustomCode;
        IncludedMembers = includedMembers;
        Members = members;
    }

    /// <summary>The map's source type.</summary>
    public Type SourceType { get; }

    /// <summary>The map's destination type.</summary>
    public Type DestinationType { get; }

    /// <summary>Which members <see cref="MapperConfiguration.AssertConfigurationIsValid"/> checks for this map.</summary>
    public MemberList MemberValidation { get; }

    /// <summary>True when the destination is built through a constructor with parameters.</summary>
    public bool UsesConstructor { get; }

    /// <summary>
    /// False when BeforeMap, AfterMap, ConstructUsing or a member Condition is set, which a projection
    /// cannot express. True does not guarantee the projection builds: a member may still need a
    /// conversion a query cannot run (see <see cref="MapperConfiguration.GetProjection(Type, Type)"/>).
    /// </summary>
    public bool IsProjectable { get; }

    /// <summary>
    /// True when BeforeMap, AfterMap or ConstructUsing is set. That code can write any destination member
    /// from any source member without showing in <see cref="MemberMapInfo.SourcePaths"/>, so a member of such a
    /// map may be filled from a source member its entry does not list, whatever its
    /// <see cref="MemberMapInfo.Kind"/>.
    /// </summary>
    public bool RunsCustomCode { get; }

    /// <summary>Names of the source members given to IncludeMembers, in precedence order.</summary>
    public IReadOnlyList<string> IncludedMembers { get; }

    /// <summary>Every destination member: constructor parameters first, then settable properties.</summary>
    public IReadOnlyList<MemberMapInfo> Members { get; }
}
