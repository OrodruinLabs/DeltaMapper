using DeltaMapper.SourceGen.Tests.Helpers;
using FluentAssertions;
using Microsoft.CodeAnalysis;
using Xunit;

namespace DeltaMapper.SourceGen.Tests;

/// <summary>A params parameter no source member feeds gets an empty collection, generated and runtime alike.</summary>
public class GeneratedParamsCollectionConstructorTests
{
    private const string Template = """
        using System.Collections.Generic;
        using System.Linq;
        using DeltaMapper;

        namespace MyApp
        {
            public class Src { public int Id { get; set; } }

            DESTINATION

            [GenerateMap(typeof(Src), typeof(Dst))]
            public partial class P { }

            public class RuntimeProfile : Profile
            {
                public RuntimeProfile() => CreateMap<Src, Dst>();
            }

            public static class Probe
            {
                private static readonly IMapper Mapper = MapperConfiguration.Create(c => c.AddProfile<RuntimeProfile>()).CreateMapper();

                public static string Runtime() => Describe(Mapper.Map<Src, Dst>(new Src { Id = 3 }));

                GENERATED_PROBE

                private static string Describe(Dst d) => d.Id + "|" + d.Values.Count();
            }
        }
        """;

    private const string GeneratedProbe = "public static string Generated() => Describe(P.MapSrcToDst(new Src { Id = 3 }));";

    private static string BuildSource(string destination, bool withGeneratedProbe)
        => Template.Replace("DESTINATION", destination).Replace("GENERATED_PROBE", withGeneratedProbe ? GeneratedProbe : "");

    public static TheoryData<string, string> Destinations => new()
    {
        // The net8.0 leg runs only this row; it adds the runtime comparison to GeneratedOptionalConstructorTests.
        { "params array", "public class Dst { public Dst(params int[] values) { Values = values; } public int Id { get; set; } public int[] Values { get; } }" },
#if NET9_0_OR_GREATER
        // A params collection is C# 13; the net8.0 leg runs Roslyn 4.8, whose compiler rejects the destination.
        { "params list", "public class Dst { public Dst(params List<int> values) { Values = values; } public int Id { get; set; } public List<int> Values { get; } }" },
        { "params enumerable", "public class Dst { public Dst(params IEnumerable<int> values) { Values = values; } public int Id { get; set; } public IEnumerable<int> Values { get; } }" },
#endif
    };

    [Theory]
    [MemberData(nameof(Destinations))]
    public void ParamsParameterNoSourceFeeds_GeneratedAndRuntimeMapsBuildItWithNoElements(string shape, string destination)
    {
        var assembly = GeneratorTestHelper.CompileAndLoad(BuildSource(destination, withGeneratedProbe: true));

        assembly.Call<string>("MyApp.Probe", "Generated").Should().Be("3|0", shape);
        assembly.Call<string>("MyApp.Probe", "Runtime").Should().Be("3|0", shape);
    }

#if NET9_0_OR_GREATER
    // Map feeds the constructor's id; the generator passes no constructor arguments, so DM005 refuses the pair.
    [Fact]
    public void ConstructorWithARequiredParameterBesideParamsCollection_RaisesDM005AndGeneratesNothing_WhileMapStillBuildsIt()
    {
        var source = BuildSource(
            "public class Dst { public Dst(int id, params List<int> values) { Id = id; Values = values; } public int Id { get; } public List<int> Values { get; } }",
            withGeneratedProbe: false);

        var (result, output) = GeneratorTestHelper.RunGeneratorWithCompilation(source);

        result.Diagnostics.Should().ContainSingle(d => d.Id == "DM005").Which.Severity.Should().Be(DiagnosticSeverity.Error);
        result.GeneratedTrees.Select(t => t.GetText().ToString()).Should().NotContain(text => text.Contains("MapSrcToDst"));
        output.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error).Should().BeEmpty();
        GeneratorTestHelper.Load(output).Call<string>("MyApp.Probe", "Runtime").Should().Be("3|0");
    }
#endif
}
