using System.Collections.Concurrent;
using System.Collections.Frozen;
using System.Linq.Expressions;
using DeltaMapper.Configuration;
using DeltaMapper.Middleware;
using DeltaMapper.Planning;
using DeltaMapper.Projection;
using DeltaMapper.Runtime;

namespace DeltaMapper;

/// <summary>
/// Holds compiled mapping configuration. Created at startup, immutable after construction.
/// </summary>
public sealed class MapperConfiguration
{
    private readonly FrozenDictionary<(Type, Type), CompiledMap> _registry;
    private readonly MappingPipeline _pipeline;
    private readonly bool _hasMiddleware;
    private readonly IReadOnlyList<TypeMapPlan> _planList;
    private readonly FrozenDictionary<(Type, Type), TypeMapPlan> _plans;
    private readonly ConcurrentDictionary<(Type, Type), LambdaExpression> _projections = new();
    private readonly Lazy<IReadOnlyList<TypeMapInfo>> _typeMaps;

    private MapperConfiguration(
        FrozenDictionary<(Type, Type), CompiledMap> registry,
        MappingPipeline pipeline,
        bool hasMiddleware,
        IReadOnlyList<TypeMapPlan> planList,
        FrozenDictionary<(Type, Type), TypeMapPlan> plans)
    {
        _registry = registry;
        _pipeline = pipeline;
        _hasMiddleware = hasMiddleware;
        _planList = planList;
        _plans = plans;
        _typeMaps = new Lazy<IReadOnlyList<TypeMapInfo>>(BuildTypeMaps);
    }

    /// <summary>
    /// Internal parameterless constructor for creating an empty configuration.
    /// Used by MapperContext tests and middleware pipeline tests.
    /// </summary>
    internal MapperConfiguration()
    {
        _registry = new Dictionary<(Type, Type), CompiledMap>().ToFrozenDictionary();
        _pipeline = new MappingPipeline([]);
        _hasMiddleware = false;
        _planList = [];
        _plans = new Dictionary<(Type, Type), TypeMapPlan>().ToFrozenDictionary();
        _typeMaps = new Lazy<IReadOnlyList<TypeMapInfo>>(BuildTypeMaps);
    }

    /// <summary>
    /// Creates a MapperConfiguration by scanning profiles and compiling all mappings.
    /// </summary>
    public static MapperConfiguration Create(Action<MapperConfigurationBuilder> configure)
    {
        var builder = new MapperConfigurationBuilder();
        configure(builder);
        return builder.Build();
    }

    /// <summary>
    /// Creates an IMapper instance from this configuration.
    /// </summary>
    public IMapper CreateMapper() => new Mapper(this);

    internal bool HasMiddleware => _hasMiddleware;

    internal object Execute(object source, Type srcType, Type dstType, MapperContext ctx)
    {
        if (!_hasMiddleware)
            return ExecuteCore(source, srcType, dstType, ctx, null);
        return _pipeline.Execute(source, dstType, ctx, () => ExecuteCore(source, srcType, dstType, ctx, null));
    }

    internal object Execute(object source, Type srcType, Type dstType, MapperContext ctx, object? existingDest)
    {
        if (!_hasMiddleware)
            return ExecuteCore(source, srcType, dstType, ctx, existingDest);
        return _pipeline.Execute(source, dstType, ctx, () => ExecuteCore(source, srcType, dstType, ctx, existingDest));
    }

    private object ExecuteCore(object source, Type srcType, Type dstType, MapperContext ctx, object? existingDest)
    {
        // Check circular reference
        if (ctx.TryGetMapped(source, dstType, out var cached))
            return cached!;

        // Compiled maps (with hooks/middleware) take precedence over source-generated delegates
        // so that BeforeMap/AfterMap and other pipeline behaviours are honoured when explicitly configured.
        if (_registry.TryGetValue((srcType, dstType), out var compiledMap))
            return compiledMap.Execute(source, existingDest, ctx);

        // Fall back to source-generated delegates registered via GeneratedMapRegistry
        if (GeneratedMapRegistry.TryGet(srcType, dstType, out var generatedDelegate))
        {
            var destination = existingDest ?? Activator.CreateInstance(dstType)
                ?? throw new InvalidOperationException($"Cannot create an instance of '{dstType.FullName}'.");
            ctx.Register(source, dstType, destination);
            generatedDelegate!(source, destination);
            return destination;
        }

        throw DeltaMapperException.ForMissingMapping(srcType, dstType);
    }

