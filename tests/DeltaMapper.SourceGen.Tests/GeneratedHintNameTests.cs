using DeltaMapper.SourceGen.Tests.Helpers;
using FluentAssertions;
using Xunit;

namespace DeltaMapper.SourceGen.Tests;

/// <summary>Types that share simple names still get one generated file each, and every map works.</summary>
public class GeneratedHintNameTests
{
    private const string SameNameInTwoNamespaces = """
        using DeltaMapper;

        namespace NsA
        {
            public class Order { public int Id { get; set; } }
            public class Dto { public int Id { get; set; } }
        }

        namespace NsB
        {
            public class Order { public int Id { get; set; } }
            public class Dto { public int Id { get; set; } }
        }

        namespace MyApp
        {
            [GenerateMap(typeof(NsA.Order), typeof(NsA.Dto))]
            [GenerateMap(typeof(NsB.Order), typeof(NsB.Dto))]
            public partial class P { }

            public static class Probe
            {
                public static int A() => P.MapOrderToDto(new NsA.Order { Id = 1 }).Id;
                public static int B() => P.MapOrderToDto(new NsB.Order { Id = 2 }).Id;
            }
        }
        """;

    private const string SameNameInTwoConstructedGenerics = """
        using DeltaMapper;

        namespace MyApp
        {
            public class A { }
            public class B { }

            public class Outer<T>
            {
                public class In { public int Id { get; set; } }
                public class Out { public int Id { get; set; } }
            }

            [GenerateMap(typeof(Outer<A>.In), typeof(Outer<A>.Out))]
            [GenerateMap(typeof(Outer<B>.In), typeof(Outer<B>.Out))]
            public partial class P { }

            public static class Probe
            {
                public static int ForA() => P.MapInToOut(new Outer<A>.In { Id = 1 }).Id;
                public static int ForB() => P.MapInToOut(new Outer<B>.In { Id = 2 }).Id;
            }
        }
        """;

    private const string SameProfileNameInTwoNamespaces = """
        using DeltaMapper;

        namespace One
        {
            public class Src { public int Id { get; set; } }
            public class Dst { public int Id { get; set; } }

            [GenerateMap(typeof(Src), typeof(Dst))]
            public partial class P { }
        }

        namespace Two
        {
            public class Src { public int Id { get; set; } }
            public class Dst { public int Id { get; set; } }

            [GenerateMap(typeof(Src), typeof(Dst))]
            public partial class P { }
        }

        namespace MyApp
        {
            public static class Probe
            {
                public static int FromOne() => One.P.MapSrcToDst(new One.Src { Id = 1 }).Id;
                public static int FromTwo() => Two.P.MapSrcToDst(new Two.Src { Id = 2 }).Id;
            }
        }
        """;

    private const string DestinationNestedInAnotherDestination = """
        using DeltaMapper;

        namespace MyApp
        {
            public class A { public int Id { get; set; } }

            public class B
            {
                public int Id { get; set; }

                public class Factory { public int Id { get; set; } }
            }

            [GenerateMap(typeof(A), typeof(B))]
            [GenerateMap(typeof(A), typeof(B.Factory))]
            public partial class P { }

            public static class Probe
            {
                public static int ToB() => P.MapAToB(new A { Id = 1 }).Id;
                public static int ToNestedFactory() => P.MapAToFactory(new A { Id = 2 }).Id;
            }
        }
        """;

    [Fact]
    public void PairsWhoseTypesShareNamesInDifferentNamespaces_BothMap()
    {
        var assembly = GeneratorTestHelper.CompileAndLoad(SameNameInTwoNamespaces);

        assembly.Call<int>("MyApp.Probe", "A").Should().Be(1);
        assembly.Call<int>("MyApp.Probe", "B").Should().Be(2);
    }

    [Fact]
    public void PairsWhoseTypesAreNestedInDifferentConstructionsOfOneGeneric_BothMap()
    {
        var assembly = GeneratorTestHelper.CompileAndLoad(SameNameInTwoConstructedGenerics);

        assembly.Call<int>("MyApp.Probe", "ForA").Should().Be(1);
        assembly.Call<int>("MyApp.Probe", "ForB").Should().Be(2);
    }

    [Fact]
    public void ProfileClassesWithOneNameInDifferentNamespaces_BothMap()
    {
        var assembly = GeneratorTestHelper.CompileAndLoad(SameProfileNameInTwoNamespaces);

        assembly.Call<int>("MyApp.Probe", "FromOne").Should().Be(1);
        assembly.Call<int>("MyApp.Probe", "FromTwo").Should().Be(2);
    }

    [Fact]
    public void PairWhoseDestinationIsNestedInAnotherDestination_BothMap()
    {
        var assembly = GeneratorTestHelper.CompileAndLoad(DestinationNestedInAnotherDestination);

        assembly.Call<int>("MyApp.Probe", "ToB").Should().Be(1);
        assembly.Call<int>("MyApp.Probe", "ToNestedFactory").Should().Be(2);
    }
}
