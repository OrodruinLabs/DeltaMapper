using DeltaMapper.SourceGen.Tests.Helpers;
using FluentAssertions;
using Microsoft.CodeAnalysis;
using Xunit;

namespace DeltaMapper.SourceGen.Tests;

/// <summary>Whatever the type names, the generated file names and method names are unique.</summary>
public class GeneratedUniqueNameTests
{
    private const string GenericDestinationBesideLookalikeName = """
        using DeltaMapper;

        namespace MyApp
        {
            public class Order { public int Id { get; set; } }
            public class Box<T> { public int Id { get; set; } }
            public class Box_int_ { public int Id { get; set; } }

            [GenerateMap(typeof(Order), typeof(Box<int>))]
            [GenerateMap(typeof(Order), typeof(Box_int_))]
            public partial class P { }

            public static class Probe
            {
                public static int ToGeneric() => P.MapOrderToBox(new Order { Id = 1 }).Id;
                public static int ToLookalike() => P.MapOrderToBox_int_(new Order { Id = 2 }).Id;
            }
        }
        """;

    private const string DestinationsThatDifferOnlyByCase = """
        using DeltaMapper;

        namespace MyApp
        {
            public class Order { public int Id { get; set; } }
            public class Dto { public int Id { get; set; } }
            public class A { public int Id { get; set; } }
            public class a { public int Id { get; set; } }

            [GenerateMap(typeof(Order), typeof(A))]
            [GenerateMap(typeof(Order), typeof(a))]
            [GenerateMap(typeof(Order), typeof(Dto))]
            public partial class P
            {
                public static int PlainFactory() => Create_Order_To_Dto(new Order { Id = 3 }).Id;
            }

            public static class Probe
            {
                public static int ToUpper() => P.MapOrderToA(new Order { Id = 1 }).Id;
                public static int ToLower() => P.MapOrderToa(new Order { Id = 2 }).Id;
                public static int Plain() => P.PlainFactory();
            }
        }
        """;

    private const string EscapedStemEqualsAHostilePlainStem = """
        using DeltaMapper;

        namespace NsA
        {
            public class Dto { public int Id { get; set; } }
            public class NsA_002EDto { public int Id { get; set; } }
        }
        namespace NsB { public class Dto { public int Id { get; set; } } }

        namespace MyApp
        {
            public class Order { public int Id { get; set; } }

            [GenerateMap(typeof(Order), typeof(NsA.Dto))]
            [GenerateMap(typeof(Order), typeof(NsB.Dto))]
            [GenerateMap(typeof(Order), typeof(NsA.NsA_002EDto))]
            public partial class P { }

            public static class Probe
            {
                private static IMapper Mapper() => Support.MapperFactory.Create();

                public static int ToA() => Mapper().Map<Order, NsA.Dto>(new Order { Id = 1 }).Id;
                public static int ToB() => Mapper().Map<Order, NsB.Dto>(new Order { Id = 2 }).Id;
                public static int ToHostile() => Mapper().Map<Order, NsA.NsA_002EDto>(new Order { Id = 3 }).Id;
                public static int ToHostileDirect() => P.MapOrderToNsA_002EDto(new Order { Id = 4 }).Id;
            }
        }
        """;

    private const string OrdinaryPairsBesideCollidingOnes = """
        using DeltaMapper;

        namespace MyApp
        {
            public class Order { public int Id { get; set; } }
            public class Dto { public int Id { get; set; } }
            public class My_Dto { public int Id { get; set; } }
            public class A { public int Id { get; set; } }
            public class a { public int Id { get; set; } }

            [GenerateMap(typeof(Order), typeof(Dto))]
            [GenerateMap(typeof(Order), typeof(My_Dto))]
            [GenerateMap(typeof(Order), typeof(A))]
            [GenerateMap(typeof(Order), typeof(a))]
            public partial class P { }
        }
        """;

    private const string CaseOrderedAThenLowerA = """
        using DeltaMapper;

        namespace MyApp
        {
            public class Order { public int Id { get; set; } }
            public class A { public int Id { get; set; } }
            public class a { public int Id { get; set; } }

            [GenerateMap(typeof(Order), typeof(A))]
            [GenerateMap(typeof(Order), typeof(a))]
            public partial class P { }
        }
        """;

    private const string CaseOrderedLowerAThenA = """
        using DeltaMapper;

        namespace MyApp
        {
            public class Order { public int Id { get; set; } }
            public class A { public int Id { get; set; } }
            public class a { public int Id { get; set; } }

            [GenerateMap(typeof(Order), typeof(a))]
            [GenerateMap(typeof(Order), typeof(A))]
            public partial class P { }
        }
        """;

