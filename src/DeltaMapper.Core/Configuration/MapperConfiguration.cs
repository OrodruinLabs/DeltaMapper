using System.Collections.Concurrent;
using System.Collections.Frozen;
using System.Diagnostics.CodeAnalysis;
using System.Linq.Expressions;
using DeltaMapper.Configuration;
using DeltaMapper.Configuration.Strict;
using DeltaMapper.Middleware;
using DeltaMapper.Planning;
using DeltaMapper.Projection;
using DeltaMapper.Runtime;

namespace DeltaMapper;

/// <summary>Holds compiled mapping configuration. Created at startup, immutable after construction.</summary>
public sealed class MapperConfiguration
{
    private static readonly IReadOnlyDictionary<string, object?> NoParameters = FrozenDictionary<string, object?>.Empty;

    private readonly FrozenDictionary<(Type, Type), CompiledMap> _registry;
    private readonly MappingPipeline _pipeline;
    private readonly bool _hasMiddleware;
    private readonly IReadOnlyList<TypeMapPlan> _planList;
    private readonly FrozenDictionary<(Type, Type), TypeMapPlan> _plans;
    private readonly ConcurrentDictionary<(Type, Type), ProjectionTemplate> _projections = new();
    private readonly ConcurrentDictionary<(Type, Type, Type), Type?> _instanceMapSources = new();
    private readonly ConcurrentDictionary<(Type, Type), bool> _instanceMapCandidates = new();
    private readonly Lazy<IReadOnlyList<TypeMapInfo>> _typeMaps;
    private readonly IReadOnlyList<DuplicateRegistration> _duplicateRegistrations;

    private MapperConfiguration(
        FrozenDictionary<(Type, Type), CompiledMap> registry,
        MappingPipeline pipeline,
        bool hasMiddleware,
        FrozenDictionary<(Type, Type), TypeMapPlan> plans,
        IReadOnlyList<TypeMapPlan> planList,
        ServiceSlots serviceSlots,
        IReadOnlyList<DuplicateRegistration> duplicateRegistrations)
    {
        _registry = registry;
        _pipeline = pipeline;
        _hasMiddleware = hasMiddleware;
        _planList = planList;
        _plans = plans;
        _duplicateRegistrations = duplicateRegistrations;
        _typeMaps = new Lazy<IReadOnlyList<TypeMapInfo>>(BuildTypeMaps);
        ReadOnlyContext = MapperContext.ReadOnly(this);
        Routes = new PairRoutes(this);
        ServiceSlots = serviceSlots;
    }

    /// <summary>Creates an empty configuration.</summary>
    internal MapperConfiguration()
    {
        _registry = new Dictionary<(Type, Type), CompiledMap>().ToFrozenDictionary();
        _pipeline = new MappingPipeline([]);
        _hasMiddleware = false;
        _planList = [];
        _plans = new Dictionary<(Type, Type), TypeMapPlan>().ToFrozenDictionary();
        _duplicateRegistrations = [];
        _typeMaps = new Lazy<IReadOnlyList<TypeMapInfo>>(BuildTypeMaps);
        ReadOnlyContext = MapperContext.ReadOnly(this);
        Routes = new PairRoutes(this);
        ServiceSlots = ServiceSlots.None;
    }

    /// <summary>Creates a MapperConfiguration by scanning profiles and compiling all mappings.</summary>
    public static MapperConfiguration Create(Action<MapperConfigurationBuilder> configure)
    {
        var builder = new MapperConfigurationBuilder();
        configure(builder);
        return builder.Build();
    }

    /// <summary>Creates an IMapper instance from this configuration.</summary>
    /// <exception cref="DeltaMapperException">A member needs a resolver or converter from a provider.</exception>
    public IMapper CreateMapper()
        => ServiceSlots.Count == 0 ? new Mapper(this, null) : throw MissingProvider();

    /// <summary>Creates an IMapper whose resolvers and converters are built from <paramref name="services"/>.</summary>
    /// <param name="services">The provider that holds the resolvers, converters and the services they read.</param>
    /// <remarks>A mapper per scope keeps scoped services in their scope and needs no warm-up.</remarks>
    public IMapper CreateMapper(IServiceProvider services)
    {
        ArgumentNullException.ThrowIfNull(services);
        return new Mapper(this, services);
    }

