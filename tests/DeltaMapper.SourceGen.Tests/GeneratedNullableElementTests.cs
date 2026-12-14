using DeltaMapper.SourceGen.Tests.Helpers;
using FluentAssertions;
using Microsoft.CodeAnalysis;
using Xunit;

namespace DeltaMapper.SourceGen.Tests;

/// <summary>A mapped collection element differs from the registered pair in nullability or in Nullable.</summary>
public class GeneratedNullableElementTests
{
    private const string ElementValues = "string.Join(\",\", d.Items!.Select(i => i.Value))";

    private const string NestedElementValues = "string.Join(\",\", d.Items!.Select(i => string.Join(\"|\", i.Value)))";

    private const string PointValues = "string.Join(\",\", d.Points.Select(p => p is null ? \"null\" : p.Value.X.ToString()))";

    /// <summary>A destination element with a nullable type argument, at any depth, compiles without CS8619.</summary>
    [Theory]
    [InlineData("List<Wrapper<string>>", "\"a\"", "List<WrapperDto<string?>>?", ElementValues, "a")]
    [InlineData("List<Wrapper<string>>", "\"a\"", "WrapperDto<string?>[]?", ElementValues, "a")]
    [InlineData("List<Wrapper<string>>", "\"a\"", "IEnumerable<WrapperDto<string?>>?", ElementValues, "a")]
    [InlineData(
        "List<Wrapper<List<string>>>",
        "new List<string> { \"x\", \"y\" }",
        "List<WrapperDto<List<string?>>>?",
        NestedElementValues,
        "x|y")]
    [InlineData(
        "List<Wrapper<string[]>>",
        "new[] { \"x\", \"y\" }",
        "List<WrapperDto<string?[]>>?",
        NestedElementValues,
        "x|y")]
    public void ElementWithNullableTypeArguments_CompilesWithoutNullableWarningsAndMapsAsMapDoes(
        string srcType,
        string value,
        string dstType,
        string describe,
        string expected)
    {
        var source = Scaffold(
            srcMembers: $"public {srcType} Items {{ get; set; }} = new() {{ new() {{ Value = {value} }} }};",
            dstMembers: $"public {dstType} Items {{ get; set; }} = default!;",
            describe: describe);

        AssertNoNullableWarningsInGeneratedCode(source);
        AssertGeneratedMatchesRuntime(source, expected);
    }

    /// <summary>Regression pin: a non-nullable member with such an element compiled cleanly before the fix.</summary>
    [Fact]
    public void NonNullableMemberWithNullableTypeArguments_StaysWarningFreeAndMapsAsMapDoes()
    {
        var source = Scaffold(
            srcMembers: "public List<Wrapper<string>> Items { get; set; } = new() { new() { Value = \"a\" } };",
            dstMembers: "public List<WrapperDto<string?>> Items { get; set; } = default!;",
            describe: "string.Join(\",\", d.Items.Select(i => i.Value))");

        AssertNoNullableWarningsInGeneratedCode(source);
        AssertGeneratedMatchesRuntime(source, expected: "a");
    }

