using System.Linq.Expressions;

namespace DeltaMapper;

/// <summary>Fluent interface for configuring a mapping between TSrc and TDst.</summary>
public interface IMappingExpression<TSrc, TDst>
{
    /// <summary>Configure a specific destination member.</summary>
    IMappingExpression<TSrc, TDst> ForMember<TMember>(
        Expression<Func<TDst, TMember>> destinationMember,
        Action<IMemberOptions<TSrc>> options);

    /// <summary>Execute an action before mapping properties.</summary>
    IMappingExpression<TSrc, TDst> BeforeMap(Action<TSrc, TDst> beforeAction);

    /// <summary>Execute an action after mapping properties.</summary>
    IMappingExpression<TSrc, TDst> AfterMap(Action<TSrc, TDst> afterAction);

    /// <summary>Specifies a custom factory that constructs the destination.</summary>
    IMappingExpression<TSrc, TDst> ConstructUsing(Func<TSrc, TDst> factory);

    /// <summary>Registers the reverse map (TDst to TSrc) by convention, unless a CreateMap registers it.</summary>
    IMappingExpression<TSrc, TDst> ReverseMap();

    /// <summary>Lets the properties of the given source members fill destination members by name.</summary>
    /// <remarks>A member with several sources or ForMember calls fails the build.</remarks>
    IMappingExpression<TSrc, TDst> IncludeMembers(params Expression<Func<TSrc, object?>>[] members)
        => throw new NotSupportedException("This IMappingExpression implementation does not support IncludeMembers.");

    /// <summary>Links a derived map to this one, which gives it this map's member configuration.</summary>
    /// <remarks>The derived pair needs its own CreateMap; it keeps what it configures itself.</remarks>
    IMappingExpression<TSrc, TDst> Include<TDerivedSrc, TDerivedDst>()
        where TDerivedSrc : TSrc
        where TDerivedDst : TDst
        => throw new NotSupportedException("This IMappingExpression implementation does not support Include.");

    /// <summary>Links this map to a base map, from which it takes the member configuration it lacks.</summary>
    /// <remarks>The base pair needs its own CreateMap; the types must derive from the base pair's.</remarks>
    IMappingExpression<TSrc, TDst> IncludeBase<TBaseSrc, TBaseDst>()
        => throw new NotSupportedException("This IMappingExpression implementation does not support IncludeBase.");

    /// <summary>Leaves a destination member as it is when its source value reads null.</summary>
    /// <param name="skip">True skips null source values; false opts this map out of the global setting.</param>
    /// <remarks>A member with AllowNull, or with a NullSubstitute and no MapFrom, is not skipped.</remarks>
    IMappingExpression<TSrc, TDst> SkipNullSourceMembers(bool skip = true)
        => throw new NotSupportedException("This IMappingExpression implementation does not support SkipNullSourceMembers.");
}
