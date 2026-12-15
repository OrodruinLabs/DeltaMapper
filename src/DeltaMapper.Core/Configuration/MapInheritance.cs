using System.Diagnostics.CodeAnalysis;
using DeltaMapper.Runtime;

namespace DeltaMapper.Configuration;

/// <summary>The checked Include and IncludeBase links of one build, and each map's inherited configuration.</summary>
/// <remarks>It reads only the final set of maps, so the order of profiles and calls cannot change a result.</remarks>
internal sealed class MapInheritance
{
    private readonly IReadOnlyDictionary<(Type, Type), TypeMapConfiguration> _maps;
    private readonly Dictionary<(Type Source, Type Destination), (Type Source, Type Destination)> _baseOf;
    private readonly Dictionary<(Type Source, Type Destination), List<(Type Source, Type Destination)>> _derivedOf;
    private readonly Dictionary<(Type, Type), TypeMapConfiguration> _effective = [];

    private MapInheritance(
        IReadOnlyDictionary<(Type, Type), TypeMapConfiguration> maps, IReadOnlyCollection<TypeMapLink> links)
    {
        _maps = maps;
        _baseOf = links.ToDictionary(link => link.Derived, link => link.Base);
        _derivedOf = links
            .GroupBy(link => link.Base, link => link.Derived)
            .ToDictionary(group => group.Key, group => NearestFirst(group));
    }

    /// <summary>Checks the links the maps declare, plus the swapped links of reverse maps made by convention.</summary>
    /// <param name="maps">The last registration of each pair.</param>
    /// <param name="conventionReversePairs">The pairs whose map is the convention reverse of a ReverseMap.</param>
    /// <exception cref="DeltaMapperException">A link breaks a rule; the message lists every one.</exception>
    [RequiresUnreferencedCode(RuntimeMapMessages.Reflects)]
    [RequiresDynamicCode(RuntimeMapMessages.Reflects)]
    internal static MapInheritance Resolve(
        IReadOnlyDictionary<(Type, Type), TypeMapConfiguration> maps,
        IReadOnlySet<(Type, Type)> conventionReversePairs)
    {
        var declared = maps.Values.SelectMany(map => map.DeclaredLinks).Distinct().ToList();

        var errors = MapLinkRules.Errors(declared, maps.Keys.ToHashSet());
        if (errors.Count > 0)
            throw new DeltaMapperException(ConfigurationValidator.FormatErrors(errors));

        return new MapInheritance(maps, declared.Concat(UnambiguousSwappedLinks(declared, conventionReversePairs)).ToList());
    }

    /// <summary>The derived pairs linked to the base pair, a source that derives from another's first.</summary>
    internal IReadOnlyList<(Type Source, Type Destination)> DerivedOf((Type, Type) pair)
        => _derivedOf.TryGetValue(pair, out var derived) ? derived : [];

    /// <summary>The pair's configuration with what its base maps lend it; the map's own always wins.</summary>
    internal TypeMapConfiguration EffectiveConfiguration((Type, Type) pair)
    {
        if (_effective.TryGetValue(pair, out var effective))
            return effective;

        var own = _maps[pair];
        effective = _baseOf.TryGetValue(pair, out var baseMap) ? own.InheritFrom(EffectiveConfiguration(baseMap)) : own;
        _effective[pair] = effective;
        return effective;
    }

    /// <summary>The swapped links that keep one derived map per source and one base per map.</summary>
    /// <remarks>A reverse link only dispatches, so one that is ambiguous or keeps the base source is dropped.</remarks>
    private static IEnumerable<TypeMapLink> UnambiguousSwappedLinks(
        IReadOnlyCollection<TypeMapLink> declared, IReadOnlySet<(Type, Type)> conventionReversePairs)
    {
        var candidates = SwappedLinks(declared, conventionReversePairs)
            .Except(declared)
            .Where(link => !link.KeepsBaseSource)
            .ToList();
        var all = declared.Concat(candidates).ToList();
        var sharedSources = Shared(all, link => (link.Base, link.Derived.Source));
        var sharedDerived = Shared(all, link => link.Derived);
        return candidates.Where(
            link => !sharedSources.Contains((link.Base, link.Derived.Source)) && !sharedDerived.Contains(link.Derived));
    }

    /// <summary>A reverse link joins two maps that a ReverseMap made, so mapping back dispatches too.</summary>
    private static IEnumerable<TypeMapLink> SwappedLinks(
        IEnumerable<TypeMapLink> links, IReadOnlySet<(Type, Type)> conventionReversePairs)
        => links
            .Select(link => link.Swapped())
            .Where(link => conventionReversePairs.Contains(link.Base) && conventionReversePairs.Contains(link.Derived))
            .Distinct();

    private static HashSet<TKey> Shared<TKey>(IEnumerable<TypeMapLink> links, Func<TypeMapLink, TKey> key)
        => links.GroupBy(key).Where(group => group.Count() > 1).Select(group => group.Key).ToHashSet();

    /// <summary>Orders pairs so a source that derives from another's comes before it; ties by name.</summary>
    private static List<(Type Source, Type Destination)> NearestFirst(IEnumerable<(Type Source, Type Destination)> pairs)
    {
        var ordered = new List<(Type Source, Type Destination)>();
        foreach (var pair in pairs.OrderBy(p => p.Source.FullName, StringComparer.Ordinal).ThenBy(p => p.Destination.FullName, StringComparer.Ordinal))
        {
            var firstBase = ordered.FindIndex(placed => placed.Source.IsAssignableFrom(pair.Source));
            ordered.Insert(firstBase < 0 ? ordered.Count : firstBase, pair);
        }

        return ordered;
    }
}
