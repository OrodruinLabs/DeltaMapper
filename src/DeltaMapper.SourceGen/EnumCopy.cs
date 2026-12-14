using Microsoft.CodeAnalysis;

namespace DeltaMapper.SourceGen
{
    /// <summary>What a private method needs to convert one enum member into another enum type.</summary>
    /// <remarks><see cref="EnumConversion"/> decides it; <see cref="EnumCopyMethod"/> lays out the method.</remarks>
    internal sealed class EnumCopy
    {
        /// <summary>The name of the method.</summary>
        public string MethodName { get; }

        /// <summary>The name of the source member the method reads.</summary>
        public string SourceMember { get; }

        /// <summary>The name of the destination member, as the runtime words it in a failure.</summary>
        public string DestinationMember { get; }

        /// <summary>The source member's type, the method's parameter.</summary>
        public ITypeSymbol SourceType { get; }

        /// <summary>The destination member's type, the method's result.</summary>
        public ITypeSymbol DestinationType { get; }

        /// <summary>The enum the source member holds, without Nullable.</summary>
        public INamedTypeSymbol SourceEnum { get; }

        /// <summary>The enum the destination member holds, without Nullable.</summary>
        public INamedTypeSymbol DestinationEnum { get; }

        /// <summary>True when a value converts to the destination enum by its number, not by its name.</summary>
        public bool ByNumber { get; }

        /// <summary>The expression a null source gives; null when a null source throws.</summary>
        public string? NullSourceValue { get; }

        /// <summary>The call a member's value makes to the method.</summary>
        public string Call => $"{MethodName}(src.{SourceMember})";

        public EnumCopy(
            string methodName,
            IPropertySymbol source,
            IPropertySymbol destination,
            bool byNumber,
            string? nullSourceValue)
        {
            MethodName = methodName;
            SourceMember = source.Name;
            DestinationMember = destination.Name;
            SourceType = source.Type;
            DestinationType = destination.Type;
            SourceEnum = (INamedTypeSymbol)ValueConversion.Unwrap(source.Type);
            DestinationEnum = (INamedTypeSymbol)ValueConversion.Unwrap(destination.Type);
            ByNumber = byNumber;
            NullSourceValue = nullSourceValue;
        }
    }
}
