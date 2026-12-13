using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis;

namespace DeltaMapper.SourceGen
{
    /// <summary>The properties generated code can read and write: one definition for emitter and analyzer.</summary>
    /// <remarks>Generated code lives in the profile class, so access is judged from there.</remarks>
    internal sealed class MappableProperties
    {
        private readonly Compilation _compilation;
        private readonly INamedTypeSymbol _profileClass;

        public MappableProperties(Compilation compilation, INamedTypeSymbol profileClass)
        {
            _compilation = compilation;
            _profileClass = profileClass;
        }

        /// <summary>The instance properties generated code can read, including those of base types.</summary>
        /// <remarks>The most-derived accessible declaration of a name hides the others, as in the runtime.</remarks>
        public IReadOnlyList<IPropertySymbol> GetReadable(INamedTypeSymbol type)
        {
            var seenNames = new HashSet<string>(StringComparer.Ordinal);
            return VisibleProperties(type)
                .Where(p => seenNames.Add(p.Name) && p.GetMethod is not null && IsAccessible(p.GetMethod))
                .ToList();
        }

        /// <summary>The accessible instance properties, bases included, that have a setter of any visibility.</summary>
        public IReadOnlyList<IPropertySymbol> GetWritable(INamedTypeSymbol type)
        {
            var seenNames = new HashSet<string>(StringComparer.Ordinal);
            return VisibleProperties(type)
                .Where(p => seenNames.Add(p.Name) && p.SetMethod is not null)
                .ToList();
        }

        /// <summary>True when generated code can assign the property: an accessible, non-init-only setter.</summary>
        public bool CanAssign(IPropertySymbol property)
            => property.SetMethod is { IsInitOnly: false } setter && IsAccessible(setter);

        /// <summary>True when the property has a setter, not init-only, that the profile class cannot reach.</summary>
        /// <remarks>An init-only property is skipped without a report, as in 1.2.0.</remarks>
        public bool IsSetterInaccessible(IPropertySymbol property)
            => property.SetMethod is { IsInitOnly: false } setter && !IsAccessible(setter);

        private IEnumerable<IPropertySymbol> VisibleProperties(INamedTypeSymbol type)
            => DeclaringTypes(type)
                .SelectMany(t => t.GetMembers().OfType<IPropertySymbol>())
                .Where(p => !p.IsStatic && !p.IsIndexer && IsAccessible(p));

        private bool IsAccessible(ISymbol symbol) => _compilation.IsSymbolAccessibleWithin(symbol, _profileClass);

        /// <summary>The type, then its bases, most derived first.</summary>
        private static IEnumerable<INamedTypeSymbol> DeclaringTypes(INamedTypeSymbol type)
        {
            if (type.TypeKind == TypeKind.Interface)
            {
                foreach (var declaring in new[] { type }.Concat(type.AllInterfaces))
                    yield return declaring;

                yield break;
            }

            for (var declaring = type; declaring is not null; declaring = declaring.BaseType)
                yield return declaring;
        }
    }
}
