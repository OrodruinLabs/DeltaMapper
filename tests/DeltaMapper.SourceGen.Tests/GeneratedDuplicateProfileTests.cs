using DeltaMapper.SourceGen.Tests.Helpers;
using FluentAssertions;
using Xunit;

namespace DeltaMapper.SourceGen.Tests;

/// <summary>A profile that repeats a pair, or spreads its attributes over partial declarations, still maps.</summary>
public class GeneratedDuplicateProfileTests
{
    private const string SamePairTwiceOnOneDeclaration = """
        using DeltaMapper;

        namespace MyApp
        {
            public class Order { public int Id { get; set; } }
            public class Dto { public int Id { get; set; } }

            [GenerateMap(typeof(Order), typeof(Dto))]
            [GenerateMap(typeof(Order), typeof(Dto))]
            public partial class P { }

            public static class Probe
            {
                public static int Run() => P.MapOrderToDto(new Order { Id = 7 }).Id;
            }
        }
        """;

    private const string SamePairTwiceWithUnmappedMember = """
        using DeltaMapper;

        namespace MyApp
        {
            public class Order { public int Id { get; set; } }
            public class Dto { public int Id { get; set; } public string Extra { get; set; } = ""; }

            [GenerateMap(typeof(Order), typeof(Dto))]
            [GenerateMap(typeof(Order), typeof(Dto))]
            public partial class P { }
        }
        """;

    private const string AttributeOnlyOnLaterPartial = """
        using DeltaMapper;

        namespace MyApp
        {
            public class Order { public int Id { get; set; } }
            public class Dto { public int Id { get; set; } }

            public partial class P { }

            [GenerateMap(typeof(Order), typeof(Dto))]
            public partial class P { }

            public static class Probe
            {
                public static int Run() => P.MapOrderToDto(new Order { Id = 3 }).Id;
            }
        }
        """;

    private const string DistinctPairsOnTwoPartials = """
        using DeltaMapper;

        namespace MyApp
        {
            public class Order { public int Id { get; set; } }
            public class Dto { public int Id { get; set; } }
            public class Line { public int Id { get; set; } }
            public class LineDto { public int Id { get; set; } }

            [GenerateMap(typeof(Order), typeof(Dto))]
            public partial class P { }

            [GenerateMap(typeof(Line), typeof(LineDto))]
            public partial class P { }

            public static class Probe
            {
                public static int ForOrder() => P.MapOrderToDto(new Order { Id = 1 }).Id;
                public static int ForLine() => P.MapLineToLineDto(new Line { Id = 2 }).Id;
            }
        }
        """;

    private const string Models = """
        namespace MyApp
        {
            public class Order { public int Id { get; set; } public string Title { get; set; } = ""; }
            public class Dto { public int Id { get; set; } public string Name { get; set; } = ""; public string Extra { get; set; } = ""; }
            public class Line { public int Id { get; set; } }
            public class LineDto { public int Id { get; set; } }
        }
        """;

    private const string OrderProbe = """
        namespace MyApp
        {
            public static class OrderProbe
            {
                public static int Id() => P.MapOrderToDto(new Order { Id = 1, Title = "t" }).Id;
                public static string Name() => P.MapOrderToDto(new Order { Title = "t" }).Name;
            }
        }
        """;

    private const string LineProbe = """
        namespace MyApp
        {
            public static class LineProbe
            {
                public static int Id() => P.MapLineToLineDto(new Line { Id = 2 }).Id;
            }
        }
        """;

    private const string OrderMapOnPartial = """
        using DeltaMapper;
        namespace MyApp
        {
            [GenerateMap(typeof(Order), typeof(Dto))]
            [IgnoreMember(typeof(Order), typeof(Dto), "Name")]
            [IgnoreMember(typeof(Order), typeof(Dto), "Extra")]
            public partial class P { }
        }
        """;

    private const string OrderMapOnPartialWithoutCompanions = """
        using DeltaMapper;
        namespace MyApp
        {
            [GenerateMap(typeof(Order), typeof(Dto))]
            public partial class P { }
        }
        """;

