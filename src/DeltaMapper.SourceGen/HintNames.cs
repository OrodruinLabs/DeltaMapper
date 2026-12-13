using System.Text;
using Microsoft.CodeAnalysis;

namespace DeltaMapper.SourceGen
{
    /// <summary>The one rule that names the files a compilation's profile classes generate.</summary>
    /// <remarks>Parts join with <c>-</c>, which an identity never holds, so each name has one reading.</remarks>
    internal sealed class HintNames
    {
        private const string Extension = ".g.cs";
        private const char PartSeparator = '-';
        private const string FactorySuffix = "-Factory";
        private const string ModuleInitializerPart = "ModuleInit";

        private readonly Dictionary<(INamedTypeSymbol Src, INamedTypeSymbol Dst), string> pairStems;
        private readonly string moduleInitializerStem;

        private HintNames(
            Dictionary<(INamedTypeSymbol Src, INamedTypeSymbol Dst), string> pairStems,
            string moduleInitializerStem)
        {
            this.pairStems = pairStems;
            this.moduleInitializerStem = moduleInitializerStem;
        }

        /// <summary>The hint name of the map-method file of the profile's pair.</summary>
        public string Map(INamedTypeSymbol src, INamedTypeSymbol dst) => $"{pairStems[(src, dst)]}{Extension}";

        /// <summary>The hint name of the factory-method file of the profile's pair.</summary>
        public string Factory(INamedTypeSymbol src, INamedTypeSymbol dst)
            => $"{pairStems[(src, dst)]}{FactorySuffix}{Extension}";

        /// <summary>The hint name of the profile class's ModuleInitializer file.</summary>
        public string ModuleInitializer => $"{moduleInitializerStem}{Extension}";

        /// <summary>The file names of each profile class, unique across all of them.</summary>
        /// <remarks>Roslyn compares hint names ignoring case; a name that several share is numbered.</remarks>
        public static IReadOnlyDictionary<ISymbol, HintNames> Resolve(
            IEnumerable<(INamedTypeSymbol Profile, ProfilePairs Pairs)> profiles)
        {
            var files = profiles.SelectMany(profile => FilesOf(profile.Profile, profile.Pairs)).ToList();
            var names = UniqueNames.Resolve(
                files.Select(file => (file.Key, file.Name)).ToList(),
                StringComparer.OrdinalIgnoreCase);

            IEqualityComparer<ISymbol> profileComparer = SymbolEqualityComparer.Default;
            return files
                .Zip(names, (file, name) => (File: file, Name: name))
                .GroupBy(stem => (ISymbol)stem.File.Profile, profileComparer)
                .ToDictionary(
                    profileStems => profileStems.Key,
                    profileStems => NamesOf(profileStems),
                    profileComparer);
        }

        private static HintNames NamesOf(IEnumerable<(GeneratedFile File, string Name)> profileStems)
        {
            var stems = profileStems.ToList();
            var pairStems = stems
                .Where(stem => stem.File.Pair is not null)
                .ToDictionary(stem => stem.File.Pair!.Value, stem => stem.Name, new ProfilePairs.Comparer());
            var moduleInitializerStem = stems.Single(stem => stem.File.Pair is null).Name;
            return new HintNames(pairStems, moduleInitializerStem);
        }

        private static IEnumerable<GeneratedFile> FilesOf(INamedTypeSymbol profile, ProfilePairs pairs)
        {
            foreach (var (src, dst) in pairs)
            {
                yield return new GeneratedFile(
                    profile,
                    (src, dst),
                    Join(profile.ToDisplayString(), src.ToDisplayString(), dst.ToDisplayString()),
                    Join(Identity(profile), Identity(src), Identity(dst)));
            }
            yield return new GeneratedFile(
                profile,
                null,
                Join(profile.ToDisplayString(), ModuleInitializerPart),
                Join(Identity(profile), ModuleInitializerPart));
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

        /// <summary>One generated file; its pair is null for the profile class's module initializer.</summary>
        private sealed class GeneratedFile
        {
            public GeneratedFile(
                INamedTypeSymbol profile,
                (INamedTypeSymbol Src, INamedTypeSymbol Dst)? pair,
                string key,
                string name)
            {
                Profile = profile;
                Pair = pair;
                Key = key;
                Name = name;
            }

            public INamedTypeSymbol Profile { get; }
            public (INamedTypeSymbol Src, INamedTypeSymbol Dst)? Pair { get; }
            public string Key { get; }
            public string Name { get; }
        }
    }
}
