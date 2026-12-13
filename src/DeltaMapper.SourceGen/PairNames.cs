using System.Globalization;
using System.Text;
using Microsoft.CodeAnalysis;

namespace DeltaMapper.SourceGen
{
    /// <summary>The one rule that names a pair's generated methods.</summary>
    /// <remarks>A pair keeps <c>{Src}_To_{Dst}</c> and <c>Map{Src}To{Dst}</c> unless its simple names clash.</remarks>
    internal static class PairNames
    {
        private const char EscapeMarker = '_';
        private const string HexDigitsFormat = "X4";

        /// <summary>The <c>{Src}_To_{Dst}</c> name that keys a pair's methods.</summary>
        /// <remarks>A colliding pair names its full destination, escaped.</remarks>
        public static string For(
            INamedTypeSymbol src,
            INamedTypeSymbol dst,
            IReadOnlyList<(INamedTypeSymbol Src, INamedTypeSymbol Dst)> pairs)
            => Collides(src, dst, pairs)
                ? $"{src.Name}_To_{Escaped(dst.ToDisplayString())}"
                : $"{src.Name}_To_{dst.Name}";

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
