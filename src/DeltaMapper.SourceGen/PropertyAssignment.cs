using System.Collections.Generic;
using Microsoft.CodeAnalysis;

namespace DeltaMapper.SourceGen
{
    /// <summary>The one rule that decides how a source property feeds a destination property.</summary>
    /// <remarks>The emitter writes what it returns; the analyzer treats a null result as unmapped.</remarks>
    internal static class PropertyAssignment
    {
        /// <summary>The assignment statement for the pair of properties, or null when the generator skips it.</summary>
        /// <remarks>knownPairs enable nested mapping; substitute is the member's [NullSubstitute].</remarks>
        public static string? Build(
            IPropertySymbol srcProp,
            IPropertySymbol dstProp,
            IReadOnlyList<(INamedTypeSymbol Src, INamedTypeSymbol Dst)> knownPairs,
            NullSubstituteConfig? substitute)
        {
            if (Resolve(srcProp, dstProp, knownPairs, substitute) is not { } copy)
                return null;

            var guard = copy.NonNullAccess is null ? "" : $"if ({copy.NonNullAccess} is not null) ";
            return $"{guard}dst.{dstProp.Name} = {copy.Value};";
        }

        /// <summary>The value an object initializer gives the destination property, or null if skipped.</summary>
        /// <remarks>Same rule as <see cref="Build"/>; a null source gives null, as Map does.</remarks>
        public static string? BuildInitializerValue(
            IPropertySymbol srcProp,
            IPropertySymbol dstProp,
            IReadOnlyList<(INamedTypeSymbol Src, INamedTypeSymbol Dst)> knownPairs,
            NullSubstituteConfig? substitute)
        {
            if (Resolve(srcProp, dstProp, knownPairs, substitute) is not { } copy)
                return null;

            return copy.NonNullAccess is null ? copy.Value : $"{copy.NonNullAccess} is null ? default! : {copy.Value}";
        }

        private static MemberCopy? Resolve(
            IPropertySymbol srcProp,
            IPropertySymbol dstProp,
            IReadOnlyList<(INamedTypeSymbol Src, INamedTypeSymbol Dst)> knownPairs,
            NullSubstituteConfig? substitute)
        {
            var dstType = dstProp.Type;
            var srcName = srcProp.Name;

            if (substitute is not null && NullSubstitution.Read(srcProp, dstProp, substitute.Value) is { } substituted)
                return new MemberCopy(substituted);

            if (dstType is IArrayTypeSymbol dstArray)
                return BuildCollectionValue(srcProp, dstArray.ElementType, "ToArray", knownPairs);

            if (dstType is INamedTypeSymbol dstList && TypeShapes.IsListType(dstList))
            {
                var dstElement = GetCollectionElementType(dstList);
                return dstElement is null
                    ? null
                    : BuildCollectionValue(srcProp, dstElement, "ToList", knownPairs);
            }

            // ── nested complex type ──────────────────────────────────────────
            if (dstType is INamedTypeSymbol dstComplex && TypeShapes.IsComplexType(dstComplex))
            {
                if (srcProp.Type is INamedTypeSymbol srcComplex &&
                    HasPair(knownPairs, srcComplex, dstComplex))
                {
                    return BuildNestedValue(srcName, srcComplex, dstComplex, knownPairs);
                }

                // No known pair: a same-type class member is copied when set; a value type copies below.
                if (dstComplex.IsReferenceType && ValueConversion.IsAssignable(srcProp.Type, dstType))
                    return new MemberCopy($"src.{srcName}", NonNullAccessOf(srcName, srcProp.Type));
            }

            // ── same-type assignment, or a conversion Map makes between value types ──
            if (ValueConversion.IsAssignable(srcProp.Type, dstType))
                return new MemberCopy(ValueConversion.Read($"src.{srcName}", srcProp.Type, dstType));

            return null; // type mismatch
        }

