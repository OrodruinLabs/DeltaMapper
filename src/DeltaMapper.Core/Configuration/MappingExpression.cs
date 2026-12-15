using System.Linq.Expressions;

namespace DeltaMapper.Configuration;

internal sealed class MappingExpression<TSrc, TDst> : IMappingExpression<TSrc, TDst>
{
    internal TypeMapConfiguration TypeMapConfig { get; }

    internal MappingExpression() : this(MemberList.Destination) { }

    internal MappingExpression(MemberList memberList)
    {
        TypeMapConfig = new TypeMapConfiguration
        {
            SourceType = typeof(TSrc),
            DestinationType = typeof(TDst),
            MemberValidation = memberList
        };
    }

    public IMappingExpression<TSrc, TDst> ForMember<TMember>(
        Expression<Func<TDst, TMember>> destinationMember,
        Action<IMemberOptions<TSrc>> options)
    {
        ArgumentNullException.ThrowIfNull(destinationMember);
        ArgumentNullException.ThrowIfNull(options);
        var memberName = GetDirectMemberName(destinationMember);
        var memberOptions = new MemberOptions<TSrc>();
        options(memberOptions);

        TypeMapConfig.MemberConfigurations.Add(new MemberConfiguration
        {
            DestinationMemberName = memberName,
            CustomResolver = memberOptions.Resolver,
            ResolverReturnType = memberOptions.ResolverReturnType,
            IsIgnored = memberOptions.IsIgnored,
            NullSubstituteValue = memberOptions.NullSubstituteValue,
            HasNullSubstitute = memberOptions.HasNullSubstitute,
            ConditionPredicate = memberOptions.ConditionPredicate,
            AllowsNull = memberOptions.AllowsNull,
            ReadsParameters = memberOptions.ReadsParameters,
            ReferencedSourcePaths = memberOptions.ReferencedSourcePaths,
            ReadsWholeSource = memberOptions.ReadsWholeSource,
            ConditionSourcePaths = memberOptions.ConditionSourcePaths,
            ConditionReadsWholeSource = memberOptions.ConditionReadsWholeSource,
            SourceExpression = memberOptions.SourceExpression
        });

        return this;
    }

    public IMappingExpression<TSrc, TDst> BeforeMap(Action<TSrc, TDst> beforeAction)
    {
        ArgumentNullException.ThrowIfNull(beforeAction);
        TypeMapConfig.BeforeMapAction = (src, dst) => beforeAction((TSrc)src, (TDst)dst);
        return this;
    }

    public IMappingExpression<TSrc, TDst> AfterMap(Action<TSrc, TDst> afterAction)
    {
        ArgumentNullException.ThrowIfNull(afterAction);
        TypeMapConfig.AfterMapAction = (src, dst) => afterAction((TSrc)src, (TDst)dst);
        return this;
    }

    public IMappingExpression<TSrc, TDst> ConstructUsing(Func<TSrc, TDst> factory)
    {
        ArgumentNullException.ThrowIfNull(factory);
        TypeMapConfig.CustomFactory = src => factory((TSrc)src)!;
        return this;
    }

    public IMappingExpression<TSrc, TDst> ReverseMap()
    {
        TypeMapConfig.HasReverseMap = true;
        return this;
    }

    /// <inheritdoc />
    public IMappingExpression<TSrc, TDst> SkipNullSourceMembers(bool skip = true)
    {
        TypeMapConfig.SkipsNullSourceMembers = skip;
        return this;
    }

    public IMappingExpression<TSrc, TDst> IncludeMembers(params Expression<Func<TSrc, object?>>[] members)
    {
        ArgumentNullException.ThrowIfNull(members);
        foreach (var member in members)
        {
            ArgumentNullException.ThrowIfNull(member, nameof(members));
            var property = GetIncludedMember(member);
            if (!TypeMapConfig.IncludedMembers.Contains(property))
                TypeMapConfig.IncludedMembers.Add(property);
        }

        return this;
    }

    public IMappingExpression<TSrc, TDst> Include<TDerivedSrc, TDerivedDst>()
        where TDerivedSrc : TSrc
        where TDerivedDst : TDst
    {
        TypeMapConfig.DeclaredLinks.Add(new TypeMapLink((typeof(TSrc), typeof(TDst)), (typeof(TDerivedSrc), typeof(TDerivedDst))));
        return this;
    }

    public IMappingExpression<TSrc, TDst> IncludeBase<TBaseSrc, TBaseDst>()
    {
        TypeMapConfig.DeclaredLinks.Add(new TypeMapLink((typeof(TBaseSrc), typeof(TBaseDst)), (typeof(TSrc), typeof(TDst))));
        return this;
    }

    private const string IncludeMembersParameter = "members";

    private const string IncludeMembersRule =
        "IncludeMembers accepts direct members of the source only (for example s => s.Body).";

    private static System.Reflection.PropertyInfo GetIncludedMember(Expression<Func<TSrc, object?>> expression)
    {
        if (AsMemberAccess(expression) is not { Member: System.Reflection.PropertyInfo property } access
            || access.Expression != expression.Parameters[0])
            throw new ArgumentException($"{IncludeMembersRule} '{expression}' is not one.", IncludeMembersParameter);

        if (!IsIncludableType(property.PropertyType))
            throw new ArgumentException(
                $"{IncludeMembersRule} '{property.Name}' is a {property.PropertyType.Name}; " +
                "an included member must be an object whose properties feed the destination, " +
                "not a string, primitive, enum or collection.", IncludeMembersParameter);

        return property;
    }

    private static bool IsIncludableType(Type type)
    {
        type = Nullable.GetUnderlyingType(type) ?? type;
        if (type == typeof(string) || type.IsPrimitive || type.IsEnum || type == typeof(decimal))
            return false;
        if (typeof(System.Collections.IEnumerable).IsAssignableFrom(type))
            return false;
        // Built-in scalar structs: DateTime, DateTimeOffset, TimeSpan, Guid, DateOnly, TimeOnly, Int128, ...
        return !(type.IsValueType && type.Namespace == "System");
    }

    private const string ForMemberParameter = "destinationMember";

    private static string GetDirectMemberName<TMember>(Expression<Func<TDst, TMember>> expression)
    {
        var access = AsMemberAccess(expression);
        var root = access is null ? null : RootMember(access);

        if (root is null || WithoutTypeChanges(root.Expression) != expression.Parameters[0])
            throw new ArgumentException(
                "Expression must be a member access expression (e.g., d => d.PropertyName).", ForMemberParameter);

        if (root != access)
            throw new ArgumentException(
                $"ForMember names a direct member of the destination; use MapFrom on '{root.Member.Name}'.",
                ForMemberParameter);

        return root.Member.Name;
    }

    private static MemberExpression RootMember(MemberExpression access)
    {
        var root = access;
        while (WithoutTypeChanges(root.Expression) is MemberExpression owner)
            root = owner;

        return root;
    }

    private static MemberExpression? AsMemberAccess(LambdaExpression expression)
    {
        var body = expression.Body is UnaryExpression
        {
            NodeType: ExpressionType.Convert or ExpressionType.ConvertChecked
        } conversion
            ? conversion.Operand
            : expression.Body;

        return body as MemberExpression;
    }

    private static Expression? WithoutTypeChanges(Expression? expression)
    {
        while (expression is UnaryExpression
               {
                   NodeType: ExpressionType.Convert or ExpressionType.ConvertChecked or ExpressionType.TypeAs,
                   Method: null
               } conversion)
            expression = conversion.Operand;

        return expression;
    }
}
