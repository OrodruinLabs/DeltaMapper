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
        private static readonly string[] IgnoreAttributeNames =
            { "Ignore", "IgnoreAttribute", "DeltaMapperIgnore", "DeltaMapperIgnoreAttribute" };

        private readonly Compilation _compilation;
        private readonly INamedTypeSymbol _profileClass;

        public MappableProperties(Compilation compilation, INamedTypeSymbol profileClass)
        {
            _compilation = compilation;
            _profileClass = profileClass;
        }

        /// <summary>True for a property marked Ignore or DeltaMapperIgnore, with or without Attribute.</summary>
        public static bool IsMarkedIgnored(IPropertySymbol property)
            => property.GetAttributes().Any(a => a.AttributeClass is { } type && IgnoreAttributeNames.Contains(type.Name));

        /// <summary>The first property whose name equals <paramref name="name"/> in any case, or null.</summary>
        /// <remarks>Emitter and analyzer both match this way, so they pick the same source member.</remarks>
        public static IPropertySymbol? FindByName(IReadOnlyList<IPropertySymbol> properties, string name)
            => properties.FirstOrDefault(p => string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase));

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

        /// <summary>True when generated code can set the property, by assignment or an object initializer.</summary>
        /// <remarks>An initializer needs <paramref name="type"/> to have a parameterless constructor.</remarks>
        public bool CanFill(INamedTypeSymbol type, IPropertySymbol property)
            => CanAssign(property) || CanInitialize(type, property);

        /// <summary>The accessible init-only properties generated code can set in an object initializer.</summary>
        public IReadOnlyList<IPropertySymbol> GetInitializable(INamedTypeSymbol type)
            => GetWritable(type).Where(p => CanInitialize(type, p)).ToList();

        /// <summary>True for an accessible init-only setter on a type that has a parameterless constructor.</summary>
        /// <remarks>Only an object initializer sets it; without that constructor there is none.</remarks>
        private bool CanInitialize(INamedTypeSymbol type, IPropertySymbol property)
            => property.SetMethod is { IsInitOnly: true } setter
               && IsAccessible(setter)
               && HasParameterlessConstructor(type);

        private IEnumerable<IPropertySymbol> VisibleProperties(INamedTypeSymbol type)
            => DeclaringTypes(type)
                .SelectMany(t => t.GetMembers().OfType<IPropertySymbol>())
                .Where(p => !p.IsStatic && !p.IsIndexer && IsAccessible(p));

        private bool HasParameterlessConstructor(INamedTypeSymbol type)
            => type.IsValueType || type.InstanceConstructors.Any(c => c.Parameters.Length == 0 && IsAccessible(c));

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
