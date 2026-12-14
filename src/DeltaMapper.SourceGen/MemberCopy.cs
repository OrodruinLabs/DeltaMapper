using System.Collections.Generic;
using Microsoft.CodeAnalysis;

namespace DeltaMapper.SourceGen
{
    /// <summary>How one member is copied: its value, and what to do when the source is null.</summary>
    internal sealed class MemberCopy
    {
        /// <summary>The expression of the destination member's value.</summary>
        public string Value { get; }

        /// <summary>The source properties the copy reads, outermost first; set when the copy is resolved.</summary>
        public IReadOnlyList<IPropertySymbol>? SourcePath { get; internal set; }

        /// <summary>The source access whose null gives a null member; null when the value is never null.</summary>
        public string? NonNullAccess { get; }

        /// <summary>True when the value needs `!` because its type arguments differ in nullability.</summary>
        public bool ForgiveTypeArguments { get; }

        /// <summary>The private method <see cref="Value"/> calls; null when it calls none.</summary>
        public PresizedCopy? Presized { get; }

        /// <summary>The private method <see cref="Value"/> calls to convert an enum; null when none.</summary>
        public EnumCopy? EnumCopy { get; }

        /// <summary>The pair of the profile the value maps each item through; null when it maps none.</summary>
        public (INamedTypeSymbol Src, INamedTypeSymbol Dst)? ChildPair { get; }

        /// <summary>True when the value is one expression that fits an object initializer.</summary>
        public bool IsPlainRead { get; }

        public MemberCopy(
            string value,
            string? nonNullAccess = null,
            bool forgiveTypeArguments = false,
            PresizedCopy? presized = null,
            (INamedTypeSymbol Src, INamedTypeSymbol Dst)? childPair = null,
            bool plainRead = false,
            EnumCopy? enumCopy = null)
        {
            Value = value;
            NonNullAccess = nonNullAccess;
            ForgiveTypeArguments = forgiveTypeArguments;
            Presized = presized;
            EnumCopy = enumCopy;
            ChildPair = childPair;
            IsPlainRead = plainRead;
        }
    }
}
