using DeltaMapper.Runtime;
using System.Diagnostics.CodeAnalysis;
using DeltaMapper.Configuration;

namespace DeltaMapper;

/// <summary>Base class for mapping profiles; subclasses call CreateMap in the constructor.</summary>
public abstract class Profile
{
    internal List<TypeMapConfiguration> TypeMaps { get; } = [];

    /// <summary>Creates a mapping configuration from TSrc to TDst.</summary>
    [RequiresUnreferencedCode(RuntimeMapMessages.CreateMap)]
    [RequiresDynamicCode(RuntimeMapMessages.CreateMap)]
    protected IMappingExpression<TSrc, TDst> CreateMap<TSrc, TDst>()
    {
        var expression = new MappingExpression<TSrc, TDst>();
        TypeMaps.Add(expression.TypeMapConfig);
        return expression;
    }

    /// <summary>Creates a mapping configuration from TSrc to TDst with the specified validation mode.</summary>
    [RequiresUnreferencedCode(RuntimeMapMessages.CreateMap)]
    [RequiresDynamicCode(RuntimeMapMessages.CreateMap)]
    protected IMappingExpression<TSrc, TDst> CreateMap<TSrc, TDst>(MemberList memberList)
    {
        var expression = new MappingExpression<TSrc, TDst>(memberList);
        TypeMaps.Add(expression.TypeMapConfig);
        return expression;
    }
}
