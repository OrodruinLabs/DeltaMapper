using System.Linq.Expressions;

namespace DeltaMapper.Configuration;

/// <summary>
/// Stores configuration for a single destination member override.
/// </summary>
internal sealed class MemberConfiguration
{
    public string DestinationMemberName { get; init; } = null!;
    public Func<object, object?>? CustomResolver { get; set; }
    public Type? ResolverReturnType { get; set; }
    public bool IsIgnored { get; set; }
    public object? NullSubstituteValue { get; set; }
    public bool HasNullSubstitute { get; set; }
    public Func<object, bool>? ConditionPredicate { get; set; }

    /// <summary>
    /// Source paths the MapFrom expression reads, such as "Body.PersonId" or "Id": every longest
    /// member-access chain rooted at the lambda's parameter. Used by MemberList.Source validation.
    /// </summary>
    public List<string> ReferencedSourcePaths { get; set; } = [];

    /// <summary>True when the MapFrom lambda uses the source object itself, not only members reached through it.</summary>
    public bool ReadsWholeSource { get; set; }

    /// <summary>Source paths the Condition predicate reads, collected the same way as <see cref="ReferencedSourcePaths"/>.</summary>
    public List<string> ConditionSourcePaths { get; set; } = [];

    /// <summary>True when the Condition predicate uses its parameter outside a member-access chain.</summary>
    public bool ConditionReadsWholeSource { get; set; }

    /// <summary>
    /// The original lambda expression from MapFrom(), preserved for ProjectTo expression tree rewriting.
    /// </summary>
    public LambdaExpression? SourceExpression { get; set; }
}
