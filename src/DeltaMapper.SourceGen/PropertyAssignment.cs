using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis;

namespace DeltaMapper.SourceGen
{
    /// <summary>The one rule that decides how a source property feeds a destination property.</summary>
    /// <remarks>The emitter writes what it returns; the analyzer treats a null result as unmapped.</remarks>
    internal static class PropertyAssignment
    {
        /// <summary>The assignment statement for the pair of properties, or null when the generator skips it.</summary>
        /// <remarks>A null source gives null (a struct keeps its value); knownPairs enable nesting.</remarks>
        public static string? Build(
            IPropertySymbol srcProp,
            IPropertySymbol dstProp,
            ProfilePairs knownPairs,
            NullSubstituteConfig? substitute)
        {
            if (Resolve(srcProp, dstProp, knownPairs, substitute) is not { } copy)
                return null;

            if (copy.NonNullAccess is not { } access)
                return $"dst.{dstProp.Name} = {copy.Value};";

            // A struct destination never takes the same-type route, so ForgiveTypeArguments is false here.
            return IsNonNullableValueType(dstProp.Type)
                ? $"if ({access} is not null) dst.{dstProp.Name} = {copy.Value};"
                : $"dst.{dstProp.Name} = {NullOrForgiven(access, copy)};";
        }

        /// <summary>True for a struct member that cannot hold null, so a null source leaves it as it is.</summary>
        private static bool IsNonNullableValueType(ITypeSymbol type)
            => type.IsValueType && !ValueConversion.IsNullable(type);

        /// <summary>The value an object initializer gives the destination property, or null if skipped.</summary>
        /// <remarks>As <see cref="Build"/>, except that an initializer gives a struct member default.</remarks>
        public static string? BuildInitializerValue(
            IPropertySymbol srcProp,
            IPropertySymbol dstProp,
            ProfilePairs knownPairs,
            NullSubstituteConfig? substitute)
        {
            if (Resolve(srcProp, dstProp, knownPairs, substitute) is not { } copy)
                return null;

            return copy.NonNullAccess is { } access ? NullOrForgiven(access, copy) : copy.Value;
        }

        private static MemberCopy? Resolve(
            IPropertySymbol srcProp,
            IPropertySymbol dstProp,
            ProfilePairs knownPairs,
            NullSubstituteConfig? substitute)
        {
            var dstType = dstProp.Type;
            var srcName = srcProp.Name;

            if (substitute is not null && NullSubstitution.Read(srcProp, dstProp, substitute) is { } substituted)
                return new MemberCopy(substituted);

            if (TypeShapes.GetSingleDimensionArrayElementType(dstType) is { } dstArrayElement)
                return BuildCollectionValue(srcProp, dstProp, dstArrayElement, "ToArray", knownPairs);

            if (dstType is INamedTypeSymbol dstList && TypeShapes.IsBuiltFrom(dstList, srcProp.Type))
                return BuildCollectionValue(srcProp, dstProp, dstList.TypeArguments[0], "ToList", knownPairs);

            // ── nested complex type ──────────────────────────────────────────
            if (dstType is INamedTypeSymbol dstComplex && TypeShapes.IsComplexType(dstComplex))
            {
                if (srcProp.Type is INamedTypeSymbol srcComplex &&
                    HasPair(knownPairs, srcComplex, dstComplex))
                {
                    return BuildNestedValue(srcName, srcComplex, dstComplex, knownPairs);
                }

                // No known pair: a same-type class member is copied, null included; a value type copies below.
                if (dstComplex.IsReferenceType && ValueConversion.IsAssignable(srcProp.Type, dstType))
                {
                    var forgive = TypeArgumentsDiffer(srcProp.Type, dstType);
                    return new MemberCopy($"src.{srcName}", NonNullAccessOf(srcName, srcProp.Type), forgive);
                }
            }

            // ── same-type assignment, or a conversion Map makes between value types ──
            if (ValueConversion.IsAssignable(srcProp.Type, dstType))
            {
                var read = ValueConversion.Read($"src.{srcName}", srcProp.Type, dstType);
                return new MemberCopy(ForgiveMember(read, srcProp.Type, dstType, IsNullableReference(srcProp.Type)));
            }

            return null; // type mismatch
        }

