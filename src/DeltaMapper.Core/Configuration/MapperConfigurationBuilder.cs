using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using System.Runtime.ExceptionServices;
using DeltaMapper.Configuration.Strict;
using DeltaMapper.Middleware;
using DeltaMapper.Planning;
using DeltaMapper.Runtime;

namespace DeltaMapper.Configuration;

/// <summary>Collects profiles and middleware, then compiles all type maps into cached delegates at Build().</summary>
public sealed class MapperConfigurationBuilder
{
    private List<AddedProfile> _profiles = [];
    private List<IMappingMiddleware> _middlewares = [];
    private Dictionary<(Type, Type), TypeConverterEntry> _typeConverters = new();
    private HashSet<Type> _middlewareTypesOfEarlierCalls = [];
    private int _call;
    private bool _fillsExistingDestinationsInPlace;
    private bool _usesGeneratedMaps;
    private bool _skipsNullSourceMembers;
    private bool _convertsSimpleTypes;

    /// <summary>Adds a mapping profile by type (instantiates via parameterless constructor).</summary>
    public MapperConfigurationBuilder AddProfile<TProfile>() where TProfile : Profile, new()
    {
        return WithConstructorErrorsAsThrown(() => AddProfile(new TProfile()));
    }

    /// <summary>Adds an existing mapping profile instance.</summary>
    public MapperConfigurationBuilder AddProfile(Profile profile)
    {
        ArgumentNullException.ThrowIfNull(profile);
        _profiles.Add(new AddedProfile(profile, _call));
        return this;
    }

    /// <summary>Adds every concrete Profile with a parameterless constructor from the assembly.</summary>
    /// <remarks>With <paramref name="includeReferencedAssemblies"/> true, it scans referenced assemblies too.</remarks>
    [RequiresUnreferencedCode(RuntimeMapMessages.ProfileScan)]
    public MapperConfigurationBuilder AddProfilesFromAssembly(Assembly assembly, bool includeReferencedAssemblies = false)
    {
        ArgumentNullException.ThrowIfNull(assembly);
        return WithConstructorErrorsAsThrown(() => AddScannedProfiles(assembly, includeReferencedAssemblies));
    }

    /// <summary>Runs <paramref name="add"/>; an error a profile's constructor throws arrives unwrapped.</summary>
    /// <remarks>Reflection wraps it in a <see cref="TargetInvocationException"/> that hides its message.</remarks>
    private static MapperConfigurationBuilder WithConstructorErrorsAsThrown(Func<MapperConfigurationBuilder> add)
    {
        try
        {
            return add();
        }
        catch (TargetInvocationException wrapper) when (wrapper.InnerException is { } thrown)
        {
            ExceptionDispatchInfo.Throw(thrown);
            throw;
        }
    }

    [RequiresUnreferencedCode(RuntimeMapMessages.ProfileScan)]
    private MapperConfigurationBuilder AddScannedProfiles(Assembly assembly, bool includeReferencedAssemblies)
    {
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

    /// <summary>Adds every concrete Profile from the assembly containing <typeparamref name="T"/>.</summary>
    /// <remarks>With <paramref name="includeReferencedAssemblies"/> true, it scans referenced assemblies too.</remarks>
    [RequiresUnreferencedCode(RuntimeMapMessages.ProfileScan)]
    public MapperConfigurationBuilder AddProfilesFromAssemblyContaining<T>(bool includeReferencedAssemblies = false)
    {
        return AddProfilesFromAssembly(typeof(T).Assembly, includeReferencedAssemblies);
    }

    [RequiresUnreferencedCode(RuntimeMapMessages.ProfileScan)]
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

        var registeredTypes = new HashSet<Type>(_profiles.Select(added => added.Profile.GetType()));

        var profileTypes = types
            .Where(t => t.IsSubclassOf(typeof(Profile))
                      && !t.IsAbstract
                      && !t.IsGenericTypeDefinition
                      && !t.ContainsGenericParameters
                      && t.GetConstructor(Type.EmptyTypes) != null);

        foreach (var type in profileTypes)
        {
            if (registeredTypes.Add(type))
                AddProfile((Profile)Activator.CreateInstance(type)!);
        }
    }