    private DeltaMapperException MissingProvider()
        => new($"The member resolvers and type converters {string.Join(", ", ServiceSlots.Types.Select(TypeDisplay.Name))} are built from a service provider, " +
               "and CreateMapper() has none. Register the configuration with services.AddDeltaMapper(...) and take IMapper " +
               "from the container, or call CreateMapper(IServiceProvider) with the provider that holds them.");

    internal bool HasMiddleware => _hasMiddleware;

    /// <summary>True when the configuration holds a map compiled from a runtime profile.</summary>
    internal bool HasCompiledMaps => _registry.Count > 0;

    /// <summary>The one context shared by calls of maps that keep no state in it; it is never written.</summary>
    internal MapperContext ReadOnlyContext { get; }

    /// <summary>The routes every mapper of this configuration shares, whichever provider it is bound to.</summary>
    internal PairRoutes Routes { get; }

    /// <summary>The resolvers and converters the maps use, each with its slot; empty when no map has one.</summary>
    internal ServiceSlots ServiceSlots { get; }

    internal object Execute(object source, Type srcType, Type dstType, MapperContext ctx)
        => Execute(source, srcType, dstType, ctx, null);

    internal object Execute(object source, Type srcType, Type dstType, MapperContext ctx, object? existingDest)
    {
        if (!_hasMiddleware)
            return ExecuteCore(source, srcType, dstType, ctx, existingDest);
        return ExecuteThroughPipeline(source, srcType, dstType, ctx, existingDest);
    }

    /// <summary>Holds the pipeline closure here so a call without middleware never allocates it.</summary>
    private object ExecuteThroughPipeline(
        object source, Type srcType, Type dstType, MapperContext ctx, object? existingDest)
        => _pipeline.Execute(source, dstType, ctx, () => ExecuteCore(source, srcType, dstType, ctx, existingDest));

    /// <summary>Maps onto an existing destination in one lookup; a generated-only pair gets no context.</summary>
    internal object ExecuteOntoExisting(
        object source, Type srcType, Type dstType, object destination,
        IServiceProvider? services, IReadOnlyDictionary<string, object?>? parameters)
    {
        if (_hasMiddleware)
            return ExecuteThroughPipeline(source, srcType, dstType, MapperContext.TrackingAll(this, services, parameters), destination);

        if (_registry.TryGetValue((srcType, dstType), out var compiledMap))
            return compiledMap.Execute(source, destination, MapperContext.ForExistingDestination(this, compiledMap, services, parameters));

        return TryExecuteGenerated(source, srcType, dstType, null, destination, out var generated)
            ? generated
            : ExecuteOntoExisting(source, MappedBaseOrThrow(srcType, dstType), dstType, destination, services, parameters);
    }

    private object ExecuteCore(object source, Type srcType, Type dstType, MapperContext ctx, object? existingDest)
    {
        StackHeadroom.EnsureForMap(srcType, dstType);

        // Compiled maps take precedence over source-generated delegates, so BeforeMap and AfterMap apply.
        if (_registry.TryGetValue((srcType, dstType), out var compiledMap))
            return ctx.MapOrReuse(source, dstType, existingDest, compiledMap);

        return TryExecuteGenerated(source, srcType, dstType, ctx, existingDest, out var generated)
            ? generated
            : ExecuteCore(source, MappedBaseOrThrow(srcType, dstType), dstType, ctx, existingDest);
    }

    /// <summary>Reuses a source the call already mapped, or runs the source-generated route.</summary>
    private static bool TryExecuteGenerated(
        object source, Type srcType, Type dstType, MapperContext? ctx, object? existingDest,
        [NotNullWhen(true)] out object? result)
    {
        if (ctx is not null && ctx.TryGetMapped(source, dstType, out result))
            return true;

        // Fall back to source-generated code registered via GeneratedMapRegistry
        if (!GeneratedMapRegistry.TryGetPair(srcType, dstType, out var pair))
        {
            result = null;
            return false;
        }

        if (pair.Factory is { } factory && (existingDest is null || factory.FillsOnlyByInitializer()))
        {
            result = CreateWithFactory(source, dstType, ctx, factory.Boxed);
            return true;
        }

        if (pair.Action is { } action)
        {
            var destination = existingDest ?? action.CreateDestination();
            ctx?.Register(source, dstType, destination);
            action.Map(source, destination);
            result = destination;
            return true;
        }

        result = null;
        return false;
    }