        /// <summary>Copies a collection member: directly for equal elements, else by mapping each element.</summary>
        /// <remarks>materialize is the LINQ call that builds the destination collection.</remarks>
        private static MemberCopy? BuildCollectionValue(
            IPropertySymbol srcProp,
            IPropertySymbol dstProp,
            ITypeSymbol dstElement,
            string materialize,
            ProfilePairs knownPairs)
        {
            var srcElement = TypeShapes.GetEnumerableElementType(srcProp.Type);
            if (srcElement is null)
                return null;

            var ambiguous = TypeShapes.EnumeratesSeveralTypes(srcProp.Type);

            if (SymbolEqualityComparer.Default.Equals(srcElement, dstElement))
            {
                var elementsDiffer = !SymbolEqualityComparer.IncludeNullability.Equals(srcElement, dstElement);
                var call = ambiguous ? materialize + TypeArguments(srcElement) : materialize;
                var chain = $".{call}()";
                return new MemberCopy(NullSafeChain(srcProp, dstProp, chain, elementsDiffer));
            }

            var (srcMapped, dstMapped) = ValueConversion.ElementMapPair(srcElement, dstElement);
            if (dstMapped is INamedTypeSymbol dstNamed &&
                srcMapped is INamedTypeSymbol srcNamed &&
                HasPair(knownPairs, srcNamed, dstNamed))
            {
                var unwrapsSource = !SymbolEqualityComparer.Default.Equals(srcMapped, srcElement);
                var castsToNullable = !SymbolEqualityComparer.Default.Equals(dstMapped, dstElement);
                var mapper = BuildElementMapper(srcNamed, dstNamed, unwrapsSource, castsToNullable, knownPairs);
                var select = ambiguous ? "Select" + TypeArguments(srcElement, dstElement) : "Select";
                var chain = $".{select}({mapper}).{materialize}()";
                var mappedElementsDiffer = dstNamed.NullableAnnotation == NullableAnnotation.Annotated
                    || HasNullableTypeArgument(dstNamed);
                return new MemberCopy(NullSafeChain(srcProp, dstProp, chain, mappedElementsDiffer));
            }

            return null;
        }

        /// <summary>The type arguments of a LINQ call, for a source the compiler cannot infer them from.</summary>
        private static string TypeArguments(params ITypeSymbol[] types)
            => $"<{string.Join(", ", types.Select(type => type.ToDisplayString()))}>";

        /// <summary>The null-safe call chain on a source collection; null in gives null out, as Map does.</summary>
        /// <remarks>Reads the source once; elementsDiffer is true when the elements differ in nullability.</remarks>
        private static string NullSafeChain(
            IPropertySymbol srcProp,
            IPropertySymbol dstProp,
            string chain,
            bool elementsDiffer)
        {
            var read = $"src.{srcProp.Name}";
            var maybeNull = srcProp.Type.IsReferenceType;
            var value = maybeNull ? $"{read}?{chain}" : read + chain;
            return Forgive(value, NullIntoNonNullable(maybeNull, dstProp.Type) || elementsDiffer);
        }

        /// <summary>The member value with `!` when null enters a non-null member or type arguments differ.</summary>
        private static string ForgiveMember(string value, ITypeSymbol srcType, ITypeSymbol dstType, bool maybeNull)
            => Forgive(value, NullIntoNonNullable(maybeNull, dstType) || TypeArgumentsDiffer(srcType, dstType));

        /// <summary>The value with `!` appended when the compiler would otherwise warn.</summary>
        private static string Forgive(string value, bool wouldWarn) => wouldWarn ? value + "!" : value;

        /// <summary>True when a value that may be null feeds a destination that is not annotated nullable.</summary>
        private static bool NullIntoNonNullable(bool maybeNull, ITypeSymbol dstType)
            => maybeNull && dstType.NullableAnnotation == NullableAnnotation.NotAnnotated;

