using System.Collections.Generic;
using System.Linq;
using DeltaMapper.Planning;
using Microsoft.CodeAnalysis;

namespace DeltaMapper.SourceGen
{
    /// <summary>The pairs of a profile whose generated methods can recurse without end.</summary>
    /// <remarks>A pair does when it lies on a cycle of the pair graph; each pair links to the pairs it maps.</remarks>
    internal static class PairCycles
    {
        /// <summary>The positions of the pairs on a cycle, by <see cref="ProfilePairs.PositionOf"/>.</summary>
        /// <param name="pairs">The pairs of the profile.</param>
        /// <param name="childrenByPosition">For each pair, by position, the pairs its members map through.</param>
        public static HashSet<int> Find(
            ProfilePairs pairs,
            IReadOnlyList<IEnumerable<(INamedTypeSymbol Src, INamedTypeSymbol Dst)>> childrenByPosition)
        {
            var edges = childrenByPosition
                .Select((children, position) => (position, children))
                .ToDictionary(
                    pair => pair.position,
                    pair => pair.children.Select(child => pairs.PositionOf(child.Src, child.Dst)).ToList());
            return CycleFinder.NodesOnCycles(edges);
        }
    }
}