    private const string HintStemsBesideAStemAlreadyNumbered = """
        using DeltaMapper;

        namespace MyApp
        {
            public class Order { public int Id { get; set; } }
            public class Box<T> { public int Id { get; set; } }
            public class Box_int_ { public int Id { get; set; } }
            public class Box_int__1 { public int Id { get; set; } }

            [GenerateMap(typeof(Order), typeof(Box<int>))]
            [GenerateMap(typeof(Order), typeof(Box_int_))]
            [GenerateMap(typeof(Order), typeof(Box_int__1))]
            public partial class P { }
        }
        """;

    private const string MethodStemsBesideAStemAlreadyNumbered = """
        using DeltaMapper;

        namespace NsA
        {
            public class Dto { public int Id { get; set; } }
            public class NsA_002EDto { public int Id { get; set; } }
            public class NsA_002EDto_1 { public int Id { get; set; } }
        }
        namespace NsB { public class Dto { public int Id { get; set; } } }

        namespace MyApp
        {
            public class Order { public int Id { get; set; } }

            [GenerateMap(typeof(Order), typeof(NsA.Dto))]
            [GenerateMap(typeof(Order), typeof(NsB.Dto))]
            [GenerateMap(typeof(Order), typeof(NsA.NsA_002EDto))]
            [GenerateMap(typeof(Order), typeof(NsA.NsA_002EDto_1))]
            public partial class P { }

            public static class Probe
            {
                private static IMapper Mapper() => Support.MapperFactory.Create();

                public static int ToNumbered() => Mapper().Map<Order, NsA.NsA_002EDto_1>(new Order { Id = 5 }).Id;
                public static int ToHostile() => Mapper().Map<Order, NsA.NsA_002EDto>(new Order { Id = 6 }).Id;
            }
        }
        """;

    private const string ProfilesThatDifferOnlyByCase = """
        using DeltaMapper;

        namespace MyApp
        {
            public class Order { public int Id { get; set; } }
            public class Dto { public int Id { get; set; } }

            [GenerateMap(typeof(Order), typeof(Dto))]
            public partial class P { }

            [GenerateMap(typeof(Order), typeof(Dto))]
            public partial class p { }
        }
        """;

    private const string ProfilesThatDifferOnlyByCaseWithProbes = """
        using DeltaMapper;

        namespace MyApp
        {
            public class Order { public int Id { get; set; } }
            public class Dto { public int Id { get; set; } }
            public class Other { public int Id { get; set; } }

            [GenerateMap(typeof(Order), typeof(Dto))]
            public partial class P { }

            [GenerateMap(typeof(Order), typeof(Other))]
            public partial class p { }

            public static class Probe
            {
                public static int Upper() => P.MapOrderToDto(new Order { Id = 1 }).Id;
                public static int Lower() => p.MapOrderToOther(new Order { Id = 2 }).Id;
            }
        }
        """;

    [Fact]
    public void DestinationsWhoseIdentitiesDifferOnlyByAngleBracketsAndUnderscores_BothMap()
    {
        var assembly = GeneratorTestHelper.CompileAndLoad(GenericDestinationBesideLookalikeName);

        assembly.Call<int>("MyApp.Probe", "ToGeneric").Should().Be(1);
        assembly.Call<int>("MyApp.Probe", "ToLookalike").Should().Be(2);
    }

    [Fact]
    public void DestinationsWhoseNamesDifferOnlyByCase_BothMapAndAPlainPairKeepsItsMethodNames()
    {
        var assembly = GeneratorTestHelper.CompileAndLoad(DestinationsThatDifferOnlyByCase);

        assembly.Call<int>("MyApp.Probe", "ToUpper").Should().Be(1);
        assembly.Call<int>("MyApp.Probe", "ToLower").Should().Be(2);
        assembly.Call<int>("MyApp.Probe", "Plain").Should().Be(3);
    }

    [Fact]
    public void EscapedStemOfACollidingPair_DoesNotClashWithTheStemOfATypeNamedLikeIt()
    {
        var assembly = GeneratorTestHelper.CompileAndLoad(
            EscapedStemEqualsAHostilePlainStem + GeneratedNameCollisionTests.MapperSupport);

        assembly.Call<int>("MyApp.Probe", "ToA").Should().Be(1);
        assembly.Call<int>("MyApp.Probe", "ToB").Should().Be(2);
        assembly.Call<int>("MyApp.Probe", "ToHostile").Should().Be(3);
        assembly.Call<int>("MyApp.Probe", "ToHostileDirect").Should().Be(4);
    }

