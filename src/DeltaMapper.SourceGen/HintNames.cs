using System.Text;
using Microsoft.CodeAnalysis;

namespace DeltaMapper.SourceGen
{
    /// <summary>The one rule that names the files a profile class's pairs generate.</summary>
    /// <remarks>Parts join with <c>-</c>, which an identity never holds, so each name has one reading.</remarks>
    internal static class HintNames
    {
        private const string Extension = ".g.cs";
        private const char PartSeparator = '-';

        /// <summary>The hint name of a pair's map-method file.</summary>
        public static string Map(INamedTypeSymbol profileClass, INamedTypeSymbol src, INamedTypeSymbol dst)
            => $"{PairStem(profileClass, src, dst)}{Extension}";

        /// <summary>The hint name of a pair's factory-method file.</summary>
        public static string Factory(INamedTypeSymbol profileClass, INamedTypeSymbol src, INamedTypeSymbol dst)
            => $"{PairStem(profileClass, src, dst)}{PartSeparator}Factory{Extension}";

        /// <summary>The hint name of a profile class's ModuleInitializer file.</summary>
        public static string ModuleInitializer(INamedTypeSymbol profileClass)
            => $"{Identity(profileClass)}{PartSeparator}ModuleInit{Extension}";

        private static string PairStem(INamedTypeSymbol profileClass, INamedTypeSymbol src, INamedTypeSymbol dst)
            => $"{Identity(profileClass)}{PartSeparator}{Identity(src)}{PartSeparator}{Identity(dst)}";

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
