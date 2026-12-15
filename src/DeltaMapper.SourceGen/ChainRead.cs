using System.Collections.Generic;
using System.Text;
using Microsoft.CodeAnalysis;

namespace DeltaMapper.SourceGen
{
    /// <summary>The source expressions that read a chain: null-conditional, and with every link set.</summary>
    internal sealed class ChainRead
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
            CanEndInNull = HasNullableLink || NullSubstitution.CanBeNull(path[path.Count - 1].Type);
        }

        /// <summary>The chain with <c>?.</c> after each link that can be null: null in, null out.</summary>
        public string Conditional { get; }

        /// <summary>The chain with plain dots, for a read after the conditional one found it set.</summary>
        public string Plain { get; }

        /// <summary>True when a link before the leaf can be null, so the chain can end in null.</summary>
        public bool HasNullableLink { get; }

        /// <summary>True when the chain reads null: a link before the leaf can be null, or the leaf can.</summary>
        public bool CanEndInNull { get; }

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
