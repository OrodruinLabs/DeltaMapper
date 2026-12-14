using System.Collections;
using Microsoft.CodeAnalysis;

namespace DeltaMapper.SourceGen
{
    /// <summary>A profile's kept pairs, each with the method name its generated methods share.</summary>
    internal sealed class ProfilePairs : IReadOnlyList<(INamedTypeSymbol Src, INamedTypeSymbol Dst)>
    {
        private readonly IReadOnlyList<(INamedTypeSymbol Src, INamedTypeSymbol Dst)> pairs;
        private readonly Dictionary<(INamedTypeSymbol Src, INamedTypeSymbol Dst), (string MethodName, int Position)> entries =
            new Dictionary<(INamedTypeSymbol Src, INamedTypeSymbol Dst), (string MethodName, int Position)>(new Comparer());

        public ProfilePairs(IReadOnlyList<(INamedTypeSymbol Src, INamedTypeSymbol Dst)> pairs)
        {
            this.pairs = pairs;
            var names = PairNames.Resolve(pairs);
            for (var index = 0; index < pairs.Count; index++)
                entries.Add(pairs[index], (names[index], index));
        }

        public int Count => pairs.Count;

        public (INamedTypeSymbol Src, INamedTypeSymbol Dst) this[int index] => pairs[index];

        /// <summary>The <c>{Src}_To_{Dst}</c> name of a pair of this profile.</summary>
        /// <exception cref="ArgumentException">The pair is not one of the profile's pairs.</exception>
        public string MethodName(INamedTypeSymbol src, INamedTypeSymbol dst) => EntryOf(src, dst).MethodName;

        /// <summary>The position of the pair among the profile's pairs; method names repeat across sources.</summary>
        /// <exception cref="ArgumentException">The pair is not one of the profile's pairs.</exception>
        public int PositionOf(INamedTypeSymbol src, INamedTypeSymbol dst) => EntryOf(src, dst).Position;

        private (string MethodName, int Position) EntryOf(INamedTypeSymbol src, INamedTypeSymbol dst)
            => entries.TryGetValue((src, dst), out var entry)
                ? entry
                : throw new ArgumentException($"{src.ToDisplayString()} to {dst.ToDisplayString()} is not a pair of the profile.");

        public IEnumerator<(INamedTypeSymbol Src, INamedTypeSymbol Dst)> GetEnumerator() => pairs.GetEnumerator();

        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

        /// <summary>Compares pairs by the symbols they hold.</summary>
        private sealed class Comparer : IEqualityComparer<(INamedTypeSymbol Src, INamedTypeSymbol Dst)>
        {
            public bool Equals((INamedTypeSymbol Src, INamedTypeSymbol Dst) x, (INamedTypeSymbol Src, INamedTypeSymbol Dst) y)
                => SymbolEqualityComparer.Default.Equals(x.Src, y.Src) && SymbolEqualityComparer.Default.Equals(x.Dst, y.Dst);

            public int GetHashCode((INamedTypeSymbol Src, INamedTypeSymbol Dst) pair)
                => Hashing.Combine(SymbolEqualityComparer.Default.GetHashCode(pair.Src), SymbolEqualityComparer.Default.GetHashCode(pair.Dst));
        }
    }
}
