using Microsoft.CodeAnalysis;

namespace DeltaMapper.SourceGen
{
    /// <summary>The one rule that names a pair's generated methods and files.</summary>
    internal static class PairNames
    {
        /// <summary>The <c>{Src}_To_{Dst}</c> name that keys a pair's methods and generated files.</summary>
        public static string For(INamedTypeSymbol src, INamedTypeSymbol dst) => $"{src.Name}_To_{dst.Name}";
    }
}
