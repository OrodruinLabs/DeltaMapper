using System.Diagnostics.CodeAnalysis;
using System.Linq.Expressions;
using System.Reflection;
using DeltaMapper.Planning;
using static DeltaMapper.Planning.TypeInspection;
using static DeltaMapper.Runtime.BoxedCasts;
using static DeltaMapper.Runtime.MemberValueResolvers;

namespace DeltaMapper.Runtime;

/// <summary>Builds the one expression that creates, fills and returns the destination of a map.</summary>
/// <remarks>Direct, nested and collection members are emitted inline; every other member runs its resolver.</remarks>
[RequiresUnreferencedCode(RuntimeMapMessages.Reflects)]
[RequiresDynamicCode(RuntimeMapMessages.Reflects)]
internal sealed class TypeMapExpressionBuilder(
    TypeMapPlan plan,
    InlinableChildren children,
    IdentityAnalysis analysis,
    Func<MemberPlan, bool, ValueResolver?> resolverFor,
    bool fillsExistingInPlace,
    Func<(Type, Type), LambdaExpression?> newInlinedBodyOf)
{
    private readonly Dictionary<MemberPlan, ValueResolver?> _resolvers = new(ReferenceEqualityComparer.Instance);
    private readonly MapIdentity _identity = analysis.IdentityOf(plan);
    private readonly ParameterExpression _source = Expression.Parameter(typeof(object), "src");
    private readonly ParameterExpression _existing = Expression.Parameter(typeof(object), "existing");
    private readonly ParameterExpression _ctx = Expression.Parameter(typeof(MapperContext), "ctx");
    private readonly ParameterExpression _typedSource = Expression.Variable(plan.SourceType, "source");
    private readonly ParameterExpression _destination = Expression.Variable(typeof(object), "dst");

    // A class is cast once into a local; a struct is written through the box it lives in, so it has no local.
    private readonly ParameterExpression? _typedDestination =
        plan.DestinationType.IsValueType ? null : Expression.Variable(plan.DestinationType, "typedDst");

    // The write strategy is chosen once: a constructor-built destination may have init-only members.
    private readonly PropertyWrite _write = plan.Constructor == null ? AssignTyped : ConstructedPropertyWrite.Create;

    // Chosen once: a constructed class with a settable member takes the passed instance instead of a new one.
    private readonly bool _fillsInPlace = fillsExistingInPlace
        && plan is { Constructor: not null, DestinationType.IsValueType: false }
        && plan.Members.Any(IsSettable);

    private delegate Expression PropertyWrite(Expression boxedDestination, MemberExpression member, Expression value);

    private Type DestinationType => plan.DestinationType;

    /// <summary>True when a new instance replaces the passed one, so a skipped member takes the passed value.</summary>
    private bool CopiesFromExisting => plan.AlwaysCreatesNewInstance || (plan.Constructor != null && !_fillsInPlace);

    /// <summary>True when the map can recurse without end: it reaches itself, or user code may call back.</summary>
    /// <remarks>User code that calls IMapper.Map enters at a root, so each lap needs a check in its own plan.</remarks>
    private bool NeedsStackCheck => analysis.CanRecurse(plan);

    internal Expression<Func<object, object?, MapperContext, object>> Build()
    {
        List<ParameterExpression> locals = [_typedSource, _destination];
        List<Expression> body = [];
        if (NeedsStackCheck)
            body.Add(StackHeadroom.CheckOf(plan.SourceType, DestinationType));

        body.Add(Expression.Assign(_typedSource, Expression.Convert(_source, plan.SourceType)));
        body.Add(CreateDestination());
        if (_typedDestination != null)
        {
            locals.Add(_typedDestination);
            body.Add(Expression.Assign(_typedDestination, CastDestination(_destination, DestinationType)));
        }

        body.Add(RegisterDestination());
        AddHook(body, plan.Configuration.BeforeMapAction);
        body.AddRange(MemberWrites());
        AddHook(body, plan.Configuration.AfterMapAction);
        body.Add(_destination);

        return Expression.Lambda<Func<object, object?, MapperContext, object>>(
            Expression.Block(locals, body),
            _source, _existing, _ctx);
    }

    // ── The destination: built by its constructor, or the passed one, or a new one ──

    private Expression CreateDestination()
    {
        if (plan.Constructor == null)
            return Expression.Assign(_destination, CreateWithoutConstructor());

        var constructed = ConstructDestination(plan.Constructor);
        return _fillsInPlace
            ? Expression.IfThenElse(ExistingIsPassed(), Expression.Assign(_destination, _existing), constructed)
            : constructed;
    }

    private Expression ExistingIsPassed() => Expression.ReferenceNotEqual(_existing, Expression.Constant(null));

    private Expression CreateWithoutConstructor()
    {
        var customFactory = plan.Configuration.CustomFactory;
        Expression created = customFactory == null
            ? Expression.Convert(Expression.New(DestinationType), typeof(object))
            : Expression.Call(typeof(TypeMapExpressionBuilder), nameof(CreateWithFactory), null,
                Expression.Constant(customFactory), _source, Expression.Constant(DestinationType, typeof(Type)));
        return plan.AlwaysCreatesNewInstance ? created : Expression.Coalesce(_existing, created);
    }

    private static object CreateWithFactory(Func<object, object> factory, object source, Type destinationType)
        => factory(source)
           ?? throw new DeltaMapperException($"ConstructUsing factory returned null for mapping to '{destinationType.Name}'.");

    // ── A constructor: arguments read, guarded only when the type can reach itself, then the call ──

    private Expression ConstructDestination(ConstructorInfo constructor)
    {
        List<ParameterExpression> arguments = [];
        List<Expression> body = [];
        foreach (var parameter in plan.ConstructorParameters)
        {
            var value = ArgumentValue(parameter);
            var argument = Expression.Variable(value.Type, parameter.Name);
            arguments.Add(argument);
            body.Add(Expression.Assign(argument, value));
        }

        body.Add(Expression.Assign(_destination, ConstructorCallExpression.Create(constructor, arguments)));
        var construction = _identity.GuardsConstruction ? GuardConstruction(body) : Expression.Block(body);
        return Expression.Block(arguments, construction);
    }

    /// <summary>Runs the body between marking the source as under construction and clearing it.</summary>
    private Expression GuardConstruction(List<Expression> body)
    {
        var destinationType = Expression.Constant(DestinationType, typeof(Type));
        return Expression.Block(
            Expression.Call(_ctx, nameof(MapperContext.BeginConstruction), null, _source, destinationType),
            Expression.TryFinally(
                Expression.Block(body),
                Expression.Call(_ctx, nameof(MapperContext.EndConstruction), null, _source, destinationType)));
    }

    /// <summary>The argument for a parameter; a passed destination gives a skipped parameter its own value.</summary>
    /// <remarks>With none passed, or a value the parameter cannot hold, the argument is the 1.5.0 one.</remarks>
    private Expression ArgumentValue(MemberPlan parameter)
    {
        if (parameter.EmptyCollectionType is { } collectionType)
            return Expression.Convert(Expression.New(collectionType), typeof(object));

        var withoutPassed = Argument(parameter, skipsNull: false, Expression.Constant(parameter.Fallback, typeof(object)));
        if (!CanSkip(parameter) || FittedType(parameter) is not { } fittedType || PassedValue(parameter) is not { } passedValue)
            return withoutPassed;

        var passed = Expression.Variable(typeof(object), "passed");
        var withPassed = Argument(parameter, parameter.SkipsNull, FittingValues.As(passed, fittedType));
        var onPassed = Expression.Block(
            withoutPassed.Type,
            [passed],
            Expression.Assign(passed, Expression.Convert(passedValue, typeof(object))),
            Expression.Condition(FittingValues.Fits(passed, fittedType), withPassed, withoutPassed));
        return Expression.Condition(ExistingIsPassed(), onPassed, withoutPassed);
    }

    /// <summary>The type a passed value is fitted to: a by-ref parameter's element; null if untypable.</summary>
    private static Type? FittedType(MemberPlan parameter)
    {
        var type = parameter.Type.IsByRef ? parameter.Type.GetElementType() : parameter.Type;
        return type != null && ConstructorCallExpression.CanBeTyped(type) ? type : null;
    }

    /// <summary>True when the argument can be a skip: a null source, a condition, a proxy or no map.</summary>
    private static bool CanSkip(MemberPlan parameter) => parameter.SkipsNull || !IsTypedDirectCopy(parameter);

    private static bool IsTypedDirectCopy(MemberPlan parameter)
        => parameter.IsPlainCopy && parameter.Conversion == ConversionKind.Direct
           && ConstructorCallExpression.CanBeTyped(parameter.Type);

    /// <summary>A typed plain copy, else an object: the resolver's value, or <paramref name="onSkip"/>.</summary>
    private Expression Argument(MemberPlan parameter, bool skipsNull, Expression onSkip)
    {
        if (IsTypedDirectCopy(parameter))
            return skipsNull ? SkippedNullArgument(parameter, onSkip) : DirectValue(parameter);

        var objectOnSkip = Expression.Convert(onSkip, typeof(object));
        if (ResolverOf(parameter, skipsNull) is not { } resolver)
            return objectOnSkip;

        var value = Expression.Variable(typeof(object), "value");
        return Expression.Block(
            [value],
            Expression.Assign(value, ResolvedValue(parameter, resolver, skipsNull, PassedOrNull)),
            Expression.Condition(Expression.ReferenceEqual(value, Expression.Constant(Skip)), objectOnSkip, value));
    }

    private Expression SkippedNullArgument(MemberPlan parameter, Expression onNull)
        => BranchOnNull(ReadSource(parameter), value => Typed(parameter, value), Expression.Convert(onNull, parameter.Type));

    /// <summary>The resolver's call; a partly null unflattened value gets its null parts from the old object.</summary>
    /// <remarks>Only a resolver built to skip nulls gives a partly null value, so it never leaves this call.</remarks>
    private Expression ResolvedValue(
        MemberPlan member, ValueResolver resolver, bool skipsNull, Func<MemberPlan, Expression> oldNestedValueOf)
    {
        var read = Expression.Invoke(Expression.Constant(resolver), _source, _ctx);
        return skipsNull && member.Kind == MemberMapKind.Unflattened
            ? Expression.Call(typeof(MemberValueResolvers), nameof(CarryOldParts), null, read, oldNestedValueOf(member), _ctx)
            : read;
    }

    /// <summary>The passed destination's value of a parameter, boxed; no destination exists yet.</summary>
    private Expression PassedOrNull(MemberPlan parameter)
        => PassedValue(parameter) is { } passed
            ? Expression.Convert(passed, typeof(object))
            : Expression.Constant(null, typeof(object));

    /// <summary>The passed destination's value of the member; null when none is kept.</summary>
    /// <remarks>Needs a new instance in place of the passed one, a null-skipping map and a getter.</remarks>
    private MemberExpression? PassedValue(MemberPlan member)
        => CopiesFromExisting && member.KeepsPassedValue
           && member.Property is { CanRead: true } property && ConstructorCallExpression.CanBeTyped(property.PropertyType)
            ? Expression.Property(CastDestination(_existing, DestinationType), property)
            : null;

    /// <summary>The object a partly null unflattened member is built over: the passed one's, else its own.</summary>
    private Expression OldNestedValue(MemberPlan member)
    {
        Expression own = member.Property is { CanRead: true }
            ? Expression.Convert(DestinationMember(member), typeof(object))
            : Expression.Constant(null, typeof(object));
        return PassedValue(member) is { } passed
            ? Expression.Condition(ExistingIsPassed(), Expression.Convert(passed, typeof(object)), own)
            : own;
    }

    private Expression RegisterDestination()
    {
        var register = Expression.Block(_identity.RecordedUnder.Select(
            type => ContextExpressions.Register(_ctx, _source, type, _destination)));
        return MapperContext.RecordsOnlyWhenTrackingAll(_identity.Registration)
            ? Expression.IfThen(ContextExpressions.TracksAll(_ctx), register)
            : register;
    }

    private void AddHook(List<Expression> body, Action<object, object>? hook)
    {
        if (hook != null)
            body.Add(Expression.Invoke(Expression.Constant(hook), _source, _destination));
    }

    private MemberExpression DestinationMember(MemberPlan member)
        => Expression.Property(_typedDestination ?? CastDestination(_destination, DestinationType), member.Property!);

    // ── The member writes; in place, init members are written only to a new instance ──

    private IEnumerable<Expression> MemberWrites() => PropertyWrites().Concat(ParameterWrites());

    /// <summary>The write of each property; in place, an init-only one is written only to a new instance.</summary>
    private IEnumerable<Expression> PropertyWrites()
    {
        foreach (var property in plan.Properties)
        {
            if (MapMember(property) is not { } write)
                continue;

            yield return _fillsInPlace && HasInitOnlyProperty(property)
                ? Expression.IfThen(Expression.Not(ExistingIsPassed()), write)
                : write;
        }
    }

    /// <summary>In place, a constructor parameter is written to its settable property; none otherwise.</summary>
    private IEnumerable<Expression> ParameterWrites()
    {
        if (!_fillsInPlace)
            yield break;

        foreach (var parameter in plan.ConstructorParameters.Where(IsSettable))
        {
            if (MapMember(parameter) is { } write)
                yield return Expression.IfThen(ExistingIsPassed(), write);
        }
    }

    private static bool HasInitOnlyProperty(MemberPlan member) => member.Property is { } property && TypeInspection.IsInitOnly(property);

    private static bool IsSettable(MemberPlan member)
        => member.Property is { } property && HasPublicOrInternalNonInitSetter(property);

    private ValueResolver? ResolverOf(MemberPlan member)
    {
        if (!_resolvers.TryGetValue(member, out var resolver))
            _resolvers[member] = resolver = resolverFor(member, member.SkipsNull);
        return resolver;
    }

    /// <summary>The member's resolver, built for <paramref name="skipsNull"/> if that differs from its plan.</summary>
    private ValueResolver? ResolverOf(MemberPlan member, bool skipsNull)
        => skipsNull == member.SkipsNull ? ResolverOf(member) : resolverFor(member, skipsNull);

    // ── One member: inline when it is a plain copy, else through its resolver ──

    private Expression? MapMember(MemberPlan member)
    {
        var inline = member.IsPlainCopy
            ? member.Conversion switch
            {
                ConversionKind.Direct => AssignDirect(member),
                ConversionKind.NestedMap => AssignNested(member),
                ConversionKind.Collection when TypedListCopy.IsCopy(member) => AssignCollection(member),
                _ => null,
            }
            : null;
        if (inline != null)
            return inline;

        var resolver = ResolverOf(member);
        return resolver == null ? null : AssignResolved(member, resolver);
    }

    private Expression WriteMember(MemberPlan member, Expression value)
        => _write(_destination, DestinationMember(member), value);

    /// <summary>Writes a typed value, or an object to cast.</summary>
    private static Expression AssignTyped(Expression boxedDestination, MemberExpression member, Expression value)
        => Expression.Assign(member, value.Type == typeof(object) ? CastValue(value, member.Type) : value);

    private Expression ReadSource(MemberPlan member) => Expression.Property(_typedSource, member.Source!.Properties[0]);

    private Expression AssignDirect(MemberPlan member)
        => member.SkipsNull
            ? WriteWhenNotNull(member, ReadSource(member), value => WriteMember(member, Typed(member, value)))
            : WriteMember(member, DirectValue(member));

    private Expression DirectValue(MemberPlan member) => Typed(member, ReadSource(member));

    private static Expression Typed(MemberPlan member, Expression value)
        => value.Type == member.Type ? value : Expression.Convert(value, member.Type);

    private Expression AssignResolved(MemberPlan member, ValueResolver resolver)
    {
        var value = Expression.Variable(typeof(object), "value");
        var isAssigned = Expression.ReferenceNotEqual(value, Expression.Constant(Skip));
        var write = WriteMember(member, value);
        return Expression.Block(
            [value],
            Expression.Assign(value, ResolvedValue(member, resolver, member.SkipsNull, OldNestedValue)),
            Expression.IfThenElse(isAssigned, write, KeepPassedValue(member)));
    }

    // ── A member that skips a null source value: left as it is, or given the passed destination's value ──

    /// <summary>Reads the source once and runs the write when it is not null; a null keeps the passed value.</summary>
    private Expression WriteWhenNotNull(MemberPlan member, Expression read, Func<Expression, Expression> write)
        => BranchOnNull(read, write, KeepPassedValue(member));

    /// <summary>Reads once: <paramref name="whenNotNull"/> of the value, or <paramref name="whenNull"/>.</summary>
    private static Expression BranchOnNull(Expression read, Func<Expression, Expression> whenNotNull, Expression whenNull)
    {
        if (IsNonNullableValueType(read.Type))
            return whenNotNull(read);

        var value = Expression.Variable(read.Type, "read");
        var notNull = whenNotNull(value);
        return Expression.Block(
            [value],
            Expression.Assign(value, read),
            Expression.Condition(IsNull(value), whenNull, notNull, whenNull.Type == notNull.Type ? notNull.Type : typeof(void)));
    }

    private static Expression IsNull(Expression value)
        => Nullable.GetUnderlyingType(value.Type) != null
            ? Expression.Not(Expression.Property(value, nameof(Nullable<int>.HasValue)))
            : Expression.ReferenceEqual(value, Expression.Constant(null, value.Type));

    /// <summary>When a new instance replaces the passed destination, writes the passed value of the member.</summary>
    private Expression KeepPassedValue(MemberPlan member)
        => PassedValue(member) is { } passed
            ? Expression.IfThen(ExistingIsPassed(), WriteMember(member, passed))
            : Expression.Empty();

    // ── A nested member: null, identity check, then the child's compiled map ──

    private Expression? AssignNested(MemberPlan member)
    {
        if (DirectChildCall.Of(member, children) is not { } child)
            return null;

        var value = Expression.Variable(member.SourceValueType!, "nested");
        var assignMapped = WriteMember(member, MapThroughChild(value, child));
        var isNotNull = Expression.ReferenceNotEqual(value, Expression.Constant(null, value.Type));
        Expression assignWhenNull = !member.SkipsNull && AssignsNullNestedValue(member)
            ? WriteMember(member, Expression.Constant(null, member.Type))
            : KeepPassedValue(member);
        return Expression.Block(
            [value],
            Expression.Assign(value, ReadSource(member)),
            Expression.IfThenElse(isNotNull, assignMapped, assignWhenNull));
    }

    /// <summary>The destination already mapped for <paramref name="value"/>, else the child map's result.</summary>
    /// <remarks>A leaf child's body runs in place; any other child runs through its compiled map.</remarks>
    private Expression MapThroughChild(Expression value, DirectChild child)
        => newInlinedBodyOf(child.Pair) is { } body
            ? ReuseOrRun(value, child.Destination, body)
            : Expression.Call(_ctx, nameof(MapperContext.MapOrReuse), null,
                value,
                Expression.Constant(child.Destination, typeof(Type)),
                Expression.Constant(null, typeof(object)),
                Expression.Constant(child.Map));

    /// <summary>The lookup of <c>MapOrReuse</c>, with the body of the child in place of its call.</summary>
    private Expression ReuseOrRun(Expression value, Type destination, LambdaExpression body)
    {
        var mapped = Expression.Variable(typeof(object), "mapped");
        var isMapped = Expression.Call(_ctx, nameof(MapperContext.TryGetMapped), null,
            value, Expression.Constant(destination, typeof(Type)), mapped);
        return Expression.Block(
            typeof(object),
            [mapped],
            Expression.Condition(
                isMapped,
                mapped,
                Expression.Invoke(body, value, Expression.Constant(null, typeof(object)), _ctx)));
    }

    // ── A collection member: a typed copy loop into a List<T> or T[] ──────────

    private Expression? AssignCollection(MemberPlan member)
    {
        if (ElementMapperFor(member) is not { } element)
            return null;

        Expression Write(Expression source)
            => WriteMember(member, CollectionLoopExpression.Copy(source, member.Type, element.Map, element.Repeats));

        var write = member.SkipsNull ? WriteWhenNotNull(member, ReadSource(member), Write) : Write(ReadSource(member));
        return Expression.IfThenElse(
            Expression.Property(_ctx, nameof(MapperContext.IsProxyMapping)), KeepPassedValue(member), write);
    }

    /// <summary>How the loop maps one element, and how it finds a repeat when only this list can repeat it.</summary>
    private sealed record ElementMap(Func<Expression, Expression> Map, InListRepeats? Repeats = null);

    /// <summary>Maps one element: copied as it is, or through its child map; null when neither applies.</summary>
    private ElementMap? ElementMapperFor(MemberPlan member)
    {
        var sourceElement = member.SourceElementType!;
        var destinationElement = member.DestinationElementType!;
        if (IsDirectlyAssignable(sourceElement, destinationElement))
            return new ElementMap(
                item => item.Type == destinationElement ? item : Expression.Convert(item, destinationElement));

        if (DirectChildCall.Of(member, children) is not { } child)
            return null;

        Func<Expression, Expression> mapElement = item => Expression.Condition(
            Expression.ReferenceEqual(item, Expression.Constant(null, sourceElement)),
            Expression.Constant(null, destinationElement),
            Expression.Convert(MapThroughChild(item, child), destinationElement));
        return new ElementMap(
            mapElement,
            analysis.RepeatsOnlyInItsList(destinationElement) ? new InListRepeats(_ctx, destinationElement) : null);
    }
}
