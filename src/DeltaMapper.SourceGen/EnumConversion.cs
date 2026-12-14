using Microsoft.CodeAnalysis;

namespace DeltaMapper.SourceGen
{
    /// <summary>The one rule that decides how an enum member feeds a member of another enum type.</summary>
    /// <remarks>Mirrors runtime Map: by name, or by number for the [NullSubstitute] rows it keeps numeric.</remarks>
    internal static class EnumConversion
    {
        /// <summary>The conversion of an enum member into another enum type; null when none can be generated.</summary>
        /// <remarks>A constant runtime Map cannot assign leaves the member unmapped, as before.</remarks>
        public static EnumCopy? Plan(
            IPropertySymbol srcProp,
            IPropertySymbol dstProp,
            NullSubstituteConfig? substitute,
            string methodName)
        {
            if (substitute is null)
            {
                var nullSource = ValueConversion.IsNullable(dstProp.Type) ? "null" : null;
                return new EnumCopy(methodName, srcProp, dstProp, byNumber: false, nullSource);
            }

            return SubstituteOf(dstProp, substitute) is { } substituteValue
                ? new EnumCopy(methodName, srcProp, dstProp, KeepsEnumNumber(srcProp, dstProp, substitute), substituteValue)
                : null;
        }

        // What a null source gives: null for a null substitute into a nullable member, else a value of the enum.
        private static string? SubstituteOf(IPropertySymbol dstProp, NullSubstituteConfig substitute)
        {
            if (substitute.Value is null)
                return ValueConversion.IsNullable(dstProp.Type) ? "null" : $"default({DestinationName(dstProp)})";

            return substitute.EnumType is not null || IsNumberRuntimeAssigns(dstProp, substitute)
                ? $"unchecked(({DestinationName(dstProp)})({EmitHelper.FormatConstantLiteral(substitute.Value)}))"
                : null;
        }

        // Runtime assigns the boxed number only to a non-nullable enum of its own underlying type.
        private static bool IsNumberRuntimeAssigns(IPropertySymbol dstProp, NullSubstituteConfig substitute)
        {
            var destinationEnum = (INamedTypeSymbol)ValueConversion.Unwrap(dstProp.Type);
            return !ValueConversion.IsNullable(dstProp.Type)
                && SymbolEqualityComparer.Default.Equals(substitute.ValueType, destinationEnum.EnumUnderlyingType);
        }

        /// <summary>True when the member converts by number, as the runtime's KeepsEnumNumber decides.</summary>
        /// <remarks>By name only for a nullable source and a substitute of the destination enum.</remarks>
        private static bool KeepsEnumNumber(IPropertySymbol srcProp, IPropertySymbol dstProp, NullSubstituteConfig substitute)
            => !ValueConversion.IsNullable(srcProp.Type)
               || substitute.Value is null
               || !SymbolEqualityComparer.Default.Equals(substitute.EnumType, ValueConversion.Unwrap(dstProp.Type))
               || TakesNumberOf(srcProp, dstProp);

        // A non-nullable member of the source's underlying type takes the source's number.
        private static bool TakesNumberOf(IPropertySymbol srcProp, IPropertySymbol dstProp)
        {
            var sourceEnum = (INamedTypeSymbol)ValueConversion.Unwrap(srcProp.Type);
            var destinationEnum = (INamedTypeSymbol)ValueConversion.Unwrap(dstProp.Type);
            return !ValueConversion.IsNullable(dstProp.Type)
                && SymbolEqualityComparer.Default.Equals(sourceEnum.EnumUnderlyingType, destinationEnum.EnumUnderlyingType);
        }

        private static string DestinationName(IPropertySymbol dstProp)
            => ValueConversion.Unwrap(dstProp.Type).ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
    }
}
