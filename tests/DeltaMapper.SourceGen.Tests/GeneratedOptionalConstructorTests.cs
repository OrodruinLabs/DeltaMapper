using DeltaMapper.SourceGen.Tests.Helpers;
using FluentAssertions;
using Xunit;

namespace DeltaMapper.SourceGen.Tests;

/// <summary>A constructor callable with no arguments builds the destination, as <c>new Dst()</c> does.</summary>
// Runtime Map treats an optional parameter differently; #54 tracks that gap (Runtime Map line, 2026-12-13).
public class GeneratedOptionalConstructorTests
{
    private const string Template = """
        using DeltaMapper;

        namespace MyApp
        {
            public class Src { public int Id { get; set; } }

            DESTINATION

            [GenerateMap(typeof(Src), typeof(Dst))]
            public partial class P { }

            public static class Probe
            {
                public static string Run() { var d = P.MapSrcToDst(new Src { Id = 3 }); return d.Id + "|" + d.Seed; }
            }
        }
        """;

    public static TheoryData<string, string, string> CallableWithoutArguments => new()
    {
        { "optional parameter", "3|7",
          "public class Dst { public Dst(int seed = 7) { Seed = seed; } public int Id { get; set; } public int Seed { get; } }" },
        { "several optional parameters", "3|7",
          "public class Dst { public Dst(int seed = 7, string label = \"x\") { Seed = seed; } public int Id { get; init; } public int Seed { get; } }" },
        { "params array", "3|0",
          "public class Dst { public Dst(params int[] seeds) { Seed = seeds.Length; } public int Id { get; set; } public int Seed { get; } }" },
        { "internal optional parameter constructor in the same assembly", "3|7",
          "public class Dst { internal Dst(int seed = 7) { Seed = seed; } public int Id { get; set; } public int Seed { get; } }" },
        { "optional parameter beside a params array: the normal form wins", "3|1",
          "public class Dst { public Dst(int seed = 1) { Seed = seed; } public Dst(params int[] seeds) { Seed = 2; } public int Id { get; set; } public int Seed { get; } }" },
        { "params array beside a parameterless constructor: the parameterless one wins", "3|1",
          "public class Dst { public Dst() { Seed = 1; } public Dst(params int[] seeds) { Seed = 2; } public int Id { get; set; } public int Seed { get; } }" },
        { "private parameterless constructor beside a public optional one", "3|7",
          "public class Dst { private Dst() { Seed = 1; } public Dst(int seed = 7) { Seed = seed; } public int Id { get; set; } public int Seed { get; } }" },
        { "struct whose only constructor has an optional parameter: new S() is the default value", "3|0",
          "public struct Dst { public Dst(int seed = 7) : this() { Seed = seed; } public int Id { get; set; } public int Seed { get; } }" },
    };

    [Theory]
    [MemberData(nameof(CallableWithoutArguments))]
    public void DestinationWhoseConstructorNeedsNoArguments_GeneratesAndMapsThroughIt(string shape, string expected, string destination)
    {
        var source = Template.Replace("DESTINATION", destination);

        GeneratorTestHelper.RunGenerator(source).Diagnostics.Should().NotContain(d => d.Id == "DM005", shape);
        var assembly = GeneratorTestHelper.CompileAndLoad(source);

        assembly.Call<string>("MyApp.Probe", "Run").Should().Be(expected, shape);
    }

    [Fact]
    public void ProtectedConstructorWithOptionalParameters_OfABaseOfTheProfileClass_StillRaisesDM005()
    {
        const string source = """
            using DeltaMapper;

            namespace MyApp
            {
                public class Src { public int Id { get; set; } }
                public class Dst { protected Dst(int seed = 0) { } public int Id { get; set; } }

                [GenerateMap(typeof(Src), typeof(Dst))]
                public partial class P : Dst { }
            }
            """;

        var (result, output) = GeneratorTestHelper.RunGeneratorWithCompilation(source);

        result.Diagnostics.Where(d => d.Id == "DM005").Should().ContainSingle();
        output.GetDiagnostics().Where(d => d.IsInGeneratedCode()).Should().BeEmpty();
    }

    [Fact]
    public void RequiredMembers_WithAnOptionalParameterConstructorThatSetsThem_StillGenerateAndMap()
    {
        const string source = """
            using System.Diagnostics.CodeAnalysis;
            using DeltaMapper;

            namespace MyApp
            {
                public class Src { public int Id { get; set; } }
                public class Dst
                {
                    [SetsRequiredMembers] public Dst(int seed = 7) { Missing = seed; }
                    public required int Missing { get; set; }
                    public int Id { get; set; }
                }

                [GenerateMap(typeof(Src), typeof(Dst))]
                public partial class P { }

                public static class Probe
                {
                    public static string Run() { var d = P.MapSrcToDst(new Src { Id = 3 }); return d.Id + "|" + d.Missing; }
                }
            }
            """;

        GeneratorTestHelper.RunGenerator(source).Diagnostics.Should().NotContain(d => d.Id == "DM005");
        GeneratorTestHelper.CompileAndLoad(source).Call<string>("MyApp.Probe", "Run").Should().Be("3|7");
    }

    [Fact]
    public void ParameterlessConstructor_BeatsAnOptionalParameterOne_AsInNewDst()
    {
        const string source = """
            using System.Diagnostics.CodeAnalysis;
            using DeltaMapper;

            namespace MyApp
            {
                public class Src { public int Id { get; set; } }
                public class Dst
                {
                    public Dst() { Seed = 1; }
                    [SetsRequiredMembers] public Dst(int seed = 7) { Seed = seed; Missing = seed; }
                    public required int Missing { get; set; }
                    public int Id { get; set; }
                    public int Seed { get; }
                }

                [GenerateMap(typeof(Src), typeof(Dst))]
                public partial class P { }
            }
            """;

        GeneratorTestHelper.RunGenerator(source).Diagnostics.Should().ContainSingle(d => d.Id == "DM005")
            .Which.GetMessage().Should().Contain("Missing");
    }

    [Theory]
    [InlineData("public Dst(int seed = 0) { } public Dst(string label = \"\") { }")]
    [InlineData("public Dst(params int[] seeds) { } public Dst(params string[] labels) { }")]
    public void ConstructorsThatCompeteForNewDst_RaiseDM005AndGenerateNothing(string constructors)
    {
        var source = $$"""
            using DeltaMapper;

            namespace MyApp
            {
                public class Src { public int Id { get; set; } }
                public class Dst { {{constructors}} public int Id { get; set; } }

                [GenerateMap(typeof(Src), typeof(Dst))]
                public partial class P { }
            }
            """;

        var (result, output) = GeneratorTestHelper.RunGeneratorWithCompilation(source);

        result.Diagnostics.Where(d => d.Id == "DM005").Should().ContainSingle()
            .Which.GetMessage().Should().Contain("without arguments").And.Contain("compete");
        output.GetDiagnostics().Where(d => d.IsInGeneratedCode()).Should().BeEmpty();
    }
}