    /// <summary>The nearest class up the source's chain with a compiled map to the destination.</summary>
    /// <remarks>A value maps with its nearest mapped class; with none, the pair's missing map is thrown.</remarks>
    private Type MappedBaseOrThrow(Type srcType, Type dstType)
        => NearestMappedBase(srcType, dstType) ?? throw DeltaMapperException.ForMissingMapping(srcType, dstType);

    private Type? NearestMappedBase(Type srcType, Type dstType) => InstanceMapSource(typeof(object), srcType, dstType);

    /// <summary>Builds the destination with the generated factory; a null context registers nothing.</summary>
    private static object CreateWithFactory(
        object source, Type dstType, MapperContext? ctx, Func<object, object> factory)
    {
        var destination = factory(source);
        ctx?.Register(source, dstType, destination);
        return destination;
    }

    internal bool HasMap(Type srcType, Type dstType) => _registry.ContainsKey((srcType, dstType));

    /// <summary>The nearest mapped type on the instance's class chain that implements the interface.</summary>
    /// <remarks>The walk stops at the first type that does not implement it; null when none has a map.</remarks>
    internal Type? InstanceMapSource(Type declared, Type instanceType, Type dstType)
        => _instanceMapSources.GetOrAdd(
            (declared, instanceType, dstType),
            static (key, config) => config.NearestMappedType(key.Item1, key.Item2, key.Item3),
            this);

    private Type? NearestMappedType(Type declared, Type instanceType, Type dstType)
    {
        for (var type = instanceType; type != null && declared.IsAssignableFrom(type); type = type.BaseType)
        {
            if (HasMap(type, dstType))
                return type;
        }

        return null;
    }

    /// <summary>Chooses the map for values held as <paramref name="declared"/> that map to the destination.</summary>
    /// <remarks>A declared pair map, compiled or generated, wins; an interface without one maps by instance.</remarks>
    internal MapSourceSelector SelectMapSource(Type declared, Type dstType)
    {
        var (source, destination) = TypeInspection.ElementMapPair(declared, dstType);
        return new(this, source, destination, source.IsInterface && !HasPairMap(source, destination));
    }

    /// <summary>Maps an element; an interface element with no map of its own uses its instance's map.</summary>
    /// <remarks>With no map for the instance either, the declared pair's missing-map error is thrown.</remarks>
    internal object ExecuteElement(object element, in MapSourceSelector selector, MapperContext ctx)
        => Execute(element, selector.For(element.GetType()) ?? selector.Declared, selector.Destination, ctx);

    /// <summary>True when elements of the source type can map to the destination type, by pair or instance.</summary>
    internal bool CanMapElements(Type srcElement, Type dstElement)
    {
        var pair = TypeInspection.ElementMapPair(srcElement, dstElement);
        return CanMap(pair.Source, pair.Destination)
               || _instanceMapCandidates.GetOrAdd(
                   pair,
                   static (key, config) => TypeInspection.HasInstanceMapCandidate(config._registry.Keys, key.Item1, key.Item2),
                   this);
    }

    /// <summary>True when a member's elements are copied as they are or map by pair or instance.</summary>
    internal bool CanMapOrCopyElements(Type srcElement, Type dstElement)
        => TypeInspection.IsDirectlyAssignable(srcElement, dstElement) || CanMapElements(srcElement, dstElement);

    /// <summary>True when Map has a compiled or a generated map for exactly this pair.</summary>
    internal bool HasPairMap(Type srcType, Type dstType)
        => HasMap(srcType, dstType) || GeneratedMapRegistry.HasMapping(srcType, dstType);

    /// <summary>True when Map can run the pair: its own map, or else the map of its nearest mapped base.</summary>
    internal bool CanMap(Type srcType, Type dstType)
        => HasPairMap(srcType, dstType) || NearestMappedBase(srcType, dstType) is not null;

    /// <summary>True when the map Map runs for the pair links a derived map that may fill another type.</summary>
    internal bool DispatchesToDerivedMaps(Type srcType, Type dstType)
    {
        var mapped = HasPairMap(srcType, dstType) ? srcType : NearestMappedBase(srcType, dstType);
        return mapped is not null && GetPlan(mapped, dstType) is { Links.Count: > 0 };
    }

