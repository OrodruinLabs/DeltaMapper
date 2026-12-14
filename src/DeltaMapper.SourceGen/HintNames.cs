using System.Text;
using Microsoft.CodeAnalysis;

namespace DeltaMapper.SourceGen
{
    /// <summary>The one rule that names the files a compilation's profile classes generate.</summary>
    /// <remarks>Parts join with <c>-</c>, which an identity never holds, so each name has one reading.</remarks>
    internal static class HintNames
    {
        /// <summary>The suffix of a file named by its stem alone: a map method or a module initializer.</summary>
        public const string NoSuffix = "";

        /// <summary>The suffix of a pair's factory-method file.</summary>
        public const string FactorySuffix = "-Factory";

        private const string Extension = ".g.cs";
        private const char PartSeparator = '-';
        private const string ModuleInitializerPart = "ModuleInit";

        /// <summary>The key that orders a pair's stem among the stems of all profiles.</summary>
        public static string PairKey(INamedTypeSymbol profile, INamedTypeSymbol src, INamedTypeSymbol dst)
            => Join(profile.ToDisplayString(), src.ToDisplayString(), dst.ToDisplayString());

        /// <summary>The file-name stem of a pair, from the full identities of its types.</summary>
        public static string PairStem(INamedTypeSymbol profile, INamedTypeSymbol src, INamedTypeSymbol dst)
            => Join(Identity(profile), Identity(src), Identity(dst));

        /// <summary>The key that orders a profile class's module initializer stem.</summary>
        public static string ModuleInitializerKey(INamedTypeSymbol profile)
            => Join(profile.ToDisplayString(), ModuleInitializerPart);

        /// <summary>The file-name stem of a profile class's module initializer.</summary>
        public static string ModuleInitializerStem(INamedTypeSymbol profile)
            => Join(Identity(profile), ModuleInitializerPart);

        /// <summary>The hint name and text of every source, unique across the sources of all stems.</summary>
        /// <remarks>Roslyn compares hint names ignoring case; a stem that several share is numbered.</remarks>
        public static IEnumerable<(string HintName, string Text)> Resolve(IReadOnlyList<GeneratedStem> stems)
        {
            var names = UniqueNames.Resolve(
                stems.Select(stem => (stem.Key, stem.Stem)).ToList(),
                StringComparer.OrdinalIgnoreCase);

            return stems.SelectMany(
                (stem, index) => stem.Sources.Select(source => ($"{names[index]}{source.Suffix}{Extension}", source.Text)));
        }

        private static string Join(params string[] parts) => string.Join(PartSeparator.ToString(), parts);

        /// <summary>The full identity of the type, as characters a file name allows.</summary>
        private static string Identity(INamedTypeSymbol type)
        {
            var identity = new StringBuilder();
            foreach (var character in type.ToDisplayString())
                identity.Append(char.IsLetterOrDigit(character) || character == '.' ? character : '_');
            return identity.ToString();
        }
    }
}