    private const string CompanionsOnly = """
        using DeltaMapper;
        namespace MyApp
        {
            [MapMember(typeof(Order), typeof(Dto), "Name", "Title")]
            [IgnoreMember(typeof(Order), typeof(Dto), "Extra")]
            public partial class P { }
        }
        """;

    private const string LineMapOnPartial = """
        using DeltaMapper;
        namespace MyApp
        {
            [GenerateMap(typeof(Line), typeof(LineDto))]
            public partial class P { }
        }
        """;

    [Fact]
    public void SamePairDeclaredTwice_MapsAndTheGeneratorDoesNotCrash()
    {
        var (runResult, outputCompilation) = GeneratorTestHelper.RunGeneratorWithCompilation(SamePairTwiceOnOneDeclaration);
        var assembly = GeneratorTestHelper.Load(outputCompilation);

        runResult.Diagnostics.Should().NotContain(d => d.Id == "CS8785");
        assembly.Call<int>("MyApp.Probe", "Run").Should().Be(7);
    }

    [Fact]
    public void SamePairDeclaredTwice_ReportsAnUnmappedMemberOnce()
    {
        GeneratorTestHelper.Dm001Messages(SamePairTwiceWithUnmappedMember).Should().ContainSingle();
    }

    [Fact]
    public void AttributeOnlyOnALaterPartialDeclaration_Maps()
    {
        var assembly = GeneratorTestHelper.CompileAndLoad(AttributeOnlyOnLaterPartial);

        assembly.Call<int>("MyApp.Probe", "Run").Should().Be(3);
    }

    [Fact]
    public void DistinctPairsOnTwoPartialDeclarations_BothMap()
    {
        var (runResult, outputCompilation) = GeneratorTestHelper.RunGeneratorWithCompilation(DistinctPairsOnTwoPartials);
        var assembly = GeneratorTestHelper.Load(outputCompilation);

        runResult.Diagnostics.Should().NotContain(d => d.Id == "CS8785");
        assembly.Call<int>("MyApp.Probe", "ForOrder").Should().Be(1);
        assembly.Call<int>("MyApp.Probe", "ForLine").Should().Be(2);
    }

    [Fact]
    public void DistinctPairsOnPartialsInTwoFiles_BothMap()
    {
        var (runResult, outputCompilation) = GeneratorTestHelper.RunGeneratorWithCompilation(
            [Models, OrderProbe, LineProbe, OrderMapOnPartial, LineMapOnPartial]);
        var assembly = GeneratorTestHelper.Load(outputCompilation);

        runResult.Diagnostics.Should().NotContain(d => d.Id == "CS8785");
        assembly.Call<int>("MyApp.OrderProbe", "Id").Should().Be(1);
        assembly.Call<int>("MyApp.LineProbe", "Id").Should().Be(2);
    }

    [Fact]
    public void SamePairOnPartialsInTwoFiles_MapsOnce()
    {
        var (runResult, outputCompilation) = GeneratorTestHelper.RunGeneratorWithCompilation(
            [Models, OrderProbe, OrderMapOnPartial, OrderMapOnPartialWithoutCompanions]);
        var assembly = GeneratorTestHelper.Load(outputCompilation);

        runResult.Diagnostics.Should().NotContain(d => d.Id == "CS8785");
        assembly.Call<int>("MyApp.OrderProbe", "Id").Should().Be(1);
    }

    [Fact]
    public void CompanionAttributesOnThePartialThatDoesNotEmit_StillApply()
    {
        var (runResult, outputCompilation) = GeneratorTestHelper.RunGeneratorWithCompilation(
            [Models, OrderProbe, OrderMapOnPartialWithoutCompanions, CompanionsOnly]);
        var assembly = GeneratorTestHelper.Load(outputCompilation);

        runResult.Diagnostics.Should().NotContain(d => d.Id == "CS8785" || d.Id == "DM001");
        assembly.Call<string>("MyApp.OrderProbe", "Name").Should().Be("t");
    }

    [Fact]
    public void AttributeOnlyOnTheSecondOfTwoFiles_Maps()
    {
        var assembly = GeneratorTestHelper.CompileAndLoad(
            [Models, LineProbe, "namespace MyApp { public partial class P { } }", LineMapOnPartial]);

        assembly.Call<int>("MyApp.LineProbe", "Id").Should().Be(2);
    }
}
