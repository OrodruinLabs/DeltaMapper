using DeltaMapper.SourceGen.Diagnostics;

namespace DeltaMapper.SourceGen
{
    /// <summary>What one profile class produces: its sources grouped by stem, and its diagnostics.</summary>
    /// <remarks>It holds text and diagnostics only, so an edit that changes neither leaves it cached.</remarks>
    internal sealed record ProfileOutput(EquatableArray<GeneratedStem> Stems, EquatableArray<DiagnosticInfo> Diagnostics)
    {
        /// <summary>The output of a class the generator ignores.</summary>
        public static ProfileOutput None { get; } = new ProfileOutput(
            new EquatableArray<GeneratedStem>(Array.Empty<GeneratedStem>()),
            new EquatableArray<DiagnosticInfo>(Array.Empty<DiagnosticInfo>()));
    }

    /// <summary>One file-name stem with its sources: a pair's map and factory, or a module initializer.</summary>
    /// <param name="Key">Orders the stems of all profiles before numbering the ones that several share.</param>
    /// <param name="Stem">The file name before its suffix and extension.</param>
    /// <param name="Sources">The sources, each added under the stem and its own suffix.</param>
    internal sealed record GeneratedStem(string Key, string Stem, EquatableArray<GeneratedSource> Sources);

    /// <summary>The text of one generated file and the suffix its hint name adds to the stem.</summary>
    internal sealed record GeneratedSource(string Suffix, string Text);
}
