using DeltaMapper.Planning;
using DeltaMapper.SourceGen.Tests.Helpers;
using FluentAssertions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Xunit;

namespace DeltaMapper.SourceGen.Tests;

/// <summary>The generator's value conversions stay the runtime's: same pairs, no more and no fewer.</summary>
public class ValueConversionTests
{
    private static readonly (SpecialType Special, Type Clr)[] ValueTypes =
    [
        (SpecialType.System_Byte, typeof(byte)),
        (SpecialType.System_SByte, typeof(sbyte)),
        (SpecialType.System_Int16, typeof(short)),
        (SpecialType.System_UInt16, typeof(ushort)),
        (SpecialType.System_Int32, typeof(int)),
        (SpecialType.System_UInt32, typeof(uint)),
        (SpecialType.System_Int64, typeof(long)),
        (SpecialType.System_UInt64, typeof(ulong)),
        (SpecialType.System_Single, typeof(float)),
        (SpecialType.System_Double, typeof(double)),
        (SpecialType.System_Decimal, typeof(decimal)),
        (SpecialType.System_Char, typeof(char)),
        (SpecialType.System_Boolean, typeof(bool)),
    ];

    [Fact]
    public void EveryPrimitivePair_IsAssignableExactlyWhereTheRuntimeMapsIt()
    {
        var compilation = CSharpCompilation.Create("Parity", references: GeneratorTestHelper.References);
        var nullable = compilation.GetSpecialType(SpecialType.System_Nullable_T);

        var disagreements = new List<string>();
        foreach (var (srcSpecial, srcClr) in ValueTypes)
        foreach (var (dstSpecial, dstClr) in ValueTypes)
        foreach (var srcIsNullable in new[] { false, true })
        foreach (var dstIsNullable in new[] { false, true })
        {
            var src = Symbol(compilation, nullable, srcSpecial, srcIsNullable);
            var dst = Symbol(compilation, nullable, dstSpecial, dstIsNullable);
            var srcType = srcIsNullable ? typeof(Nullable<>).MakeGenericType(srcClr) : srcClr;
            var dstType = dstIsNullable ? typeof(Nullable<>).MakeGenericType(dstClr) : dstClr;

            var runtimeMaps = TypeInspection.IsDirectlyAssignable(srcType, dstType)
                || TypeInspection.IsNumericWidening(srcType, dstType)
                || TypeInspection.IsSameValueTypeNullabilityDiff(srcType, dstType);

            if (ValueConversion.IsAssignable(src, dst) != runtimeMaps)
                disagreements.Add($"{srcType.Name} to {dstType.Name}: runtime maps {runtimeMaps}");
        }

        disagreements.Should().BeEmpty();
    }

    [Theory]
    [InlineData(false, false, true)]
    [InlineData(false, true, true)]
    [InlineData(true, true, true)]
    [InlineData(true, false, false)]
    public void SameEnumPairs_AreAssignable_ExceptNullableIntoNonNullable(bool srcIsNullable, bool dstIsNullable, bool expected)
    {
        var compilation = CSharpCompilation.Create("Parity", references: GeneratorTestHelper.References);
        var nullable = compilation.GetSpecialType(SpecialType.System_Nullable_T);
        var enumType = compilation.GetTypeByMetadataName(typeof(DayOfWeek).FullName!)!;
        var src = srcIsNullable ? nullable.Construct(enumType) : enumType;
        var dst = dstIsNullable ? nullable.Construct(enumType) : enumType;

        ValueConversion.IsAssignable(src, dst).Should().Be(expected,
            "the runtime maps a nullable enum into the plain enum but throws on null, so the generator leaves it unmapped");
    }

    private static ITypeSymbol Symbol(Compilation compilation, INamedTypeSymbol nullable, SpecialType special, bool wrap)
    {
        var type = compilation.GetSpecialType(special);
        return wrap ? nullable.Construct(type) : type;
    }
}
