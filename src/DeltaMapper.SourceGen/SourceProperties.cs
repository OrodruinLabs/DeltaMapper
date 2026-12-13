using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis;

namespace DeltaMapper.SourceGen
{
    /// <summary>The one definition of the source properties the generator reads, for emitter and analyzer.</summary>
    internal static class SourceProperties
    {
        /// <summary>The readable instance properties of a type; an interface includes its base interfaces'.</summary>
        /// <remarks>The most-derived declaration of a name comes first, as in <c>TypeInspection</c>.</remarks>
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
