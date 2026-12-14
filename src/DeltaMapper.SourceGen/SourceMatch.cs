using System.Collections.Generic;
using Microsoft.CodeAnalysis;

namespace DeltaMapper.SourceGen
{
    /// <summary>The source of one destination member: a source property, or the chain a flattened name reads.</summary>
    /// <remarks>Found by <see cref="SourceMatching"/>; the emitter and the analyzer read the same match.</remarks>
    internal sealed class SourceMatch
    {
        public SourceMatch(IReadOnlyList<IPropertySymbol> path, NullSubstituteConfig? substitute)
        {
            Path = path;
            Substitute = substitute;
        }

        /// <summary>The properties read from the source, outermost first; one for a member of the source.</summary>
        public IReadOnlyList<IPropertySymbol> Path { get; }

        /// <summary>The [NullSubstitute] of the destination member, or null.</summary>
        public NullSubstituteConfig? Substitute { get; }

        /// <summary>True when the path walks through a member to reach its leaf.</summary>
        public bool IsFlattened => Path.Count > 1;

        /// <summary>The property whose value feeds the destination member.</summary>
        public IPropertySymbol Leaf => Path[Path.Count - 1];
    }
}