        /// <summary>True when two types equal but for nullability differ in it below the top level.</summary>
        /// <remarks>An oblivious type argument differs from an annotated one; a numeric conversion does not.</remarks>
        private static bool TypeArgumentsDiffer(ITypeSymbol srcType, ITypeSymbol dstType)
            => SymbolEqualityComparer.Default.Equals(srcType, dstType)
                && !SymbolEqualityComparer.IncludeNullability.Equals(
                    srcType.WithNullableAnnotation(NullableAnnotation.NotAnnotated),
                    dstType.WithNullableAnnotation(NullableAnnotation.NotAnnotated));

        /// <summary>True when a type argument, at any depth, is a reference type annotated nullable.</summary>
        /// <remarks>A generated factory returns its pair's type without such arguments.</remarks>
        private static bool HasNullableTypeArgument(ITypeSymbol type)
        {
            switch (type)
            {
                case IArrayTypeSymbol array:
                    return IsOrContainsNullableReference(array.ElementType);
                case INamedTypeSymbol named:
                    return named.TypeArguments.Any(IsOrContainsNullableReference);
                default:
                    return false;
            }
        }

        /// <summary>True when the type is a reference type annotated nullable, or has such a type argument.</summary>
        private static bool IsOrContainsNullableReference(ITypeSymbol type)
            => IsNullableReference(type) || HasNullableTypeArgument(type);

        /// <summary>True when a read of this type can be null: a reference type annotated nullable.</summary>
        private static bool IsNullableReference(ITypeSymbol type)
            => type.IsReferenceType && type.NullableAnnotation == NullableAnnotation.Annotated;

        /// <summary>The expression that gives null for a null access and the value otherwise.</summary>
        private static string NullOr(string access, string value) => $"{access} is null ? default! : {value}";

        /// <summary>The copy's value, or null for a null access; `!` wraps it when type arguments differ.</summary>
        /// <remarks>A conditional loses the `!` a bare value carries, so the whole conditional is forgiven.</remarks>
        private static string NullOrForgiven(string access, MemberCopy copy)
        {
            var value = NullOr(access, copy.Value);
            return copy.ForgiveTypeArguments ? $"({value})!" : value;
        }

        /// <summary>The source access whose null value gives null (a struct member keeps its value), or null.</summary>
        private static string? NonNullAccessOf(string srcName, ITypeSymbol srcType)
            => srcType.IsReferenceType ? $"src.{srcName}" : null;

        /// <summary>Maps a nested member through its factory; a null nested source gives null.</summary>
        /// <remarks>The factory fills init-only members, which a map method over a new instance cannot set.</remarks>
        private static MemberCopy BuildNestedValue(
            string srcName,
            INamedTypeSymbol srcType,
            INamedTypeSymbol dstType,
            ProfilePairs knownPairs)
        {
            var create = $"Create_{PairNames.For(srcType, dstType, knownPairs)}(src.{srcName})";
            return new MemberCopy(create, NonNullAccessOf(srcName, srcType));
        }

        /// <summary>The lambda that maps one collection element by its factory; a null element stays null.</summary>
        /// <remarks>The pair is unwrapped from Nullable where the source or destination element was one.</remarks>
        private static string BuildElementMapper(
            INamedTypeSymbol srcPair,
            INamedTypeSymbol dstPair,
            bool unwrapsSource,
            bool castsToNullable,
            ProfilePairs knownPairs)
        {
            var create = $"Create_{PairNames.For(srcPair, dstPair, knownPairs)}({(unwrapsSource ? "x.Value" : "x")})";
            var value = castsToNullable ? $"({dstPair.ToDisplayString()}?){create}" : create;
            return srcPair.IsReferenceType || unwrapsSource ? $"x => {NullOr("x", value)}" : $"x => {value}";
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

            /// <summary>The source access whose null gives a null member; null when the value is never null.</summary>
            public string? NonNullAccess { get; }

            /// <summary>True when the value needs `!` because its type arguments differ in nullability.</summary>
            public bool ForgiveTypeArguments { get; }

            public MemberCopy(string value, string? nonNullAccess = null, bool forgiveTypeArguments = false)
            {
                Value = value;
                NonNullAccess = nonNullAccess;
                ForgiveTypeArguments = forgiveTypeArguments;
            }
        }
    }
}
