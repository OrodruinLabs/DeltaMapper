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
}