    /// <summary>A Nullable struct destination element maps each element through the pair, as Map does.</summary>
    [Theory]
    [InlineData("List<Pt>", "new() { new Pt { X = 1 }, new Pt { X = 2 } }", "PtDto?[]", "1,2")]
    [InlineData("List<Pt>", "new() { new Pt { X = 1 }, new Pt { X = 2 } }", "List<PtDto?>", "1,2")]
    [InlineData("List<Pt?>", "new() { new Pt { X = 1 }, null }", "PtDto?[]", "1,null")]
    [InlineData("List<Pt?>", "new() { new Pt { X = 1 }, null }", "List<PtDto?>", "1,null")]
    [InlineData("Pt[]", "new[] { new Pt { X = 3 } }", "IEnumerable<PtDto?>", "3")]
    public void NullableStructDestinationElement_MapsEachElementAsMapDoes(
        string srcType, string initializer, string dstType, string expected)
    {
        var source = Scaffold(
            srcMembers: $"public {srcType} Points {{ get; set; }} = {initializer};",
            dstMembers: $"public {dstType} Points {{ get; set; }} = default!;",
            describe: PointValues);

        var (_, output) = GeneratorTestHelper.RunGeneratorWithCompilation(source);

        output.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error).Should().BeEmpty();
        GeneratorTestHelper.Dm001Messages(source).Should().BeEmpty();
        AssertNoNullableWarningsInGeneratedCode(source);
        AssertGeneratedMatchesRuntime(source, expected);
    }

    /// <summary>A struct element with no pair as declared stays skipped and reported as DM001.</summary>
    [Theory]
    [InlineData("List<Pt?>", "new() { new Pt { X = 1 } }", "List<PtDto>")]
    [InlineData("List<Lone>", "new() { new Lone() }", "List<LoneDto?>")]
    public void StructElementWithoutAPair_SkipsAndReports(string srcType, string initializer, string dstType)
    {
        var source = Scaffold(
            srcMembers: $"public {srcType} Points {{ get; set; }} = {initializer};",
            dstMembers: $"public {dstType} Points {{ get; set; }} = default!;");

        var (_, output) = GeneratorTestHelper.RunGeneratorWithCompilation(source);

        output.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error).Should().BeEmpty();
        GeneratorTestHelper.Dm001Messages(source).Should().ContainSingle(m => m.Contains("Points"));
    }

    private static void AssertGeneratedMatchesRuntime(string source, string expected)
    {
        var assembly = GeneratorTestHelper.CompileAndLoad(source);

        var runtime = assembly.Call<string>("MyApp.Probe", "Runtime");
        runtime.Should().Be(expected);
        assembly.Call<string>("MyApp.Probe", "Generated").Should().Be(runtime);
    }

    private static void AssertNoNullableWarningsInGeneratedCode(string source)
    {
        var (_, output) = GeneratorTestHelper.RunGeneratorWithCompilation(source);

        var warnings = output.GetDiagnostics()
            .Where(d => d.IsInGeneratedCode() && d.Id.StartsWith("CS86", StringComparison.Ordinal))
            .Select(d => d.ToString());

        string.Join("\n", warnings).Should().BeEmpty();
    }

    /// <summary>A Src to Dst map, generated and registered at run time, with a Probe over both.</summary>
    private static string Scaffold(string srcMembers, string dstMembers, string describe = "\"\"")
        => $$"""
            #nullable enable
            using System;
            using System.Collections.Generic;
            using System.Linq;
            using DeltaMapper;

            namespace MyApp
            {
                public class Wrapper<T> { public T Value { get; set; } = default!; }

                public class WrapperDto<T> { public T Value { get; set; } = default!; }

                public struct Pt { public int X { get; set; } }

                public struct PtDto { public int X { get; set; } }

                public struct Lone { public int X { get; set; } }

                public struct LoneDto { public int X { get; set; } }

                public class Src
                {
                    {{srcMembers}}
                }

                public class Dst
                {
                    {{dstMembers}}
                }

                [GenerateMap(typeof(Src), typeof(Dst))]
                [GenerateMap(typeof(Wrapper<string>), typeof(WrapperDto<string>))]
                [GenerateMap(typeof(Wrapper<List<string>>), typeof(WrapperDto<List<string>>))]
                [GenerateMap(typeof(Wrapper<string[]>), typeof(WrapperDto<string[]>))]
                [GenerateMap(typeof(Pt), typeof(PtDto))]
                public partial class P { }

                public class RuntimeProfile : Profile
                {
                    public RuntimeProfile()
                    {
                        CreateMap<Src, Dst>();
                        CreateMap<Wrapper<string>, WrapperDto<string>>();
                        CreateMap<Wrapper<List<string>>, WrapperDto<List<string>>>();
                        CreateMap<Wrapper<string[]>, WrapperDto<string[]>>();
                        CreateMap<Pt, PtDto>();
                    }
                }

                public static class Probe
                {
                    public static string Generated() => Describe(P.MapSrcToDst(new Src()));

                    public static string Runtime() => Describe(MapAtRunTime());

                    private static Dst MapAtRunTime()
                        => MapperConfiguration.Create(c => c.AddProfile<RuntimeProfile>()).CreateMapper().Map<Src, Dst>(new Src());

                    private static string Describe(Dst d) => {{describe}};
                }
            }
            """;
}
