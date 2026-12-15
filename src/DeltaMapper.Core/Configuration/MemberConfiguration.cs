using System.Linq.Expressions;
using DeltaMapper.Runtime;

namespace DeltaMapper.Configuration;

/// <summary>Stores configuration for a single destination member override.</summary>
internal sealed class MemberConfiguration
{
    public string DestinationMemberName { get; init; } = null!;
    public ExplicitResolver? CustomResolver { get; set; }
    public Type? ResolverReturnType { get; set; }
    public bool IsIgnored { get; set; }
    public object? NullSubstituteValue { get; set; }
    public bool HasNullSubstitute { get; set; }
    public Func<object, MapperContext, bool>? ConditionPredicate { get; set; }

    /// <summary>True when the member takes a null source value although its map skips null source members.</summary>
    public bool AllowsNull { get; set; }

    /// <summary>True when the MapFrom or Condition lambda reads a value the caller supplies with the call.</summary>
    public bool ReadsParameters { get; set; }

    /// <summary>Source paths the MapFrom expression reads: its longest member-access chains.</summary>
    public List<string> ReferencedSourcePaths { get; set; } = [];

    /// <summary>True when the MapFrom lambda uses the source object itself.</summary>
    public bool ReadsWholeSource { get; set; }

    /// <summary>Source paths the Condition reads, collected like <see cref="ReferencedSourcePaths"/>.</summary>
    public List<string> ConditionSourcePaths { get; set; } = [];

    /// <summary>True when the Condition predicate uses its parameter outside a member-access chain.</summary>
    public bool ConditionReadsWholeSource { get; set; }

    /// <summary>The original MapFrom lambda, kept for ProjectTo expression rewriting.</summary>
    public LambdaExpression? SourceExpression { get; set; }
}