    /// <summary>The compiled map of the pair, which runs without the middleware pipeline.</summary>
    internal bool TryGetMap(Type srcType, Type dstType, [NotNullWhen(true)] out CompiledMap? map)
        => _registry.TryGetValue((srcType, dstType), out map);

    /// <summary>The pair's member plan, or null (an explicit map beats a ReverseMap; the last explicit wins).</summary>
    internal TypeMapPlan? GetPlan(Type srcType, Type dstType)
    {
        _plans.TryGetValue((srcType, dstType), out var plan);
        return plan;
    }

    /// <summary>Returns the cached, immutable projection of a map without parameters; safe to share.</summary>
    /// <remarks>Throws <see cref="DeltaMapperException"/> when the map is missing or a member cannot project.</remarks>
    public Expression<Func<TSource, TDestination>> GetProjection<TSource, TDestination>()
        => GetProjection<TSource, TDestination>(NoParameters);

    /// <summary>Returns the projection expression of a registered map for the given types.</summary>
    public LambdaExpression GetProjection(Type sourceType, Type destinationType)
        => GetProjection(sourceType, destinationType, NoParameters);

    /// <summary>Returns the map's projection with its parameters bound to <paramref name="parameters"/>.</summary>
    /// <remarks>Throws <see cref="DeltaMapperException"/> naming a parameter that is missing or mistyped.</remarks>
    public Expression<Func<TSource, TDestination>> GetProjection<TSource, TDestination>(IReadOnlyDictionary<string, object?> parameters)
        => (Expression<Func<TSource, TDestination>>)GetProjection(typeof(TSource), typeof(TDestination), parameters);

    /// <summary>Returns the projection for the types, binding <paramref name="parameters"/>.</summary>
    public LambdaExpression GetProjection(Type sourceType, Type destinationType, IReadOnlyDictionary<string, object?> parameters)
    {
        ArgumentNullException.ThrowIfNull(sourceType);
        ArgumentNullException.ThrowIfNull(destinationType);
        ArgumentNullException.ThrowIfNull(parameters);
        return TemplateFor(sourceType, destinationType).Bind(parameters);
    }

    /// <summary>The pair's projection template, built on first use and shared by every caller.</summary>
    [UnconditionalSuppressMessage("Trimming", "IL2026", Justification = RuntimeMapMessages.ReachedOnlyForCreateMap)]
    [UnconditionalSuppressMessage("AOT", "IL3050", Justification = RuntimeMapMessages.ReachedOnlyForCreateMap)]
    private ProjectionTemplate TemplateFor(Type sourceType, Type destinationType)
        => _projections.TryGetValue((sourceType, destinationType), out var cached)
            ? cached
            : Cache(sourceType, destinationType, ProjectionBuilder.Build(sourceType, destinationType, this));

    [UnconditionalSuppressMessage("Trimming", "IL2026", Justification = RuntimeMapMessages.ReachedOnlyForCreateMap)]
    [UnconditionalSuppressMessage("AOT", "IL3050", Justification = RuntimeMapMessages.ReachedOnlyForCreateMap)]
    private ProjectionTemplate Cache(Type sourceType, Type destinationType, LambdaExpression built)
        => _projections.GetOrAdd((sourceType, destinationType), static (_, expression) => ProjectionTemplate.From(expression), built);

    /// <summary>Every registered map, reverse maps included, with how each destination member is bound.</summary>
    /// <remarks>Built once on first call; the same read-only list is returned after.</remarks>
    public IReadOnlyList<TypeMapInfo> GetTypeMaps() => _typeMaps.Value;

    private IReadOnlyList<TypeMapInfo> BuildTypeMaps() => _planList.Select(ToInfo).ToArray();

