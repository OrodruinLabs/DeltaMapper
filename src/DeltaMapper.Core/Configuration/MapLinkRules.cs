using DeltaMapper.Configuration.Strict;

namespace DeltaMapper.Configuration;

/// <summary>The rules a set of Include and IncludeBase links must meet before a build uses them.</summary>
internal static class MapLinkRules
{
    /// <summary>One line per broken rule; empty when the links hold.</summary>
    internal static IReadOnlyList<string> Errors(IReadOnlyCollection<TypeMapLink> links, IReadOnlySet<(Type, Type)> mappedPairs)
    {
        var errors = new List<string>();
        foreach (var link in links)
            errors.AddRange(LinkErrors(link, mappedPairs));

        errors.AddRange(AmbiguousDerivedSources(links));
        errors.AddRange(PairsWithSeveralBases(links));
        return errors;
    }

    private static IEnumerable<string> LinkErrors(TypeMapLink link, IReadOnlySet<(Type, Type)> mappedPairs)
    {
        if (link.Base == link.Derived)
        {
            yield return $"{Describe(link.Base)} cannot include itself.";
            yield break;
        }

        if (!link.Base.Source.IsAssignableFrom(link.Derived.Source) || !link.Base.Destination.IsAssignableFrom(link.Derived.Destination))
            yield return $"{Describe(link.Derived)} cannot inherit from {Describe(link.Base)}: " +
                         "its source and destination types must derive from the base pair's.";

        if (link.KeepsBaseSource)
            yield return $"{Describe(link.Derived)} cannot inherit from {Describe(link.Base)}: " +
                         "a base map picks a derived map by the source's type, " +
                         "so the derived source must derive from the base source.";

        if (!mappedPairs.Contains(link.Base))
            yield return $"The base map {Describe(link.Base)} of {Describe(link.Derived)} has no CreateMap.";

        if (!mappedPairs.Contains(link.Derived))
            yield return $"The derived map {Describe(link.Derived)} of {Describe(link.Base)} has no CreateMap; " +
                         "a generated map cannot inherit the base configuration, so declare it with CreateMap.";
    }

    /// <summary>A base map cannot send one derived source to two destinations.</summary>
    private static IEnumerable<string> AmbiguousDerivedSources(IEnumerable<TypeMapLink> links)
    {
        var ambiguous = links
            .GroupBy(link => (link.Base, link.Derived.Source))
            .Where(group => group.Count() > 1);
        foreach (var group in ambiguous)
            yield return $"The base map {Describe(group.Key.Base)} links source {TypeDisplay.Name(group.Key.Source)} " +
                         $"to several destinations: {string.Join(", ", group.Select(link => TypeDisplay.Name(link.Derived.Destination)))}.";
    }

    /// <summary>A derived map takes its configuration from one base; two would make the order matter.</summary>
    private static IEnumerable<string> PairsWithSeveralBases(IEnumerable<TypeMapLink> links)
    {
        var several = links.GroupBy(link => link.Derived).Where(group => group.Count() > 1);
        foreach (var group in several)
            yield return $"{Describe(group.Key)} is linked to more than one base map: " +
                         $"{string.Join(", ", group.Select(link => Describe(link.Base)))}.";
    }

    private static string Describe((Type Source, Type Destination) pair) => $"{TypeDisplay.Name(pair.Source)} → {TypeDisplay.Name(pair.Destination)}";
}
