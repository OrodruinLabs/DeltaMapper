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
        private const string SetsRequiredMembersAttributeName =
            "System.Diagnostics.CodeAnalysis.SetsRequiredMembersAttribute";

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

        /// <summary>True when generated code assigns the property after construction, not in the initializer.</summary>
        public bool CanAssignAfterConstruction(INamedTypeSymbol type, IPropertySymbol property)
            => CanAssign(property) && !SetsInInitializer(property, InitializerMustSetRequired(type));

        /// <summary>True when generated code can set the property, by assignment or an object initializer.</summary>
        public bool CanFill(IPropertySymbol property)
            => CanAssign(property) || CanInitialize(property);

        /// <summary>The properties the initializer sets: init-only ones, and required ones it must set.</summary>
        public IReadOnlyList<IPropertySymbol> GetInitializable(INamedTypeSymbol type)
        {
            var mustSetRequired = InitializerMustSetRequired(type);
            return GetWritable(type).Where(p => SetsInInitializer(p, mustSetRequired)).ToList();
        }

        /// <summary>True when the type has required members its constructor does not set.</summary>
        private bool InitializerMustSetRequired(INamedTypeSymbol type)
            => GetRequiredMembers(type).Count > 0;

        private bool SetsInInitializer(IPropertySymbol property, bool mustSetRequired)
            => CanInitialize(property) || (mustSetRequired && property.IsRequired && CanAssign(property));

        /// <summary>True for an accessible init-only setter; only an object initializer sets it.</summary>
        private bool CanInitialize(IPropertySymbol property)
            => property.SetMethod is { IsInitOnly: true } setter && IsAccessible(setter);

        private IEnumerable<IPropertySymbol> VisibleProperties(INamedTypeSymbol type)
            => DeclaringTypes(type)
                .SelectMany(t => t.GetMembers().OfType<IPropertySymbol>())
                .Where(p => !p.IsStatic && !p.IsIndexer && IsAccessible(p));

        /// <summary>True for a concrete type <c>new T()</c> builds: a callable constructor, or a bare struct.</summary>
        /// <remarks>An abstract type has no constructor <c>new()</c> can reach, so it never qualifies.</remarks>
        public bool CanConstruct(INamedTypeSymbol type)
        {
            if (type.IsAbstract)
                return false;

            return NoArgumentConstructor(type) is not null || IsDefaultInitializedStruct(type);
        }

        /// <summary>The required members the initializer must set: none when the constructor sets them.</summary>
        /// <remarks>An override repeats <c>required</c>, so each name counts once, most derived first.</remarks>
        public IReadOnlyList<ISymbol> GetRequiredMembers(INamedTypeSymbol type)
        {
            if (NoArgumentConstructor(type) is { } constructor && SetsRequiredMembers(constructor))
                return Array.Empty<ISymbol>();

            var seenNames = new HashSet<string>(StringComparer.Ordinal);
            return DeclaringTypes(type)
                .SelectMany(t => t.GetMembers())
                .Where(m => IsRequiredMember(m) && seenNames.Add(m.Name))
                .ToList();
        }

        /// <summary>The accessible constructor <c>new T()</c> binds to, or null when none or several compete.</summary>
        /// <remarks>A parameterless one wins, then one needing no <c>params</c> expansion, as in C#.</remarks>
        private IMethodSymbol? NoArgumentConstructor(INamedTypeSymbol type)
        {
            var accessible = ArgumentFreeConstructors(type)
                .Where(c => _compilation.IsSymbolAccessibleWithin(c, _profileClass, throughType: type))
                .ToList();

            var parameterless = accessible.Where(c => c.Parameters.Length == 0).ToList();
            var normalForm = accessible.Where(c => !c.Parameters.Any(p => p.IsParams)).ToList();
            var preferred = parameterless.Count > 0 ? parameterless : normalForm.Count > 0 ? normalForm : accessible;

            return preferred.Count == 1 ? preferred[0] : null;
        }

        /// <summary>The constructors <c>new T()</c> can call without arguments.</summary>
        /// <remarks>A struct counts only its parameterless one; a class also counts optional and params ones.</remarks>
        private static IEnumerable<IMethodSymbol> ArgumentFreeConstructors(INamedTypeSymbol type)
            => type.InstanceConstructors.Where(c => type.IsValueType
                ? c.Parameters.Length == 0
                : c.Parameters.All(p => p.IsOptional || p.IsParams));

        /// <summary>True for a struct with no parameterless constructor: <c>new T()</c> is its default value.</summary>
        private static bool IsDefaultInitializedStruct(INamedTypeSymbol type)
            => type.IsValueType && !ArgumentFreeConstructors(type).Any();

        private static bool SetsRequiredMembers(IMethodSymbol constructor)
            => constructor.GetAttributes()
                .Any(a => a.AttributeClass?.ToDisplayString() == SetsRequiredMembersAttributeName);

        private static bool IsRequiredMember(ISymbol member)
            => member is IPropertySymbol { IsRequired: true } or IFieldSymbol { IsRequired: true };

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
