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
    Func<MemberPlan, ValueResolver?> resolverFor,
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

    /// <summary>A plain copy typed as the parameter, else an object: the resolver's value or the fallback.</summary>
    private Expression ArgumentValue(MemberPlan parameter)
    {
        if (parameter.EmptyCollectionType is { } collectionType)
            return Expression.Convert(Expression.New(collectionType), typeof(object));
        if (parameter.IsPlainCopy && parameter.Conversion == ConversionKind.Direct
            && ConstructorCallExpression.CanBeTyped(parameter.Type))
            return DirectValue(parameter);

        Expression fallback = Expression.Constant(parameter.Fallback, typeof(object));
        if (ResolverOf(parameter) is not { } resolver)
            return fallback;

        var value = Expression.Variable(typeof(object), "value");
        return Expression.Block(
            [value],
            Expression.Assign(value, Expression.Invoke(Expression.Constant(resolver), _source, _ctx)),
            Expression.Condition(Expression.ReferenceEqual(value, Expression.Constant(Skip)), fallback, value));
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
            _resolvers[member] = resolver = resolverFor(member);
        return resolver;
    }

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

    private Expression AssignDirect(MemberPlan member) => WriteMember(member, DirectValue(member));

    private Expression DirectValue(MemberPlan member)
    {
        var value = ReadSource(member);
        return value.Type == member.Type ? value : Expression.Convert(value, member.Type);
    }

    private Expression AssignResolved(MemberPlan member, ValueResolver resolver)
    {
        var value = Expression.Variable(typeof(object), "value");
        return Expression.Block(
            [value],
            Expression.Assign(value, Expression.Invoke(Expression.Constant(resolver), _source, _ctx)),
            Expression.IfThen(
                Expression.ReferenceNotEqual(value, Expression.Constant(Skip)),
                WriteMember(member, value)));
    }

    // ── A nested member: null, identity check, then the child's compiled map ──

    private Expression? AssignNested(MemberPlan member)
    {
        if (DirectChildCall.Of(member, children) is not { } child)
            return null;

        var value = Expression.Variable(member.SourceValueType!, "nested");
        var assignMapped = WriteMember(member, MapThroughChild(value, child));
        var isNotNull = Expression.ReferenceNotEqual(value, Expression.Constant(null, value.Type));
        Expression assignWhenNull = AssignsNullNestedValue(member)
            ? WriteMember(member, Expression.Constant(null, member.Type))
            : Expression.Empty();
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

        var copy = CollectionLoopExpression.Copy(ReadSource(member), member.Type, element.Map, element.Repeats);
        return Expression.IfThen(
            Expression.Not(Expression.Property(_ctx, nameof(MapperContext.IsProxyMapping))),
            WriteMember(member, copy));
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