        /// <summary>Copies a collection member: directly for equal elements, else by mapping each element.</summary>
        /// <remarks>materialize is the LINQ call that builds the destination collection.</remarks>
        private static MemberCopy? BuildCollectionValue(
            IPropertySymbol srcProp,
            ITypeSymbol dstElement,
            string materialize,
            IReadOnlyList<(INamedTypeSymbol Src, INamedTypeSymbol Dst)> knownPairs)
        {
            var srcElement = GetSourceElementType(srcProp.Type);
            if (srcElement is null)
                return null;

            var read = $"src.{srcProp.Name}?";

            if (SymbolEqualityComparer.Default.Equals(srcElement, dstElement))
                return new MemberCopy($"{read}.{materialize}()");

            if (dstElement is INamedTypeSymbol dstNamed &&
                srcElement is INamedTypeSymbol srcNamed &&
                HasPair(knownPairs, srcNamed, dstNamed))
            {
                return new MemberCopy($"{read}.Select({BuildElementMapper(srcNamed, dstNamed, knownPairs)}).{materialize}()");
            }

            return null;
        }

        /// <summary>The element type of an array or a one-argument generic collection, or null.</summary>
        private static ITypeSymbol? GetSourceElementType(ITypeSymbol type)
            => type is IArrayTypeSymbol array ? array.ElementType : GetCollectionElementType(type as INamedTypeSymbol);

        /// <summary>The source access that must not be null for the member to be copied, or null.</summary>
        private static string? NonNullAccessOf(string srcName, ITypeSymbol srcType)
            => srcType.IsReferenceType ? $"src.{srcName}" : null;

        /// <summary>Maps a nested member through its factory, guarded by the nested source being non-null.</summary>
        /// <remarks>The factory fills init-only members, which a map method over a new instance cannot set.</remarks>
        private static MemberCopy BuildNestedValue(
            string srcName,
            INamedTypeSymbol srcType,
            INamedTypeSymbol dstType,
            IReadOnlyList<(INamedTypeSymbol Src, INamedTypeSymbol Dst)> knownPairs)
        {
            var create = $"Create_{PairNames.For(srcType, dstType, knownPairs)}(src.{srcName})";
            return new MemberCopy(create, NonNullAccessOf(srcName, srcType));
        }

        /// <summary>The lambda that maps one collection element by its factory; a null element stays null.</summary>
        private static string BuildElementMapper(
            INamedTypeSymbol srcElement,
            INamedTypeSymbol dstElement,
            IReadOnlyList<(INamedTypeSymbol Src, INamedTypeSymbol Dst)> knownPairs)
        {
            var create = $"Create_{PairNames.For(srcElement, dstElement, knownPairs)}(x)";
            return srcElement.IsReferenceType ? $"x => x is null ? default! : {create}" : $"x => {create}";
        }

        private static ITypeSymbol? GetCollectionElementType(INamedTypeSymbol? type)
        {
            if (type is null || !type.IsGenericType) return null;
            return type.TypeArguments.Length == 1 ? type.TypeArguments[0] : null;
        }

        internal static bool HasPair(
            IReadOnlyList<(INamedTypeSymbol Src, INamedTypeSymbol Dst)> pairs,
            INamedTypeSymbol src,
            INamedTypeSymbol dst)
        {
            foreach (var pair in pairs)
            {
                if (SymbolEqualityComparer.Default.Equals(pair.Src, src) &&
                    SymbolEqualityComparer.Default.Equals(pair.Dst, dst))
                    return true;
            }
            return false;
        }

        /// <summary>How one member is copied: its value, and what to do when the source is null.</summary>
        private sealed class MemberCopy
        {
            /// <summary>The expression of the destination member's value.</summary>
            public string Value { get; }

            /// <summary>The source access that must be non-null to copy; null for no guard.</summary>
            public string? NonNullAccess { get; }

            public MemberCopy(string value, string? nonNullAccess = null)
            {
                Value = value;
                NonNullAccess = nonNullAccess;
            }
        }
    }
}
