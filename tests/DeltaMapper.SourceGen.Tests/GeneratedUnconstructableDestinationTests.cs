using DeltaMapper.SourceGen.Tests.Helpers;
using FluentAssertions;
using Microsoft.CodeAnalysis;
using Xunit;

namespace DeltaMapper.SourceGen.Tests;

/// <summary>A destination generated code cannot construct gets DM005, not a factory that fails to compile.</summary>
public class GeneratedUnconstructableDestinationTests
{
    private const string Header = """
        using DeltaMapper;

        namespace MyApp
        {
            public class Src { public int Id { get; set; } public string Name { get; set; } = ""; }
        """;

    private static string Profile(string destination) => Header + destination + """

            [GenerateMap(typeof(Src), typeof(Dst))]
            public partial class P { }
        }
        """;

    public static TheoryData<string, string> UnconstructableDestinations => new()
    {
        { "positional record", "public record Dst(int Id, string Name);" },
        { "private parameterless constructor",
          "public class Dst { private Dst() { } public int Id { get; set; } public string Name { get; set; } = \"\"; }" },
        { "private parameterless constructor beside a public one",
          "public class Dst { private Dst() { } public Dst(int id, string name) { Id = id; Name = name; } public int Id { get; } public string Name { get; } }" },
        { "only constructor takes a parameter, with an init member",
          "public class Dst { public Dst(int id) { Id = id; } public int Id { get; set; } public string Name { get; init; } = \"\"; }" },
        { "abstract class with a public parameterless constructor",
          "public abstract class Dst { public Dst() { } public int Id { get; set; } public string Name { get; set; } = \"\"; }" },
        { "abstract class with an implicit constructor",
          "public abstract class Dst { public int Id { get; set; } public string Name { get; set; } = \"\"; }" },
    };

    [Theory]
    [MemberData(nameof(UnconstructableDestinations))]
    public void DestinationWithoutACallableParameterlessConstructor_RaisesDM005_AndEmitsNothingForThePair(string shape, string destination)
    {
        var (result, output) = GeneratorTestHelper.RunGeneratorWithCompilation(Profile(destination));

        var dm005 = result.Diagnostics.Where(d => d.Id == "DM005").ToList();
        dm005.Should().ContainSingle(shape).Which.Severity.Should().Be(DiagnosticSeverity.Error);
        result.Diagnostics.Should().NotContain(d => d.Id == "DM001", shape);
        output.GetDiagnostics().Where(d => d.IsInGeneratedCode()).Should().BeEmpty(shape);
    }

    [Fact]
    public void DM005_NamesTheDestinationAndThePair_AndPointsAtTheAttribute()
    {
        var (result, _) = GeneratorTestHelper.RunGeneratorWithCompilation(Profile("public record Dst(int Id, string Name);"));

        var dm005 = result.Diagnostics.Single(d => d.Id == "DM005");
        dm005.GetMessage().Should().Contain("Dst").And.Contain("Src");
        dm005.Location.SourceTree!.GetText().ToString(dm005.Location.SourceSpan).Should().Contain("GenerateMap");
    }

    [Fact]
    public void ParentPair_WithAMemberOfAnUnconstructableDestination_CompilesAndRaisesDM001ForThatMember()
    {
        const string source = """
            using DeltaMapper;

            namespace MyApp
            {
                public class Inner { public int Id { get; set; } }
                public record InnerDto(int Id);
                public class Outer { public int Number { get; set; } public Inner Inner { get; set; } = new(); }
                public class OuterDto { public int Number { get; set; } public InnerDto? Inner { get; set; } }

                [GenerateMap(typeof(Inner), typeof(InnerDto))]
                [GenerateMap(typeof(Outer), typeof(OuterDto))]
                public partial class P { }
            }
            """;

        var (result, output) = GeneratorTestHelper.RunGeneratorWithCompilation(source);

        output.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error).Should().BeEmpty();
        result.Diagnostics.Where(d => d.Id == "DM001").Should().ContainSingle().Which.GetMessage().Should().Contain("Inner");
        result.Diagnostics.Should().ContainSingle(d => d.Id == "DM005");
    }

    [Fact]
    public void StructDestinationWithInitOnlyMembers_StillGeneratesAndMaps()
    {
        const string source = """
            using DeltaMapper;

            namespace MyApp
            {
                public class Src { public int Id { get; set; } public string Name { get; set; } = ""; }
                public struct Dst { public int Id { get; init; } public string Name { get; init; } }

                [GenerateMap(typeof(Src), typeof(Dst))]
                public partial class P { }

                public static class Probe
                {
                    public static string Run() { var d = P.MapSrcToDst(new Src { Id = 3, Name = "n" }); return d.Id + "|" + d.Name; }
                }
            }
            """;

        GeneratorTestHelper.RunGenerator(source).Diagnostics.Should().NotContain(d => d.Id == "DM005");
        GeneratorTestHelper.CompileAndLoad(source).Call<string>("MyApp.Probe", "Run").Should().Be("3|n");
    }
}
