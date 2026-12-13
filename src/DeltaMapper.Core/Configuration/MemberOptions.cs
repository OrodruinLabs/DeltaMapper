using System.Linq.Expressions;

namespace DeltaMapper.Configuration;

internal sealed class MemberOptions<TSrc> : IMemberOptions<TSrc>
{
    public Func<object, object?>? Resolver { get; private set; }
    public Type? ResolverReturnType { get; private set; }
    public bool IsIgnored { get; private set; }
    public object? NullSubstituteValue { get; private set; }
    public bool HasNullSubstitute { get; private set; }
    public Func<object, bool>? ConditionPredicate { get; private set; }

    /// <summary>
    /// Source paths the MapFrom expression reads, such as "Body.PersonId": every longest member-access
    /// chain rooted at the lambda's parameter. Used for MemberList.Source validation tracking.
    /// </summary>
    public List<string> ReferencedSourcePaths { get; } = [];

    /// <summary>
    /// True when the MapFrom expression uses its parameter outside a member-access chain, such as
    /// <c>s =&gt; Describe(s)</c> or <c>s.GetTitle()</c>: it can read any member of the source.
    /// </summary>
    public bool ReadsWholeSource { get; private set; }

    /// <summary>Source paths the Condition predicate reads, collected the same way as <see cref="ReferencedSourcePaths"/>.</summary>
    public List<string> ConditionSourcePaths { get; } = [];

    /// <summary>True when the Condition predicate uses its parameter outside a member-access chain.</summary>
    public bool ConditionReadsWholeSource { get; private set; }

    /// <summary>
    /// The original lambda expression from MapFrom(), preserved for ProjectTo expression tree rewriting.
    /// </summary>
    public LambdaExpression? SourceExpression { get; private set; }

    public void MapFrom<TResult>(Expression<Func<TSrc, TResult>> resolver)
    {
        ArgumentNullException.ThrowIfNull(resolver);
        var compiled = resolver.Compile();
        Resolver = src => compiled((TSrc)src);
        ResolverReturnType = typeof(TResult);
        SourceExpression = resolver;
        var collector = CollectReads(resolver);
        ReferencedSourcePaths.AddRange(collector.Paths);
        ReadsWholeSource = collector.ReadsWholeSource;
    }

    private static SourcePathCollector CollectReads(LambdaExpression lambda)
    {
        var collector = new SourcePathCollector(lambda.Parameters[0]);
        collector.Visit(lambda.Body);
        return collector;
    }

    /// <summary>
    /// Collects every longest chain of member accesses that starts at the given lambda parameter.
    /// Members of other parameters (for example the element of a nested Select) are not the source's.
    /// </summary>
    private sealed class SourcePathCollector(ParameterExpression root) : ExpressionVisitor
    {
        public List<string> Paths { get; } = [];

        /// <summary>True when the root parameter appears outside a member-access chain.</summary>
        public bool ReadsWholeSource { get; private set; }

        protected override Expression VisitParameter(ParameterExpression node)
        {
            if (node == root)
                ReadsWholeSource = true;
            return node;
        }

        protected override Expression VisitMember(MemberExpression node)
        {
            var names = new List<string>();
            Expression? current = node;
            while (current is MemberExpression member)
            {
                names.Add(member.Member.Name);
                current = member.Expression;
            }

            if (current != root)
                return base.VisitMember(node);

            names.Reverse();
            var path = string.Join(".", names);
            if (!Paths.Contains(path))
                Paths.Add(path);
            return node;
        }
    }

    public void Ignore()
    {
        if (ConditionPredicate is not null)
            throw new InvalidOperationException(
                "Cannot combine Ignore() with Condition() on the same member. " +
                "Use Condition() alone to conditionally skip mapping.");
        IsIgnored = true;
    }

    public void NullSubstitute(object value)
    {
        NullSubstituteValue = value;
        HasNullSubstitute = true;
    }

    public void Condition(Expression<Func<TSrc, bool>> predicate)
    {
        ArgumentNullException.ThrowIfNull(predicate);
        if (IsIgnored)
            throw new InvalidOperationException(
                "Cannot combine Condition() with Ignore() on the same member. " +
                "Use Condition() alone to conditionally skip mapping.");
        var compiled = predicate.Compile();
        ConditionPredicate = src => compiled((TSrc)src);
        var collector = CollectReads(predicate);
        ConditionSourcePaths.AddRange(collector.Paths);
        ConditionReadsWholeSource = collector.ReadsWholeSource;
    }
}