    private TypeMapInfo ToInfo(TypeMapPlan plan)
    {
        var configuration = plan.Configuration;
        var members = plan.Members.Select(m =>
        {
            // A member no source value can reach is Unmapped: Map assigns it nothing and validation reports it.
            var kind = m.IsMapped ? m.Kind : MemberMapKind.Unmapped;
            return new MemberMapInfo(
                m.Name,
                m.Type,
                m.Parameter != null,
                kind,
                kind is MemberMapKind.Explicit or MemberMapKind.Ignored or MemberMapKind.Unmapped or MemberMapKind.Unflattened
                    ? null
                    : m.Source?.ToString(),
                m.GetSourcePaths(),
                m.ReadsWholeSource,
                kind == MemberMapKind.Explicit ? m.Configuration?.SourceExpression : null,
                kind is MemberMapKind.Ignored or MemberMapKind.Unmapped ? null : m.SourceValueType,
                m.HasCondition,
                m.HasDefaultValue);
        }).ToArray();

        return new TypeMapInfo(
            plan.SourceType,
            plan.DestinationType,
            configuration.MemberValidation,
            plan.Constructor != null && plan.ConstructorParameters.Count > 0,
            CanProject(plan),
            plan.RunsCustomCode,
            plan.IncludedMembers.Select(p => p.Name).ToArray(),
            ProjectionParametersOf(plan),
            members);
    }

    /// <summary>True when the map and every derived map it links can project.</summary>
    private bool CanProject(TypeMapPlan plan)
        => plan.ProjectionBlocker == null && plan.Links.All(link => CanProject(_plans[link]));

    /// <summary>What the projection needs, nested and element maps included; empty when it cannot be built.</summary>
    /// <remarks>Only the parameter rule's own error propagates; the template is cached for GetProjection.</remarks>
    [UnconditionalSuppressMessage("Trimming", "IL2026", Justification = RuntimeMapMessages.ReachedOnlyForCreateMap)]
    [UnconditionalSuppressMessage("AOT", "IL3050", Justification = RuntimeMapMessages.ReachedOnlyForCreateMap)]
    private IReadOnlyDictionary<string, Type> ProjectionParametersOf(TypeMapPlan plan)
    {
        if (!CanProject(plan))
            return FrozenDictionary<string, Type>.Empty;

        if (_projections.TryGetValue((plan.SourceType, plan.DestinationType), out var cached))
            return cached.Parameters;

        LambdaExpression built;
        try
        {
            built = ProjectionBuilder.Build(plan.SourceType, plan.DestinationType, this);
        }
        catch (Exception)
        {
            // Listing never fails for a map that cannot project, whatever the reason; GetProjection reports it.
            return FrozenDictionary<string, Type>.Empty;
        }

        return Cache(plan.SourceType, plan.DestinationType, built).Parameters;
    }

    /// <summary>Validates registered maps by their <see cref="MemberList"/> mode; throws listing every error.</summary>
    /// <remarks>IncludeMembers maps are already checked at build; no projections are built.</remarks>
    public void AssertConfigurationIsValid() => AssertConfigurationIsValid(ValidationRules.Default);

    /// <summary>Runs the plain checks plus the opted-in <paramref name="rules"/>; throws listing every error.</summary>
    /// <remarks>The rules only add errors; what Map and ProjectTo return does not change.</remarks>
    public void AssertConfigurationIsValid(ValidationRules rules)
    {
        if (_planList.Count > 0)
            ValidatePlans(rules);
    }

    [UnconditionalSuppressMessage("Trimming", "IL2026", Justification = RuntimeMapMessages.ReachedOnlyForCreateMap)]
    [UnconditionalSuppressMessage("AOT", "IL3050", Justification = RuntimeMapMessages.ReachedOnlyForCreateMap)]
    private void ValidatePlans(ValidationRules rules)
    {
        var strictInput = new StrictInput(_planList, _duplicateRegistrations, this, rules);
        List<string> errors = [.. ConfigurationValidator.Validate(_planList), .. StrictValidator.Validate(strictInput)];
        if (errors.Count > 0)
        {
            throw new DeltaMapperException(ConfigurationValidator.FormatErrors(errors));
        }
    }

    /// <summary>Creates the final immutable configuration from one plan per source and destination pair.</summary>
    internal static MapperConfiguration CreateFromBuilder(
        Dictionary<(Type, Type), CompiledMap> maps,
        IReadOnlyList<IMappingMiddleware> middlewares,
        Dictionary<(Type, Type), TypeMapPlan> plans,
        ServiceSlots serviceSlots,
        IReadOnlyList<DuplicateRegistration> duplicateRegistrations)
        => new(maps.ToFrozenDictionary(), new MappingPipeline(middlewares), middlewares.Count > 0,
            plans.ToFrozenDictionary(), plans.Values.ToList(), serviceSlots, duplicateRegistrations);
}
