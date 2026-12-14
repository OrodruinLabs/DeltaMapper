namespace DeltaMapper;

/// <summary>A registered map as resolved at build; returned by <see cref="MapperConfiguration.GetTypeMaps"/>.</summary>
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
        IReadOnlyDictionary<string, Type> projectionParameters,
        IReadOnlyList<MemberMapInfo> members)
    {
        SourceType = sourceType;
        DestinationType = destinationType;
        MemberValidation = memberValidation;
        UsesConstructor = usesConstructor;
        IsProjectable = isProjectable;
        RunsCustomCode = runsCustomCode;
        IncludedMembers = includedMembers;
        ProjectionParameters = projectionParameters;
        Members = members;
    }

    /// <summary>The map's source type.</summary>
    public Type SourceType { get; }

    /// <summary>The map's destination type.</summary>
    public Type DestinationType { get; }

    /// <summary>Which members <see cref="MapperConfiguration.AssertConfigurationIsValid()"/> checks.</summary>
    public MemberList MemberValidation { get; }

    /// <summary>True when the destination is built through a constructor with parameters.</summary>
    public bool UsesConstructor { get; }

    /// <summary>False when BeforeMap, AfterMap, ConstructUsing or a Condition is set (not projectable).</summary>
    /// <remarks>True can still fail to build: <see cref="MapperConfiguration.GetProjection(Type, Type)"/>.</remarks>
    public bool IsProjectable { get; }

    /// <summary>True when BeforeMap, AfterMap or ConstructUsing is set.</summary>
    /// <remarks>That code can fill any member without showing in <see cref="MemberMapInfo.SourcePaths"/>.</remarks>
    public bool RunsCustomCode { get; }

    /// <summary>Names of the source members given to IncludeMembers, in precedence order.</summary>
    public IReadOnlyList<string> IncludedMembers { get; }

    /// <summary>The parameters <see cref="MapperConfiguration.GetProjection(Type, Type)"/> needs, by name.</summary>
    /// <remarks>Includes those of nested and element maps; empty when the map cannot be projected.</remarks>
    public IReadOnlyDictionary<string, Type> ProjectionParameters { get; }

    /// <summary>Every destination member: constructor parameters first, then settable properties.</summary>
    public IReadOnlyList<MemberMapInfo> Members { get; }
}
