using System.Globalization;
using System.Text;
using Microsoft.CodeAnalysis;

namespace DeltaMapper.SourceGen
{
    /// <summary>The one rule that names a pair's generated methods.</summary>
    /// <remarks>A pair keeps <c>{Src}_To_{Dst}</c> unless its names clash; a shared name is numbered.</remarks>
    internal static class PairNames
    {
        private const char EscapeMarker = '_';
        private const string HexDigitsFormat = "X4";

        /// <summary>The <c>{Src}_To_{Dst}</c> name of a pair of the profile <paramref name="pairs"/> holds.</summary>
        /// <exception cref="ArgumentException">The pair is not one of <paramref name="pairs"/>.</exception>
        public static string For(INamedTypeSymbol src, INamedTypeSymbol dst, ProfilePairs pairs) => pairs.MethodName(src, dst);

        /// <summary>The <c>{Src}_To_{Dst}</c> name of each pair, aligned with the pairs, unique per source.</summary>
        /// <remarks>A colliding pair names its full destination, escaped; a name still shared gets a number.</remarks>
        public static string[] Resolve(IReadOnlyList<(INamedTypeSymbol Src, INamedTypeSymbol Dst)> pairs)
        {
            var names = new string[pairs.Count];
            foreach (var sameSource in Enumerable.Range(0, pairs.Count).GroupBy(index => pairs[index].Src, SymbolEqualityComparer.Default))
            {
                var indexes = sameSource.ToList();
                var entries = indexes
                    .Select(index => (Key: pairs[index].Dst.ToDisplayString(), Name: Stem(pairs[index].Src, pairs[index].Dst, pairs)))
                    .ToList();
                var resolved = UniqueNames.Resolve(entries, StringComparer.Ordinal);
                for (var position = 0; position < indexes.Count; position++)
                    names[indexes[position]] = resolved[position];
            }
            return names;
        }

        private static string Stem(
            INamedTypeSymbol src,
            INamedTypeSymbol dst,
            IReadOnlyList<(INamedTypeSymbol Src, INamedTypeSymbol Dst)> pairs)
            => Collides(src, dst, pairs)
                ? $"{src.Name}_To_{Escaped(dst.ToDisplayString())}"
                : $"{src.Name}_To_{dst.Name}";

        /// <summary>The name of the private method that copies a destination member of a pair.</summary>
        /// <remarks>Injective: <c>_</c> doubles, a symbol is <c>_</c>+hex, so <c>_Of_</c> is never an escape.</remarks>
        public static string CopyMethod(string member, INamedTypeSymbol src, INamedTypeSymbol dst, ProfilePairs pairs)
            => $"Copy_{Escaped(member)}_Of_{For(src, dst, pairs)}";

        /// <summary>The public <c>Map{Src}To{Dst}</c> name, or null for a colliding pair, which has none.</summary>
        public static string? PublicMapName(
            INamedTypeSymbol src,
            INamedTypeSymbol dst,
            IReadOnlyList<(INamedTypeSymbol Src, INamedTypeSymbol Dst)> pairs)
            => Collides(src, dst, pairs) ? null : $"Map{src.Name}To{dst.Name}";

        /// <summary>True when another pair maps the source to a different destination of the same name.</summary>
        private static bool Collides(
            INamedTypeSymbol src,
            INamedTypeSymbol dst,
            IReadOnlyList<(INamedTypeSymbol Src, INamedTypeSymbol Dst)> pairs)
        {
            foreach (var pair in pairs)
            {
                if (SymbolEqualityComparer.Default.Equals(pair.Src, src) &&
                    pair.Dst.Name == dst.Name &&
                    !SymbolEqualityComparer.Default.Equals(pair.Dst, dst))
                    return true;
            }
            return false;
        }

        /// <summary>The text as an identifier part: letters and digits stay, the rest is escaped.</summary>
        /// <remarks>Injective: <c>_</c> becomes <c>__</c>, any other character <c>_</c> and four hex digits.</remarks>
        private static string Escaped(string text)
        {
            var escaped = new StringBuilder();
            foreach (var character in text)
            {
                if (char.IsLetterOrDigit(character))
                    escaped.Append(character);
                else if (character == EscapeMarker)
                    escaped.Append(EscapeMarker).Append(EscapeMarker);
                else
                    escaped.Append(EscapeMarker).Append(((int)character).ToString(HexDigitsFormat, CultureInfo.InvariantCulture));
            }
            return escaped.ToString();
        }
    }
}
