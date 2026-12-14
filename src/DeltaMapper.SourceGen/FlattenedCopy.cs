using System.Collections.Generic;
using System.Text;
using Microsoft.CodeAnalysis;

namespace DeltaMapper.SourceGen
{
    /// <summary>The one rule that decides how a flattened chain of source properties feeds a member.</summary>
    /// <remarks>Mirrors the runtime: a null link gives null, and null into a struct member sets nothing.</remarks>
    internal static class FlattenedCopy
    {
        /// <summary>How the member is copied from the chain, or null when its leaf cannot feed the member.</summary>
        public static MemberCopy? Resolve(
            MappableProperties properties,
            SourceMatch match,
            IPropertySymbol dstProp)
        {
            var read = new ChainRead(match.Path);
            var copy = Substituted(properties, read, match, dstProp) ?? Plain(properties, read, match, dstProp);
            if (copy is not null)
                copy.SourcePath = match.Path;

            return copy;
        }

        /// <summary>True when the leaf feeds the member: as is, or widened where a [NullSubstitute] is set.</summary>
        /// <remarks>The runtime reads a widening leaf only for a member with a substitute.</remarks>
        private static bool LeafFeeds(MappableProperties properties, SourceMatch match, IPropertySymbol dstProp)
            => properties.CanAssignFlattenedLeaf(match.Leaf.Type, dstProp.Type)
                || (match.Substitute is not null && ValueConversion.IsSameOrWidenedValue(match.Leaf.Type, dstProp.Type));

        /// <summary>The leaf, or the substitute where a link or the leaf is null; a constant if no leaf fits.</summary>
        /// <remarks>Null when the substitute cannot apply: <see cref="Plain"/> copies the leaf as it is.</remarks>
        private static MemberCopy? Substituted(
            MappableProperties properties,
            ChainRead read,
            SourceMatch match,
            IPropertySymbol dstProp)
        {
            if (match.Substitute is not { } substitute)
                return null;

            if (!LeafFeeds(properties, match, dstProp))
                return NullSubstitution.Constant(dstProp, substitute) is { } constant
                    ? new MemberCopy(constant, plainRead: true)
                    : null;

            var leaf = match.Leaf.Type;
            var canBeNull = read.HasNullableLink || NullSubstitution.CanBeNull(leaf);
            if (NullSubstitution.Read(read.Conditional, leaf, canBeNull, dstProp, substitute) is { } value)
                return new MemberCopy(value, plainRead: true);

            // A null substitute gives a struct member its default where the chain is null, not the member as it is.
            return substitute.Value is null && canBeNull && NullHandling.IsNonNullableValueType(dstProp.Type)
                ? new MemberCopy($"{read.Conditional} ?? default", plainRead: true)
                : null;
        }

        /// <summary>The leaf as it is: null where a link is null, and no assignment into a struct member.</summary>
        private static MemberCopy? Plain(
            MappableProperties properties,
            ChainRead read,
            SourceMatch match,
            IPropertySymbol dstProp)
        {
            if (!LeafFeeds(properties, match, dstProp))
                return null;

            var leaf = match.Leaf.Type;
            var leafIsNullable = ValueConversion.IsNullable(leaf);
            if (NullHandling.IsNonNullableValueType(dstProp.Type) && (read.HasNullableLink || leafIsNullable))
                return new MemberCopy(read.Plain + (leafIsNullable ? ".Value" : ""), read.Conditional);

            var maybeNull = read.HasNullableLink || leafIsNullable || NullHandling.IsNullableReference(leaf);
            return new MemberCopy(
                NullHandling.ForgiveMember(read.Conditional, leaf, dstProp.Type, maybeNull),
                plainRead: true);
        }

        /// <summary>The source expressions that read a chain: null-conditional, and with every link set.</summary>
        private sealed class ChainRead
        {
            private const string Dot = ".";
            private const string NullConditionalDot = "?.";
            private const string ValueDot = ".Value.";

            public ChainRead(IReadOnlyList<IPropertySymbol> path)
            {
                var conditional = new StringBuilder("src");
                var plain = new StringBuilder("src");
                ITypeSymbol? owner = null;

                foreach (var property in path)
                {
                    var (conditionalDot, plainDot) = Dots(owner, property);
                    conditional.Append(conditionalDot).Append(property.Name);
                    plain.Append(plainDot).Append(property.Name);
                    HasNullableLink |= conditionalDot == NullConditionalDot;
                    owner = property.Type;
                }

                Conditional = conditional.ToString();
                Plain = plain.ToString();
            }

            /// <summary>The chain with <c>?.</c> after each link that can be null: null in, null out.</summary>
            public string Conditional { get; }

            /// <summary>The chain with plain dots, for a read after the conditional one found it set.</summary>
            public string Plain { get; }

            /// <summary>True when a link before the leaf can be null, so the chain can end in null.</summary>
            public bool HasNullableLink { get; }

            /// <summary>The dots before a property; a null reference or nullable struct stops the chain.</summary>
            /// <remarks><c>HasValue</c> and <c>Value</c> of a nullable struct are read as they are.</remarks>
            private static (string Conditional, string Plain) Dots(ITypeSymbol? owner, IPropertySymbol next)
            {
                if (owner is null)
                    return (Dot, Dot);

                if (owner.IsReferenceType)
                    return (NullConditionalDot, Dot);

                return ValueConversion.IsNullable(owner) && !ValueConversion.IsNullable(next.ContainingType)
                    ? (NullConditionalDot, ValueDot)
                    : (Dot, Dot);
            }
        }
    }
}
