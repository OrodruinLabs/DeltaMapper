using System.Linq;
using Microsoft.CodeAnalysis;

namespace DeltaMapper.SourceGen.Diagnostics
{
    /// <summary>A diagnostic as plain data: its descriptor, its location and its message arguments.</summary>
    /// <remarks>Roslyn compares a diagnostic's arguments by reference, so the pipeline holds this instead.</remarks>
    internal sealed record DiagnosticInfo(DiagnosticDescriptor Descriptor, Location Location, EquatableArray<string> Arguments)
    {
        /// <summary>The diagnostic of the descriptor at the location, with the message arguments.</summary>
        public static DiagnosticInfo Create(DiagnosticDescriptor descriptor, Location location, params string[] arguments)
            => new DiagnosticInfo(descriptor, location, new EquatableArray<string>(arguments));

        /// <summary>The Roslyn diagnostic to report.</summary>
        public Diagnostic ToDiagnostic()
            => Diagnostic.Create(Descriptor, Location, Arguments.Cast<object>().ToArray());
    }
}
