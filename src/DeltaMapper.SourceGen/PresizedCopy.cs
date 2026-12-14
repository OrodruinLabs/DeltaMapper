using Microsoft.CodeAnalysis;

namespace DeltaMapper.SourceGen
{
    /// <summary>What a pair's private copy method needs to know: the members, the element and the two shapes.</summary>
    /// <remarks>The assignment rule decides it; the emitter lays out the method and the call.</remarks>
    internal sealed class PresizedCopy
    {
        /// <summary>The name of the loop variable that holds the source element.</summary>
        public const string ElementLocal = "_element";

        /// <summary>The name of the method.</summary>
        public string MethodName { get; }

        /// <summary>The pair's source type, the method's parameter.</summary>
        public INamedTypeSymbol SourceType { get; }

        /// <summary>The name of the source member that holds the collection.</summary>
        public string SourceMember { get; }

        /// <summary>Whether the source member is a List or an array.</summary>
        public CollectionShape SourceShape { get; }

        /// <summary>The destination member's type, the method's result.</summary>
        public ITypeSymbol DestinationType { get; }

        /// <summary>The element type of the destination collection.</summary>
        public ITypeSymbol DestinationElement { get; }

        /// <summary>Whether the destination member is a List or an array.</summary>
        public CollectionShape DestinationShape { get; }

        /// <summary>The expression that maps <see cref="ElementLocal"/> to a destination element.</summary>
        public string Element { get; }

        /// <summary>The call a member's value makes to the method.</summary>
        public string Call => $"{MethodName}(src)";

        public PresizedCopy(
            string methodName,
            INamedTypeSymbol sourceType,
            string sourceMember,
            ITypeSymbol destinationType,
            ITypeSymbol destinationElement,
            string element,
            CollectionShape sourceShape,
            CollectionShape destinationShape)
        {
            MethodName = methodName;
            SourceType = sourceType;
            SourceMember = sourceMember;
            DestinationType = destinationType;
            DestinationElement = destinationElement;
            Element = element;
            SourceShape = sourceShape;
            DestinationShape = destinationShape;
        }
    }

    /// <summary>The two collection types a copy is presized for.</summary>
    internal enum CollectionShape
    {
        List,
        Array,
    }
}
