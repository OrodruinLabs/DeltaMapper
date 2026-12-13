using DeltaMapper.SourceGen.Tests.Helpers;
using FluentAssertions;
using Xunit;

namespace DeltaMapper.SourceGen.Tests;

/// <summary>DM001 and the emitted map decide the same source member for a name that exists in two cases.</summary>
public class GeneratedMemberMatchTests
{
    private const string Source = """
        using DeltaMapper;

        namespace MyApp
        {
            public class Marker { }

            public class Reading
            {
                public Marker Tag { get; set; } = new();
                public int tag { get; set; }
            }

            public class ReadingDto
            {
                public int tag { get; set; }
            }

            [GenerateMap(typeof(Reading), typeof(ReadingDto))]
            public partial class P { }
        }
        """;

    [Fact]
    public void ADestinationMemberTheMapSkips_IsReportedByDM001()
    {
        var result = GeneratorTestHelper.RunGenerator(Source);
        var emitted = string.Concat(result.GeneratedTrees.Select(t => t.GetText().ToString()));

        emitted.Should().NotContain("tag = src.", "the first source member named tag in any case is Tag, a Marker");
        GeneratorTestHelper.Dm001Messages(Source).Should().ContainSingle(m => m.Contains("'tag'"));
    }

    [Fact]
    public void ADestinationMemberTheMapSkips_StaysUnsetWhenMapped()
    {
        var assembly = GeneratorTestHelper.CompileAndLoad(Source);

        var reading = assembly.New("MyApp.Reading");
        reading.tag = 7;

        ((int)assembly.Map("MyApp.P", "MapReadingToReadingDto", (object)reading).tag).Should().Be(0);
    }

    private static string DuplicateMapMemberSource(string firstSourceMember, string secondSourceMember) => $$"""
        using DeltaMapper;

        namespace MyApp
        {
            public class Order { public int X { get; set; } }

            public class OrderDto { public int A { get; set; } }

            [GenerateMap(typeof(Order), typeof(OrderDto))]
            [MapMember(typeof(Order), typeof(OrderDto), "A", "{{firstSourceMember}}")]
            [MapMember(typeof(Order), typeof(OrderDto), "A", "{{secondSourceMember}}")]
            public partial class P { }
        }
        """;

    private static IReadOnlyList<string> ReportedIds(string source)
        => GeneratorTestHelper.RunGenerator(source).Diagnostics.Select(d => d.Id).Order().ToList();

    [Fact]
    public void AFirstMapMemberNamingAMissingSource_LeavesTheDestinationMemberUnmappedAndIsReported()
    {
        var source = DuplicateMapMemberSource("Nope", "X");
        var emitted = string.Concat(GeneratorTestHelper.RunGenerator(source).GeneratedTrees.Select(t => t.GetText().ToString()));

        emitted.Should().NotContain("A = src.");
        ReportedIds(source).Should().Equal("DM001", "DM003");
    }

    [Fact]
    public void AFirstMapMemberNamingAnExistingSource_MapsTheMemberAndOnlyTheLaterTypoIsReported()
    {
        var source = DuplicateMapMemberSource("X", "Nope");

        ReportedIds(source).Should().Equal("DM003");
    }

    [Fact]
    public void AMapMemberNamingAMissingSource_IsReportedEvenWhenASameNamedCompatibleSourceExists()
    {
        const string source = """
            using DeltaMapper;

            namespace MyApp
            {
                public class Order { public int X { get; set; } public int A { get; set; } }

                public class OrderDto { public int A { get; set; } }

                [GenerateMap(typeof(Order), typeof(OrderDto))]
                [MapMember(typeof(Order), typeof(OrderDto), "A", "Nope")]
                [MapMember(typeof(Order), typeof(OrderDto), "A", "X")]
                public partial class P { }
            }
            """;
        var emitted = string.Concat(GeneratorTestHelper.RunGenerator(source).GeneratedTrees.Select(t => t.GetText().ToString()));

        emitted.Should().NotContain("A = src.", "the first [MapMember] names a source member that does not exist");
        ReportedIds(source).Should().Equal("DM001", "DM003");
    }
}
