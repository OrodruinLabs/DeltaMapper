using System.Linq.Expressions;
using System.Reflection;
using DeltaMapper.Planning;
using static DeltaMapper.Planning.TypeInspection;
using static DeltaMapper.Runtime.BoxedCasts;
using static DeltaMapper.Runtime.MemberValueResolvers;

namespace DeltaMapper.Runtime;

/// <summary>Builds the one expression that creates, fills and returns the destination of a map.</summary>
/// <remarks>Direct, nested and collection members are emitted inline; every other member runs its resolver.</remarks>
internal sealed class TypeMapExpressionBuilder(
    TypeMapPlan plan,
    InlinableChildren children,
    MapIdentity identity,
    Func<MemberPlan, ValueResolver?> resolverFor)
{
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

    private delegate Expression PropertyWrite(Expression boxedDestination, MemberExpression member, Expression value);

    private Type DestinationType => plan.DestinationType;

    internal Expression<Func<object, object?, MapperContext, object>> Build()
    {
        List<ParameterExpression> locals = [_typedSource, _destination];
        List<Expression> body =
        [
            Expression.Assign(_typedSource, Expression.Convert(_source, plan.SourceType)),
            CreateDestination(),
        ];
        if (_typedDestination != null)
        {
            locals.Add(_typedDestination);
            body.Add(Expression.Assign(_typedDestination, CastDestination(_destination, DestinationType)));
        }

        body.Add(RegisterDestination());
        AddHook(body, plan.Configuration.BeforeMapAction);
        body.AddRange(plan.Properties.Select(MapMember).OfType<Expression>());
        AddHook(body, plan.Configuration.AfterMapAction);
        body.Add(_destination);

        return Expression.Lambda<Func<object, object?, MapperContext, object>>(
            Expression.Block(locals, body),
            _source, _existing, _ctx);
    }

    // ── The destination: built by its constructor, or the passed one, or a new one ──

    private Expression CreateDestination()
        => plan.Constructor == null
            ? Expression.Assign(_destination, CreateWithoutConstructor())
            : ConstructDestination(plan.Constructor);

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
        var construction = identity.GuardsConstruction ? GuardConstruction(body) : Expression.Block(body);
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
        if (IsPlainCopy(parameter) && parameter.Conversion == ConversionKind.Direct
            && ConstructorCallExpression.CanBeTyped(parameter.Type))
            return DirectValue(parameter);

        Expression fallback = Expression.Constant(parameter.Fallback, typeof(object));
        if (resolverFor(parameter) is not { } resolver)
            return fallback;

        var value = Expression.Variable(typeof(object), "value");
        return Expression.Block(
            [value],
            Expression.Assign(value, Expression.Invoke(Expression.Constant(resolver), _source, _ctx)),
            Expression.Condition(Expression.ReferenceEqual(value, Expression.Constant(Skip)), fallback, value));
    }

    private Expression RegisterDestination()
    {
        Expression register = Expression.Call(_ctx, nameof(MapperContext.Register), null,
            _source, Expression.Constant(DestinationType, typeof(Type)), _destination);
        return MapperContext.RecordsOnlyWhenTrackingAll(identity.Registration)
            ? Expression.IfThen(Expression.Property(_ctx, nameof(MapperContext.TracksAll)), register)
            : register;
    }

    private void AddHook(List<Expression> body, Action<object, object>? hook)
    {
        if (hook != null)
            body.Add(Expression.Invoke(Expression.Constant(hook), _source, _destination));
    }

    private MemberExpression DestinationMember(MemberPlan member)
        => Expression.Property(_typedDestination ?? CastDestination(_destination, DestinationType), member.Property!);

    // ── One member: inline when it is a plain copy, else through its resolver ──

    private Expression? MapMember(MemberPlan member)
    {
        var inline = IsPlainCopy(member)
            ? member.Conversion switch
            {
                ConversionKind.Direct => AssignDirect(member),
                ConversionKind.NestedMap => AssignNested(member),
                ConversionKind.Collection => AssignCollection(member),
                _ => null,
            }
            : null;
        if (inline != null)
            return inline;

        var resolver = resolverFor(member);
        return resolver == null ? null : AssignResolved(member, resolver);
    }

    private static bool IsPlainCopy(MemberPlan member)
        => member is { Kind: MemberMapKind.SourceMember, HasCondition: false };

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
        if (member.NestedSource == NestedSource.ByInstance
            || !children.TryGet(member.SourceValueType!, member.Type, out var child))
            return null;

        var value = Expression.Variable(member.SourceValueType!, "nested");
        var assignMapped = WriteMember(member, MapThroughChild(value, member.Type, child));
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
    private Expression MapThroughChild(Expression value, Type destinationType, CompiledMap child)
        => Expression.Call(_ctx, nameof(MapperContext.MapOrReuse), null,
            value,
            Expression.Constant(destinationType, typeof(Type)),
            Expression.Constant(null, typeof(object)),
            Expression.Constant(child));

    // ── A collection member: a typed copy loop into a List<T> or T[] ──────────

    private Expression? AssignCollection(MemberPlan member)
    {
        var sourceElement = member.SourceElementType!;
        var destinationElement = member.DestinationElementType!;
        if (!IsListOrArrayOf(member.Source!.Properties[0].PropertyType, sourceElement)
            || !IsListOrArrayOf(member.Type, destinationElement)
            || ElementMapperFor(sourceElement, destinationElement) is not { } mapElement)
            return null;

        var copy = CollectionLoopExpression.Copy(ReadSource(member), member.Type, mapElement);
        return Expression.IfThen(
            Expression.Not(Expression.Property(_ctx, nameof(MapperContext.IsProxyMapping))),
            WriteMember(member, copy));
    }

    private static bool IsListOrArrayOf(Type collectionType, Type element)
        => collectionType == typeof(List<>).MakeGenericType(element) || collectionType == element.MakeArrayType();

    /// <summary>Maps one element: copied as it is, or through its child map; null when neither applies.</summary>
    private Func<Expression, Expression>? ElementMapperFor(Type sourceElement, Type destinationElement)
    {
        if (IsDirectlyAssignable(sourceElement, destinationElement))
            return item => item.Type == destinationElement ? item : Expression.Convert(item, destinationElement);

        // A null element of a non-nullable struct list is left to the resolver, which reports it as it always has.
        if (sourceElement.IsValueType || IsNonNullableValueType(destinationElement)
            || !children.TryGet(sourceElement, destinationElement, out var child))
            return null;

        return item => Expression.Condition(
            Expression.ReferenceEqual(item, Expression.Constant(null, sourceElement)),
            Expression.Constant(null, destinationElement),
            Expression.Convert(MapThroughChild(item, destinationElement, child), destinationElement));
    }
}
