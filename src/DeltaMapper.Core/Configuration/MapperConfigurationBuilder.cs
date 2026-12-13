using System.Reflection;
using DeltaMapper.Middleware;
using DeltaMapper.Planning;
using DeltaMapper.Runtime;

namespace DeltaMapper.Configuration;

/// <summary>
/// Builder for constructing MapperConfiguration. Collects profiles and middleware,
/// then compiles all type maps into cached delegates at Build() time.
/// </summary>
public sealed class MapperConfigurationBuilder
{
    private readonly List<Profile> _profiles = [];
    private readonly List<IMappingMiddleware> _middlewares = [];
    private readonly Dictionary<(Type, Type), Func<object?, object?>> _typeConverters = new();

    /// <summary>
    /// Adds a mapping profile by type (instantiates via parameterless constructor).
    /// </summary>
    public MapperConfigurationBuilder AddProfile<TProfile>() where TProfile : Profile, new()
    {
        _profiles.Add(new TProfile());
        return this;
    }

    /// <summary>
    /// Adds an existing mapping profile instance.
    /// </summary>
    public MapperConfigurationBuilder AddProfile(Profile profile)
    {
        ArgumentNullException.ThrowIfNull(profile);
        _profiles.Add(profile);
        return this;
    }

    /// <summary>
    /// Scans the specified assembly for all concrete Profile subclasses
    /// with parameterless constructors and adds them to the configuration.
    /// When <paramref name="includeReferencedAssemblies"/> is <c>true</c>,
    /// also scans assemblies referenced by the given assembly.
    /// </summary>
    public MapperConfigurationBuilder AddProfilesFromAssembly(Assembly assembly, bool includeReferencedAssemblies = false)
    {
        ArgumentNullException.ThrowIfNull(assembly);
        var scanned = new HashSet<string>();
        ScanAssembly(assembly, scanned);

        if (includeReferencedAssemblies)
        {
            foreach (var referencedName in assembly.GetReferencedAssemblies())
            {
                try
                {
                    var referenced = Assembly.Load(referencedName);
                    ScanAssembly(referenced, scanned);
                }
                catch (FileNotFoundException) { }
                catch (FileLoadException) { }
                catch (BadImageFormatException)
                {
                    // Skip assemblies that fail to load (missing deps, wrong platform, etc.)
                }
            }
        }

        return this;
    }

    /// <summary>
    /// Scans the assembly containing <typeparamref name="T"/> for all concrete Profile subclasses.
    /// When <paramref name="includeReferencedAssemblies"/> is <c>true</c>,
    /// also scans assemblies referenced by that assembly.
    /// </summary>
    public MapperConfigurationBuilder AddProfilesFromAssemblyContaining<T>(bool includeReferencedAssemblies = false)
    {
        return AddProfilesFromAssembly(typeof(T).Assembly, includeReferencedAssemblies);
    }

    private void ScanAssembly(Assembly assembly, HashSet<string> scanned)
    {
        var assemblyName = assembly.FullName ?? assembly.GetName().Name ?? "";
        if (!scanned.Add(assemblyName))
            return;

        Type[] types;
        try
        {
            types = assembly.GetTypes();
        }
        catch (ReflectionTypeLoadException ex)
        {
            types = ex.Types.Where(t => t != null).ToArray()!;
        }

        var registeredTypes = new HashSet<Type>(_profiles.Select(p => p.GetType()));

        var profileTypes = types
            .Where(t => t.IsSubclassOf(typeof(Profile))
                      && !t.IsAbstract
                      && !t.IsGenericTypeDefinition
                      && !t.ContainsGenericParameters
                      && t.GetConstructor(Type.EmptyTypes) != null);

        foreach (var type in profileTypes)
        {
            if (registeredTypes.Add(type))
                _profiles.Add((Profile)Activator.CreateInstance(type)!);
        }
    }

    /// <summary>
    /// Registers a global type converter that applies across all maps
    /// when a source property of type <typeparamref name="TSource"/>
    /// maps to a destination property of type <typeparamref name="TDest"/>.
    /// </summary>
    public MapperConfigurationBuilder CreateTypeConverter<TSource, TDest>(Func<TSource, TDest> converter)
    {
        ArgumentNullException.ThrowIfNull(converter);
        _typeConverters[(typeof(TSource), typeof(TDest))] = src => src == null ? default(TDest) : (object?)converter((TSource)src);
        return this;
    }

    /// <summary>
    /// Registers a middleware component in the mapping pipeline.
    /// </summary>
    public MapperConfigurationBuilder Use<TMiddleware>() where TMiddleware : IMappingMiddleware, new()
    {
        _middlewares.Add(new TMiddleware());
        return this;
    }

    /// <summary>
    /// Compiles all registered profiles into an immutable MapperConfiguration.
    /// Each type map is resolved once into a member plan; the runtime delegates,
    /// projections and validation are all built from that plan.
    /// </summary>
    public MapperConfiguration Build()
    {
        List<TypeMapConfiguration> allTypeMaps = [];

        foreach (var profile in _profiles)
        {
            allTypeMaps.AddRange(profile.TypeMaps);
        }

        // Handle ReverseMap — generate inverse type maps with convention-only matching
        List<TypeMapConfiguration> reverseMaps = [];
        foreach (var tm in allTypeMaps)
        {
            if (tm.HasReverseMap)
            {
                reverseMaps.Add(new TypeMapConfiguration
                {
                    SourceType = tm.DestinationType,
                    DestinationType = tm.SourceType
                });
            }
        }
        allTypeMaps.AddRange(reverseMaps);

        if (allTypeMaps.Count == 0)
            throw new DeltaMapperException(
                "MapperConfiguration has no type maps registered. " +
                "Add at least one Profile with CreateMap<TSource, TDest>().");

        // Resolve each type map into a member plan once, then compile the runtime delegate from it
        var compiled = new Dictionary<(Type, Type), CompiledMap>();
        List<TypeMapPlan> plans = [];
        foreach (var tm in allTypeMaps)
        {
            var plan = MemberPlanResolver.Resolve(tm, _typeConverters);
            compiled[(tm.SourceType, tm.DestinationType)] = TypeMapCompiler.Compile(plan, _typeConverters);
            plans.Add(plan);
        }

        // Only the last registration for a pair is ever used, so only those are checked.
        var latestPlans = LatestPerPair(plans);
        var buildErrors = ConfigurationValidator.BuildErrors(latestPlans.Values);
        if (buildErrors.Count > 0)
            throw new DeltaMapperException(ConfigurationValidator.FormatErrors(buildErrors));

        return MapperConfiguration.CreateFromBuilder(compiled, _middlewares, latestPlans);
    }

    /// <summary>
    /// The plan of the last registration for each (source, destination) pair, in registration order of the pairs.
    /// Later registrations replace earlier ones, as in the compiled registry.
    /// </summary>
    private static Dictionary<(Type, Type), TypeMapPlan> LatestPerPair(IEnumerable<TypeMapPlan> plans)
    {
        var latest = new Dictionary<(Type, Type), TypeMapPlan>();
        foreach (var plan in plans)
            latest[(plan.SourceType, plan.DestinationType)] = plan;
        return latest;
    }
}
