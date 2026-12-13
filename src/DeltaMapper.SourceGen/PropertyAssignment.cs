using System.Collections.Generic;
using Microsoft.CodeAnalysis;

namespace DeltaMapper.SourceGen
{
    /// <summary>The one rule that decides how a source property feeds a destination property.</summary>
    /// <remarks>The emitter writes the line it returns; the analyzer treats a null result as unmapped.</remarks>
    internal static class PropertyAssignment
    {
        /// <summary>The assignment statement for the pair of properties, or null when the generator skips it.</summary>
        /// <remarks>knownPairs holds the pairs of the profile class, which enable nested and element mapping.</remarks>
        public static string? Build(
            IPropertySymbol srcProp,
            IPropertySymbol dstProp,
            IReadOnlyList<(INamedTypeSymbol Src, INamedTypeSymbol Dst)> knownPairs)
        {
            var dstType = dstProp.Type;
            var srcName = srcProp.Name;
            var dstName = dstProp.Name;

            if (dstType is IArrayTypeSymbol dstArray)
                return BuildCollectionAssignment(srcProp, dstName, dstArray.ElementType, "ToArray", knownPairs);

            if (dstType is INamedTypeSymbol dstList && TypeShapes.IsListType(dstList))
            {
                var dstElement = GetCollectionElementType(dstList);
                return dstElement is null
                    ? null
                    : BuildCollectionAssignment(srcProp, dstName, dstElement, "ToList", knownPairs);
            }

            // ── nested complex type ──────────────────────────────────────────
            if (dstType is INamedTypeSymbol dstComplex && TypeShapes.IsComplexType(dstComplex))
            {
                if (srcProp.Type is INamedTypeSymbol srcComplex &&
                    FindPair(knownPairs, srcComplex, dstComplex) is { } nestedPair)
                {
                    return BuildNestedAssignment(srcName, dstName, srcComplex, nestedPair);
                }

                // No known pair: a same-type class member is copied when set; a value type copies below.
                if (dstComplex.IsReferenceType && ValueConversion.IsAssignable(srcProp.Type, dstType))
                    return $"{NotNullGuard(srcName, srcProp.Type)}dst.{dstName} = src.{srcName};";
            }

            // ── same-type assignment, or a conversion Map makes between value types ──
            if (ValueConversion.IsAssignable(srcProp.Type, dstType))
                return $"dst.{dstName} = {ValueConversion.Read($"src.{srcName}", srcProp.Type, dstType)};";

            return null; // type mismatch
        }

        /// <summary>Copies a collection member: directly for equal elements, else by mapping each element.</summary>
        /// <remarks>materialize is the LINQ call that builds the destination collection.</remarks>
        private static string? BuildCollectionAssignment(
            IPropertySymbol srcProp,
            string dstName,
            ITypeSymbol dstElement,
            string materialize,
            IReadOnlyList<(INamedTypeSymbol Src, INamedTypeSymbol Dst)> knownPairs)
        {
            var srcElement = GetSourceElementType(srcProp.Type);
            if (srcElement is null)
                return null;

            var read = $"dst.{dstName} = src.{srcProp.Name}?";

            if (SymbolEqualityComparer.Default.Equals(srcElement, dstElement))
                return $"{read}.{materialize}();";

            if (dstElement is INamedTypeSymbol dstNamed &&
                srcElement is INamedTypeSymbol srcNamed &&
                FindPair(knownPairs, srcNamed, dstNamed) is { } elementPair)
            {
                return $"{read}.Select({BuildElementMapper(srcNamed, elementPair)}).{materialize}();";
            }

            return null;
        }

        /// <summary>The element type of an array or a one-argument generic collection, or null.</summary>
        private static ITypeSymbol? GetSourceElementType(ITypeSymbol type)
            => type is IArrayTypeSymbol array ? array.ElementType : GetCollectionElementType(type as INamedTypeSymbol);

        /// <summary>The prefix that runs a member assignment only for a non-null reference source.</summary>
        private static string NotNullGuard(string srcName, ITypeSymbol srcType)
            => srcType.IsReferenceType ? $"if (src.{srcName} is not null) " : "";

        /// <summary>Maps a nested member; a null source leaves the destination member as it is.</summary>
        /// <remarks>A struct destination is built by its factory: a struct passed to a map method is a copy.</remarks>
        private static string BuildNestedAssignment(
            string srcName,
            string dstName,
            INamedTypeSymbol srcType,
            (INamedTypeSymbol Src, INamedTypeSymbol Dst) nestedPair)
        {
            var guard = NotNullGuard(srcName, srcType);
            var pairName = PairNames.For(nestedPair.Src, nestedPair.Dst);

            if (nestedPair.Dst.IsValueType)
                return $"{guard}dst.{dstName} = Create_{pairName}(src.{srcName});";

            var dstFull = nestedPair.Dst.ToDisplayString();
            return $"{guard}{{ dst.{dstName} = new {dstFull}(); Map_{pairName}(src.{srcName}, dst.{dstName}); }}";
        }

        /// <summary>The lambda that maps one collection element; a null class element stays null or default.</summary>
        /// <remarks>A struct destination is built by its factory: a struct passed to a map method is a copy.</remarks>
        private static string BuildElementMapper(
            INamedTypeSymbol srcElement,
            (INamedTypeSymbol Src, INamedTypeSymbol Dst) nestedPair)
        {
            var pairName = PairNames.For(nestedPair.Src, nestedPair.Dst);

            if (nestedPair.Dst.IsValueType)
            {
                var create = $"Create_{pairName}(x)";
                return srcElement.IsReferenceType ? $"x => x is null ? default : {create}" : $"x => {create}";
            }

            var nullGuard = srcElement.IsReferenceType ? "if (x is null) return null!; " : "";
            var dstFull = nestedPair.Dst.ToDisplayString();
            return $"x => {{ {nullGuard}var mapped = new {dstFull}(); Map_{pairName}(x, mapped); return mapped; }}";
        }

        private static ITypeSymbol? GetCollectionElementType(INamedTypeSymbol? type)
        {
            if (type is null || !type.IsGenericType) return null;
            return type.TypeArguments.Length == 1 ? type.TypeArguments[0] : null;
        }

        private static (INamedTypeSymbol Src, INamedTypeSymbol Dst)?
            FindPair(IReadOnlyList<(INamedTypeSymbol Src, INamedTypeSymbol Dst)> pairs,
                     INamedTypeSymbol src, INamedTypeSymbol dst)
        {
            foreach (var pair in pairs)
            {
                if (SymbolEqualityComparer.Default.Equals(pair.Src, src) &&
                    SymbolEqualityComparer.Default.Equals(pair.Dst, dst))
                    return pair;
            }
            return null;
        }
    }
}