    internal bool HasMap(Type srcType, Type dstType) => _registry.ContainsKey((srcType, dstType));

    /// <summary>
    /// Returns the resolved member plan for the given pair (the last registration wins), or null.
    /// </summary>
    internal TypeMapPlan? GetPlan(Type srcType, Type dstType)
    {
        _plans.TryGetValue((srcType, dstType), out var plan);
        return plan;
    }

    /// <summary>
    /// Returns the projection expression for a registered map, for use with
    /// <see cref="Queryable.Select{TSource, TResult}(IQueryable{TSource}, Expression{Func{TSource, TResult}})"/>.
    /// The expression is built once per type pair and cached; it is immutable and safe to share.
    /// Throws <see cref="DeltaMapperException"/> when no map is registered, or when the map has a member
    /// a projection cannot express (BeforeMap, AfterMap, ConstructUsing, Condition, a nested or element type
    /// without a map, a dictionary that needs conversion, a type converter on a pair with no other conversion, or a
    /// pair that is neither numeric, enum nor a struct with a map and has no conversion). A numeric or enum pair
    /// that <c>Map</c> does not convert is cast, as in 1.2.0. A failed build is not cached.
    /// </summary>
    public Expression<Func<TSource, TDestination>> GetProjection<TSource, TDestination>()
        => (Expression<Func<TSource, TDestination>>)GetProjection(typeof(TSource), typeof(TDestination));

    /// <summary>
    /// Returns the projection expression for a registered map. The result is an
    /// <c>Expression&lt;Func&lt;TSource, TDestination&gt;&gt;</c>; see <see cref="GetProjection{TSource, TDestination}"/>.
    /// </summary>
    public LambdaExpression GetProjection(Type sourceType, Type destinationType)
    {
        ArgumentNullException.ThrowIfNull(sourceType);
        ArgumentNullException.ThrowIfNull(destinationType);
        return _projections.GetOrAdd(
            (sourceType, destinationType),
            static (key, config) => ProjectionBuilder.Build(key.Item1, key.Item2, config),
            this);
    }

    /// <summary>
    /// Every registered map, one per source and destination pair (reverse maps included), with how each
    /// destination member is bound. Built once on first call; the same read-only list is returned after.
    /// </summary>
    public IReadOnlyList<TypeMapInfo> GetTypeMaps() => _typeMaps.Value;

    private IReadOnlyList<TypeMapInfo> BuildTypeMaps() => _planList.Select(ToInfo).ToArray();

    private static TypeMapInfo ToInfo(TypeMapPlan plan)
    {
        var configuration = plan.Configuration;
        var members = plan.Members.Select(m =>
        {
            // A member no source value can reach is Unmapped: Map assigns it nothing (a constructor parameter
            // gets its fallback) and validation reports it. Its SourcePaths still list the source member its name
            // matched, which ProjectTo reads.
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
            plan.ProjectionBlocker == null,
            plan.RunsCustomCode,
            plan.IncludedMembers.Select(p => p.Name).ToArray(),
            members);
    }

    /// <summary>
    /// Validates registered type maps according to each map's MemberList mode.
    /// MemberList.Destination (default): all destination members must be mapped.
    /// MemberList.Source: all source properties must be consumed; an included member counts by its own properties.
    /// MemberList.Both: both checks.
    /// MemberList.None: skip validation entirely.
    /// Maps that use IncludeMembers are already checked when the configuration is built: a member more than one
    /// source could fill, or a member configured by more than one ForMember call, stops the build.
    /// Throws DeltaMapperException listing every error. Builds no projections.
    /// </summary>
    public void AssertConfigurationIsValid()
    {
        var errors = ConfigurationValidator.Validate(_planList);
        if (errors.Count > 0)
        {
            throw new DeltaMapperException(ConfigurationValidator.FormatErrors(errors));
        }
    }

    /// <summary>
    /// Called by MapperConfigurationBuilder.Build() to create the final immutable configuration.
    /// <paramref name="plans"/> holds one plan per (source, destination) pair, in registration order of the pairs.
    /// </summary>
    internal static MapperConfiguration CreateFromBuilder(
        Dictionary<(Type, Type), CompiledMap> maps,
        IReadOnlyList<IMappingMiddleware> middlewares,
        Dictionary<(Type, Type), TypeMapPlan> plans)
        => new(maps.ToFrozenDictionary(), new MappingPipeline(middlewares), middlewares.Count > 0,
            plans.Values.ToList(), plans.ToFrozenDictionary());
}
