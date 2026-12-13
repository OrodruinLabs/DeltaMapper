using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis;

namespace DeltaMapper.SourceGen
{
    /// <summary>
    /// The one definition of which properties of a mapping's source type the generator reads, shared by the emitter
    /// and the analyzer so a diagnostic never disagrees with the generated code.
    /// </summary>
    internal static class SourceProperties
    {
        /// <summary>
        /// The readable instance properties of a type. An interface's own members include those it inherits from
        /// its base interfaces, as on the runtime path (<c>TypeInspection.PublicProperties</c>); the most-derived
        /// declaration of a name comes first.
        /// </summary>
        public static IReadOnlyList<IPropertySymbol> GetReadable(INamedTypeSymbol type)
        {
            var declaringTypes = type.TypeKind == TypeKind.Interface
                ? new[] { type }.Concat(type.AllInterfaces)
                : new[] { type };

            var seenNames = new HashSet<string>(StringComparer.Ordinal);
            return declaringTypes
                .SelectMany(t => t.GetMembers().OfType<IPropertySymbol>())
                .Where(p => !p.IsStatic && !p.IsIndexer && p.GetMethod is not null && seenNames.Add(p.Name))
                .ToList();
        }
    }
}