    [Fact]
    public void FileNames_KeepOrdinaryPairsAndNumberEachNameSharedIgnoringCase()
    {
        var hintNames = GeneratedHintNames(OrdinaryPairsBesideCollidingOnes);

        hintNames.Should().BeEquivalentTo(
        [
            "MyApp.P-MyApp.Order-MyApp.Dto.g.cs",
            "MyApp.P-MyApp.Order-MyApp.Dto-Factory.g.cs",
            "MyApp.P-MyApp.Order-MyApp.My_Dto.g.cs",
            "MyApp.P-MyApp.Order-MyApp.My_Dto-Factory.g.cs",
            "MyApp.P-MyApp.Order-MyApp.A_1.g.cs",
            "MyApp.P-MyApp.Order-MyApp.A_1-Factory.g.cs",
            "MyApp.P-MyApp.Order-MyApp.a_2.g.cs",
            "MyApp.P-MyApp.Order-MyApp.a_2-Factory.g.cs",
            "MyApp.P-ModuleInit.g.cs",
        ]);
    }

    [Theory]
    [InlineData(CaseOrderedAThenLowerA)]
    [InlineData(CaseOrderedLowerAThenA)]
    public void Numbers_DoNotDependOnTheOrderOfTheAttributes(string source)
    {
        var generated = GeneratorTestHelper.RunGenerator(source).Results.Single().GeneratedSources;

        SourceNamed(generated, "MyApp.P-MyApp.Order-MyApp.A_1.g.cs").Should().Contain("MyApp.A dst");
        SourceNamed(generated, "MyApp.P-MyApp.Order-MyApp.a_2.g.cs").Should().Contain("MyApp.a dst");
    }

    [Fact]
    public void FileNameNumbers_SkipANameAnotherTypeAlreadyHas()
    {
        var hintNames = GeneratedHintNames(HintStemsBesideAStemAlreadyNumbered);

        hintNames.Should().Contain(
        [
            "MyApp.P-MyApp.Order-MyApp.Box_int__1.g.cs",
            "MyApp.P-MyApp.Order-MyApp.Box_int__2.g.cs",
            "MyApp.P-MyApp.Order-MyApp.Box_int__3.g.cs",
        ]);
    }

    [Fact]
    public void MethodNameNumbers_SkipANameAnotherTypeAlreadyHas()
    {
        var assembly = GeneratorTestHelper.CompileAndLoad(
            MethodStemsBesideAStemAlreadyNumbered + GeneratedNameCollisionTests.MapperSupport);

        assembly.Call<int>("MyApp.Probe", "ToNumbered").Should().Be(5);
        assembly.Call<int>("MyApp.Probe", "ToHostile").Should().Be(6);
    }

    [Fact]
    public void ProfilesWhoseNamesDifferOnlyByCase_GenerateFilesWithUniqueNames()
    {
        var hintNames = GeneratedHintNames(ProfilesThatDifferOnlyByCase);

        hintNames.Should().BeEquivalentTo(
        [
            "MyApp.P-MyApp.Order-MyApp.Dto_1.g.cs",
            "MyApp.P-MyApp.Order-MyApp.Dto_1-Factory.g.cs",
            "MyApp.p-MyApp.Order-MyApp.Dto_2.g.cs",
            "MyApp.p-MyApp.Order-MyApp.Dto_2-Factory.g.cs",
            "MyApp.P-ModuleInit_1.g.cs",
            "MyApp.p-ModuleInit_2.g.cs",
        ]);
    }

    [Fact]
    public void ProfilesWhoseNamesDifferOnlyByCase_BothMap()
    {
        var assembly = GeneratorTestHelper.CompileAndLoad(ProfilesThatDifferOnlyByCaseWithProbes);

        assembly.Call<int>("MyApp.Probe", "Upper").Should().Be(1);
        assembly.Call<int>("MyApp.Probe", "Lower").Should().Be(2);
    }

    private static List<string> GeneratedHintNames(string source)
        => GeneratorTestHelper.RunGenerator(source).Results.Single().GeneratedSources
            .Select(generated => generated.HintName)
            .Where(hintName => hintName.StartsWith("MyApp.", StringComparison.Ordinal))
            .ToList();

    private static string SourceNamed(IEnumerable<GeneratedSourceResult> generated, string hintName)
        => generated.Single(source => source.HintName == hintName).SourceText.ToString();
}