    /// <summary>Registers a global <typeparamref name="TSource"/> to <typeparamref name="TDest"/> converter.</summary>
    public MapperConfigurationBuilder CreateTypeConverter<TSource, TDest>(Func<TSource, TDest> converter)
    {
        ArgumentNullException.ThrowIfNull(converter);
        _typeConverters[(typeof(TSource), typeof(TDest))] = TypeConverterEntry.OfFunc(converter);
        return this;
    }

    /// <summary>Registers a global converter the mapper builds from its service provider.</summary>
    /// <typeparam name="TSource">The type of the value a member reads.</typeparam>
    /// <typeparam name="TDest">The type the destination member holds.</typeparam>
    /// <typeparam name="TConverter">The converter; the provider must be able to build it.</typeparam>
    /// <remarks>One instance serves a root call; a null value gives default without building it.</remarks>
    public MapperConfigurationBuilder CreateTypeConverter<TSource, TDest,
        [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)] TConverter>()
        where TConverter : class, ITypeConverter<TSource, TDest>
    {
        _typeConverters[(typeof(TSource), typeof(TDest))] = TypeConverterEntry.OfService<TSource, TDest, TConverter>();
        return this;
    }

    /// <summary>Registers a middleware component in the mapping pipeline.</summary>
    /// <remarks>A later AddDeltaMapper call that names a type an earlier call added adds nothing.</remarks>
    public MapperConfigurationBuilder Use<TMiddleware>() where TMiddleware : IMappingMiddleware, new()
    {
        if (!_middlewareTypesOfEarlierCalls.Contains(typeof(TMiddleware)))
            _middlewares.Add(new TMiddleware());
        return this;
    }

    /// <summary>Fills a passed instance of a constructed class that has a settable member; init values stay.</summary>
    public MapperConfigurationBuilder FillExistingDestinationsInPlace()
    {
        _fillsExistingDestinationsInPlace = true;
        return this;
    }

    /// <summary>Leaves a destination member as it is when its source value reads null, in every runtime map.</summary>
    /// <remarks>Off per map: <c>SkipNullSourceMembers(false)</c>. Generated: <c>[SkipNullSourceMembers]</c>.</remarks>
    public MapperConfigurationBuilder SkipNullSourceMembers()
    {
        _skipsNullSourceMembers = true;
        return this;
    }

    /// <summary>Converts enums, numbers, text, dates and Guids; in Map, a value that does not fit throws.</summary>
    /// <remarks>Runtime maps only, not <c>[GenerateMap]</c> pairs. A registered converter ranks above it.</remarks>
    public MapperConfigurationBuilder ConvertSimpleTypes()
    {
        _convertsSimpleTypes = true;
        return this;
    }

    /// <summary>Lets Build succeed with no profile; the maps come from [GenerateMap] pairs.</summary>
    public MapperConfigurationBuilder UseGeneratedMaps()
    {
        _usesGeneratedMaps = true;
        return this;
    }

    /// <summary>A builder with everything this one holds, for a later AddDeltaMapper call to add to.</summary>
    /// <remarks>The clone takes every field; each collection needs its own copy, or a failed call leaks.</remarks>
    internal MapperConfigurationBuilder ForNextCall()
    {
        var next = (MapperConfigurationBuilder)MemberwiseClone();
        next._profiles = [.. _profiles];
        next._middlewares = [.. _middlewares];
        next._typeConverters = new(_typeConverters);
        next._middlewareTypesOfEarlierCalls = _middlewares.Select(middleware => middleware.GetType()).ToHashSet();
        next._call++;
        return next;
    }

    /// <summary>Compiles all registered profiles into an immutable configuration.</summary>
    /// <remarks>Each type map resolves once into a plan shared by delegates, projections and validation.</remarks>
    public MapperConfiguration Build()
    {
        List<TypeMapConfiguration> allTypeMaps = [];

        foreach (var added in _profiles)
        {
            allTypeMaps.AddRange(added.Profile.TypeMaps);
        }

        var reverseMaps = ReverseMaps(allTypeMaps);
        allTypeMaps.AddRange(reverseMaps);

        if (allTypeMaps.Count == 0 && !_usesGeneratedMaps)
            throw new DeltaMapperException(
                "MapperConfiguration has no type maps registered. " +
                "Add at least one Profile with CreateMap<TSource, TDest>(), or call UseGeneratedMaps() to map with [GenerateMap] pairs.");

        var (latestPlans, compiled, serviceSlots) = allTypeMaps.Count == 0
            ? (new Dictionary<(Type, Type), TypeMapPlan>(), new Dictionary<(Type, Type), CompiledMap>(), ServiceSlots.None)
            : CompileRuntimeMaps(allTypeMaps, reverseMaps.Select(map => (map.SourceType, map.DestinationType)).ToHashSet());
        return MapperConfiguration.CreateFromBuilder(compiled, _middlewares, latestPlans, serviceSlots, DuplicateRegistrationFinder.Find(_profiles));
    }

    /// <summary>Plans and compiles each pair's last registration; it runs only for a profile's maps.</summary>
    [UnconditionalSuppressMessage("Trimming", "IL2026", Justification = RuntimeMapMessages.ReachedOnlyForCreateMap)]
    [UnconditionalSuppressMessage("AOT", "IL3050", Justification = RuntimeMapMessages.ReachedOnlyForCreateMap)]
    private (Dictionary<(Type, Type), TypeMapPlan> Plans, Dictionary<(Type, Type), CompiledMap> Compiled, ServiceSlots ServiceSlots) CompileRuntimeMaps(
        List<TypeMapConfiguration> allTypeMaps, IReadOnlySet<(Type, Type)> conventionReversePairs)
    {
        // Resolve the last registration of each pair into a member plan once; a replaced one is never resolved.
        var latestMaps = LatestPerPair(allTypeMaps);
        var inheritance = MapInheritance.Resolve(latestMaps, conventionReversePairs);
        var latestPlans = latestMaps.Keys
            .ToDictionary(
                pair => pair,
                pair => MemberPlanResolver.Resolve(
                    inheritance.EffectiveConfiguration(pair), _typeConverters, latestMaps.Keys, inheritance.DerivedOf(pair),
                    _skipsNullSourceMembers, _convertsSimpleTypes));
        var serviceSlots = ServiceSlots.In(latestPlans.Values);
        var compiled = TypeMapCompiler.CompileAll(latestPlans, serviceSlots, _middlewares.Count > 0, _fillsExistingDestinationsInPlace);

        var buildErrors = ConfigurationValidator.BuildErrors(latestPlans.Values);
        if (buildErrors.Count > 0)
            throw new DeltaMapperException(ConfigurationValidator.FormatErrors(buildErrors));

        return (latestPlans, compiled, serviceSlots);
    }

    /// <summary>The convention-only reverse of each surviving ReverseMap map with no explicit reverse pair.</summary>
    private static List<TypeMapConfiguration> ReverseMaps(List<TypeMapConfiguration> explicitMaps)
    {
        var surviving = LatestPerPair(explicitMaps);
        return surviving.Values
            .Where(map => map.HasReverseMap && !surviving.ContainsKey((map.DestinationType, map.SourceType)))
            .Select(map => new TypeMapConfiguration { SourceType = map.DestinationType, DestinationType = map.SourceType })
            .ToList();
    }

    /// <summary>The last registration for each pair, in the order the pairs were first registered.</summary>
    private static Dictionary<(Type, Type), TypeMapConfiguration> LatestPerPair(IEnumerable<TypeMapConfiguration> typeMaps)
    {
        var latest = new Dictionary<(Type, Type), TypeMapConfiguration>();
        foreach (var typeMap in typeMaps)
            latest[(typeMap.SourceType, typeMap.DestinationType)] = typeMap;
        return latest;
    }
}
