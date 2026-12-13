using DeltaMapper.SourceGen.Tests.Helpers;
using FluentAssertions;
using Microsoft.CodeAnalysis;
using Xunit;

namespace DeltaMapper.SourceGen.Tests;

/// <summary>A [NullSubstitute] constant the member's type cannot hold leaves the member a plain copy.</summary>
public class GeneratedNullSubstituteMismatchedConstantTests
{
    private static string MismatchSource(string sourceType, string destinationType, string constant, string filled) => $$"""
        #nullable enable
        using DeltaMapper;

        namespace MyApp
        {
            public enum Level { None = 0, Low = 1 }
            public enum Small : byte { Zero = 0, One = 1 }
            public enum Wide : uint { Zero = 0, One = 1 }

            public class Item { public {{sourceType}} Value { get; set; } }
            public class ItemDto { public {{destinationType}} Value { get; set; } }

            [GenerateMap(typeof(Item), typeof(ItemDto))]
            [NullSubstitute(typeof(Item), typeof(ItemDto), "Value", {{constant}})]
            public partial class P { }

            public static class Probe
            {
                public static string Filled() => $"{P.MapItemToItemDto(new Item { Value = {{filled}} }).Value}";
                public static string Empty() => $"{P.MapItemToItemDto(new Item()).Value}";
            }
        }
        """;

    public static TheoryData<string, string, string, string, string, string> MismatchedConstants() => new()
    {
        { "string?", "string?", "5", "\"kept\"", "kept", "" },
        { "Level?", "Level?", "\"x\"", "Level.Low", "Low", "" },
        { "string?", "string?", "new[] { 1 }", "\"kept\"", "kept", "" },
        { "Level?", "Level?", "new[] { 1 }", "Level.Low", "Low", "" },
        { "int?", "int", "new[] { 1 }", "7", "7", "0" },
        { "System.Uri?", "System.Uri?", "\"x\"", "new System.Uri(\"http://a/\")", "http://a/", "" },
        { "Small?", "Small?", "300", "Small.One", "One", "" },
        { "Level?", "Level?", "double.NaN", "Level.Low", "Low", "" },
        { "object?", "object?", "typeof(int)", "\"kept\"", "kept", "" },
        { "Wide?", "Wide?", "-1", "Wide.One", "One", "" },
        { "Small?", "Small?", "256", "Small.One", "One", "" },
        { "Level?", "Level?", "double.PositiveInfinity", "Level.Low", "Low", "" },
        { "System.Enum?", "System.Enum?", "1", "Level.Low", "Low", "" },
        { "Wide?", "Wide?", "4294967296L", "Wide.One", "One", "" },
    };

    [Theory]
    [MemberData(nameof(MismatchedConstants))]
    public void AConstantTheMemberCannotHold_GeneratesCodeThatCompilesAndCopiesTheMember(
        string sourceType, string destinationType, string constant, string filled, string copied, string empty)
    {
        var source = MismatchSource(sourceType, destinationType, constant, filled);
        var (runResult, output) = GeneratorTestHelper.RunGeneratorWithCompilation(source);

        runResult.Diagnostics.Should().BeEmpty();
        output.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error).Should().BeEmpty();

        var assembly = GeneratorTestHelper.Load(output);
        assembly.Call<string>("MyApp.Probe", "Filled").Should().Be(copied);
        assembly.Call<string>("MyApp.Probe", "Empty").Should().Be(empty);
    }

    public static TheoryData<string, string, string> FittingConstants() => new()
    {
        { "object?", "5", "5" },
        { "object?", "\"s\"", "s" },
        { "System.IComparable?", "\"s\"", "s" },
        { "System.IComparable?", "5", "5" },
        { "System.IFormattable?", "5", "5" },
        { "System.IComparable<int>?", "5", "5" },
        { "System.Collections.IEnumerable?", "\"s\"", "s" },
        { "System.ValueType?", "5", "5" },
        { "dynamic?", "5", "5" },
        { "Level?", "1.0", "Low" },
        { "Level?", "'\\u0001'", "Low" },
        { "Small?", "1", "One" },
        { "Level?", "1.5", "Low" },
        { "Small?", "255", "255" },
        { "Wide?", "4294967295u", "4294967295" },
        { "System.ICloneable?", "\"s\"", "s" },
    };

    [Theory]
    [MemberData(nameof(FittingConstants))]
    public void AConstantTheMemberHolds_StillSubstitutesAnUnsetMember(string memberType, string constant, string expected)
    {
        var source = MismatchSource(memberType, memberType, constant, "null");
        var (runResult, output) = GeneratorTestHelper.RunGeneratorWithCompilation(source);

        runResult.Diagnostics.Should().BeEmpty();
        output.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error).Should().BeEmpty();

        GeneratorTestHelper.Load(output).Call<string>("MyApp.Probe", "Empty").Should().Be(expected);
    }
}
