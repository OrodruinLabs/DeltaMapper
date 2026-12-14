using System.Reflection;
using DeltaMapper.Middleware;
using DeltaMapper.Planning;
using DeltaMapper.Runtime;

namespace DeltaMapper.Configuration;

/// <summary>Collects profiles and middleware, then compiles all type maps into cached delegates at Build().</summary>
public sealed class MapperConfigurationBuilder
{
    private readonly List<Profile> _profiles = [];
    private readonly List<IMappingMiddleware> _middlewares = [];
    private readonly Dictionary<(Type, Type), Func<object?, object?>> _typeConverters = new();

    /// <summary>Adds a mapping profile by type (instantiates via parameterless constructor).</summary>
    public MapperConfigurationBuilder AddProfile<TProfile>() where TProfile : Profile, new()
    {
        _profiles.Add(new TProfile());
        return this;
    }

    /// <summary>Adds an existing mapping profile instance.</summary>
    public MapperConfigurationBuilder AddProfile(Profile profile)
    {
        ArgumentNullException.ThrowIfNull(profile);
        _profiles.Add(profile);
        return this;
    }

    /// <summary>Adds every concrete Profile with a parameterless constructor from the assembly.</summary>
    /// <remarks>With <paramref name="includeReferencedAssemblies"/> true, it scans referenced assemblies too.</remarks>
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

    /// <summary>Adds every concrete Profile from the assembly containing <typeparamref name="T"/>.</summary>
    /// <remarks>With <paramref name="includeReferencedAssemblies"/> true, it scans referenced assemblies too.</remarks>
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

    /// <summary>Registers a global <typeparamref name="TSource"/> to <typeparamref name="TDest"/> converter.</summary>
    public MapperConfigurationBuilder CreateTypeConverter<TSource, TDest>(Func<TSource, TDest> converter)
    {
        ArgumentNullException.ThrowIfNull(converter);
        _typeConverters[(typeof(TSource), typeof(TDest))] = src => src == null ? default(TDest) : (object?)converter((TSource)src);
        return this;
    }

    /// <summary>Registers a middleware component in the mapping pipeline.</summary>
    public MapperConfigurationBuilder Use<TMiddleware>() where TMiddleware : IMappingMiddleware, new()
    {
        _middlewares.Add(new TMiddleware());
        return this;
    }

    /// <summary>Compiles all registered profiles into an immutable configuration.</summary>
    /// <remarks>Each type map resolves once into a plan shared by delegates, projections and validation.</remarks>
    public MapperConfiguration Build()
    {
        List<TypeMapConfiguration> allTypeMaps = [];

        foreach (var profile in _profiles)
        {
            allTypeMaps.AddRange(profile.TypeMaps);
        }

        allTypeMaps.AddRange(ReverseMaps(allTypeMaps));

        if (allTypeMaps.Count == 0)
            throw new DeltaMapperException(
                "MapperConfiguration has no type maps registered. " +
                "Add at least one Profile with CreateMap<TSource, TDest>().");

        // Resolve the last registration of each pair into a member plan once; a replaced one is never resolved.
        var latestMaps = LatestPerPair(allTypeMaps);
        var latestPlans = latestMaps
            .ToDictionary(
                pair => pair.Key,
                pair => MemberPlanResolver.Resolve(pair.Value, _typeConverters, latestMaps.Keys));
        var compiled = TypeMapCompiler.CompileAll(latestPlans, _typeConverters, _middlewares.Count > 0);

        var buildErrors = ConfigurationValidator.BuildErrors(latestPlans.Values);
        if (buildErrors.Count > 0)
            throw new DeltaMapperException(ConfigurationValidator.FormatErrors(buildErrors));

        return MapperConfiguration.CreateFromBuilder(compiled, _middlewares, latestPlans, DuplicateRegistrations());
    }

    /// <summary>Each pair registered more than once, with the profile of each registration, in order.</summary>
    /// <remarks>A convention reverse map is no registration: an explicit map of the reverse pair replaces it.</remarks>
    private List<DuplicateRegistration> DuplicateRegistrations()
        => _profiles
            .SelectMany(profile => profile.TypeMaps.Select(map => (map.SourceType, map.DestinationType, ProfileName: profile.GetType().Name)))
            .GroupBy(registration => (registration.SourceType, registration.DestinationType))
            .Where(group => group.Count() > 1)
            .Select(group => new DuplicateRegistration(
                group.Key.SourceType, group.Key.DestinationType, group.Select(r => r.ProfileName).ToList()))
            .ToList();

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
