using System.Globalization;
using FluentAssertions;
using Xunit;

namespace DeltaMapper.SourceGen.Tests;

/// <summary>An emitted numeric constant is plain ASCII whatever culture the compiler runs under.</summary>
public class ConstantLiteralCultureTests
{
    [Theory]
    [InlineData(-5, "-5")]
    [InlineData(-5L, "-5L")]
    [InlineData((short)-5, "-5")]
    public void ANegativeIntegerConstant_UsesAnAsciiMinusUnderACultureWithAnotherMinus(object value, string expected)
    {
        var previous = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = CultureWithUnicodeMinus();
        try
        {
            EmitHelper.FormatConstantLiteral(value).Should().Be(expected);
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
        }
    }

    private static CultureInfo CultureWithUnicodeMinus()
    {
        var culture = (CultureInfo)CultureInfo.InvariantCulture.Clone();
        culture.NumberFormat.NegativeSign = "\u2212";
        return culture;
    }
}
