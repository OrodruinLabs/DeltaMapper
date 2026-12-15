using System.Linq.Expressions;
using DeltaMapper.Runtime;

namespace DeltaMapper.Configuration;

internal sealed class MemberOptions<TSrc> : IMemberOptions<TSrc>
{
    private bool _resolverReadsParameters;
    private bool _conditionReadsParameters;

    public ExplicitResolver? Resolver { get; private set; }
    public Type? ResolverReturnType { get; private set; }
    public bool IsIgnored { get; private set; }
    public object? NullSubstituteValue { get; private set; }
    public bool HasNullSubstitute { get; private set; }
    public Func<object, MapperContext, bool>? ConditionPredicate { get; private set; }

    /// <summary>True when the member takes a null source value although its map skips null source members.</summary>
    public bool AllowsNull { get; private set; }

    /// <summary>True when the MapFrom or Condition lambda reads a value the caller supplies with the call.</summary>
    public bool ReadsParameters => _resolverReadsParameters || _conditionReadsParameters;

    /// <summary>Source paths the MapFrom expression reads: its longest member-access chains.</summary>
    public List<string> ReferencedSourcePaths { get; } = [];

    /// <summary>True when the MapFrom expression uses its parameter outside a member-access chain.</summary>
    /// <remarks>Such a lambda, like <c>s =&gt; Describe(s)</c>, can read any member of the source.</remarks>
    public bool ReadsWholeSource { get; private set; }

    /// <summary>Source paths the Condition reads, collected like <see cref="ReferencedSourcePaths"/>.</summary>
    public List<string> ConditionSourcePaths { get; } = [];

    /// <summary>True when the Condition predicate uses its parameter outside a member-access chain.</summary>
    public bool ConditionReadsWholeSource { get; private set; }

    /// <summary>The original MapFrom lambda, kept for ProjectTo expression rewriting.</summary>
    public LambdaExpression? SourceExpression { get; private set; }

    public void MapFrom<TResult>(Expression<Func<TSrc, TResult>> resolver)
    {
        ArgumentNullException.ThrowIfNull(resolver);
        var withContext = ParameterReads.CompileAgainstContext(resolver);
        _resolverReadsParameters = withContext is not null;
        Resolver = ResolverOf(resolver, withContext);
        ResolverReturnType = typeof(TResult);
        SourceExpression = resolver;
        var collector = CollectReads(resolver);
        ReplaceReads(collector.Paths, collector.ReadsWholeSource);
    }

    /// <summary>The lambda as a resolver: one that reads per-call values receives the call's context.</summary>
    private static ExplicitResolver ResolverOf<TResult>(
        Expression<Func<TSrc, TResult>> resolver, Func<TSrc, MapperContext, TResult>? withContext)
    {
        if (withContext is not null)
            return ExplicitResolver.OfLambda((src, ctx) => withContext((TSrc)src, ctx));

        var compiled = resolver.Compile();
        return ExplicitResolver.OfLambda((src, _) => compiled((TSrc)src));
    }

    /// <inheritdoc />
    public void MapFrom<TResolver, TMember>() where TResolver : class, IMemberResolver<TSrc, TMember>
    {
        _resolverReadsParameters = false;
        Resolver = new ExplicitResolver(slots =>
        {
            var slot = slots.SlotOf(typeof(TResolver));
            return (src, ctx) => ctx.Service<TResolver>(slot).Resolve((TSrc)src);
        }, typeof(TResolver));
        ResolverReturnType = typeof(TMember);
        SourceExpression = null;
        ReplaceReads([], readsWholeSource: true);
    }

    /// <summary>Makes the last MapFrom define the read set, so an earlier one leaves no path behind.</summary>
    private void ReplaceReads(IEnumerable<string> paths, bool readsWholeSource)
    {
        ReferencedSourcePaths.Clear();
        ReferencedSourcePaths.AddRange(paths);
        ReadsWholeSource = readsWholeSource;
    }

    private static SourcePathCollector CollectReads(LambdaExpression lambda)
    {
        var collector = new SourcePathCollector(lambda.Parameters[0]);
        collector.Visit(lambda.Body);
        return collector;
    }

    /// <summary>Collects every longest member-access chain that starts at the given lambda parameter.</summary>
    /// <remarks>Members of other parameters, such as a nested Select's element, are not the source's.</remarks>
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

    public void NullSubstitute(object? value)
    {
        NullSubstituteValue = value;
        HasNullSubstitute = true;
    }

    /// <inheritdoc />
    public void AllowNull() => AllowsNull = true;

    /// <summary>The predicate as a delegate: one that reads per-call values receives the call's context.</summary>
    private static Func<object, MapperContext, bool> PredicateOf(
        Expression<Func<TSrc, bool>> predicate, Func<TSrc, MapperContext, bool>? withContext)
    {
        if (withContext is not null)
            return (src, ctx) => withContext((TSrc)src, ctx);

        var compiled = predicate.Compile();
        return (src, _) => compiled((TSrc)src);
    }

    public void Condition(Expression<Func<TSrc, bool>> predicate)
    {
        ArgumentNullException.ThrowIfNull(predicate);
        if (IsIgnored)
            throw new InvalidOperationException(
                "Cannot combine Condition() with Ignore() on the same member. " +
                "Use Condition() alone to conditionally skip mapping.");
        var withContext = ParameterReads.CompileAgainstContext(predicate);
        _conditionReadsParameters = withContext is not null;
        ConditionPredicate = PredicateOf(predicate, withContext);
        var collector = CollectReads(predicate);
        ConditionSourcePaths.AddRange(collector.Paths);
        ConditionReadsWholeSource = collector.ReadsWholeSource;
    }
}
