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
        { "private parameterless constructor of a struct",
          "public struct Dst { private Dst() { } public int Id { get; set; } public string Name { get; set; } }" },
    };

    public static TheoryData<string, string, string> RequiredMembersTheGeneratedCodeCannotSet => new()
    {
        { "required field", "Id",
          "public class Dst { public required int Id; public string Name { get; set; } = \"\"; }" },
        { "required property without a source member", "Missing",
          "public class Dst { public required int Missing { get; set; } public int Id { get; set; } public string Name { get; set; } = \"\"; }" },
        { "required init-only property without a source member", "Missing",
          "public class Dst { public required int Missing { get; init; } public int Id { get; set; } public string Name { get; set; } = \"\"; }" },
        { "required property of a type no source member converts to", "Name",
          "public class Dst { public int Id { get; set; } public required int Name { get; set; } }" },
        { "required property inherited from a base class without a source member", "Missing",
          "public class DstBase { public required int Missing { get; set; } } public class Dst : DstBase { public int Id { get; set; } public string Name { get; set; } = \"\"; }" },
        { "required property of a struct without a source member", "Missing",
          "public struct Dst { public required int Missing { get; set; } public int Id { get; set; } public string Name { get; set; } }" },
    };

    public static TheoryData<string, string> RequiredMembersTheGeneratedCodeSets => new()
    {
        { "required property",
          "public class Dst { public required int Id { get; set; } public string Name { get; set; } = \"\"; }" },
        { "required init-only property",
          "public class Dst { public required int Id { get; init; } public string Name { get; set; } = \"\"; }" },
        { "every member required",
          "public class Dst { public required int Id { get; init; } public required string Name { get; set; } }" },
        { "required property inherited from a base class",
          "public class DstBase { public required int Id { get; set; } } public class Dst : DstBase { public string Name { get; set; } = \"\"; }" },
        { "required property of a struct",
          "public struct Dst { public required int Id { get; set; } public string Name { get; set; } }" },
    };

    public static TheoryData<string, string> RequiredMembersOnTheTwoStepPath => new()
    {
        { "required settable list", "public class Dst { public required int Id { get; set; } public required List<int> Tags { get; set; } }" },
        { "required init-only list", "public class Dst { public required int Id { get; init; } public required List<int> Tags { get; init; } }" },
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

    [Theory]
    [MemberData(nameof(RequiredMembersTheGeneratedCodeCannotSet))]
    public void DestinationWithARequiredMemberTheGeneratedCodeCannotSet_RaisesDM005NamingIt_AndEmitsNothingForThePair(
        string shape, string unsetMember, string destination)
    {
        var (result, output) = GeneratorTestHelper.RunGeneratorWithCompilation(Profile(destination));

        var dm005 = result.Diagnostics.Where(d => d.Id == "DM005").ToList();
        dm005.Should().ContainSingle(shape).Which.GetMessage().Should().Contain(unsetMember);
        output.GetDiagnostics().Where(d => d.IsInGeneratedCode()).Should().BeEmpty(shape);
    }

    [Theory]
    [MemberData(nameof(RequiredMembersTheGeneratedCodeSets))]
    public void RequiredMembersTheGeneratedCodeSets_StillGenerateAndMap(string shape, string destination)
    {
        const string probe = """

            namespace MyApp
            {
                public static class Probe
                {
                    public static string Run() { var d = P.MapSrcToDst(new Src { Id = 3, Name = "n" }); return d.Id + "|" + d.Name; }
                }
            }
            """;

        var source = Profile(destination) + probe;

        GeneratorTestHelper.RunGenerator(source).Diagnostics.Should().NotContain(d => d.Id == "DM005", shape);
        GeneratorTestHelper.CompileAndLoad(source).Call<string>("MyApp.Probe", "Run").Should().Be("3|n", shape);
    }

    [Theory]
    [MemberData(nameof(RequiredMembersOnTheTwoStepPath))]
    public void RequiredMembers_OfAPairThatNeedsControlFlow_AreSetInTheInitializer(string shape, string destination)
    {
        const string template = """
            using System.Collections.Generic;
            using DeltaMapper;

            namespace MyApp
            {
                public class Src { public int Id { get; set; } public List<int> Tags { get; set; } = new(); }
                DESTINATION

                [GenerateMap(typeof(Src), typeof(Dst))]
                public partial class P { }

                public static class Probe
                {
                    public static string Run() { var d = P.MapSrcToDst(new Src { Id = 3, Tags = { 1, 2 } }); return d.Id + "|" + string.Join(",", d.Tags); }
                }
            }
            """;
        var source = template.Replace("DESTINATION", destination);

        GeneratorTestHelper.RunGenerator(source).Diagnostics.Should().NotContain(d => d.Id == "DM005", shape);
        GeneratorTestHelper.CompileAndLoad(source).Call<string>("MyApp.Probe", "Run").Should().Be("3|1,2", shape);
    }

    [Fact]
    public void ProtectedParameterlessConstructor_OfABaseOfTheProfileClass_RaisesDM005_AndEmitsNothingForThePair()
    {
        const string source = """
            using DeltaMapper;

            namespace MyApp
            {
                public class Src { public int Id { get; set; } }
                public class Dst { protected Dst() { } public int Id { get; set; } }

                [GenerateMap(typeof(Src), typeof(Dst))]
                public partial class P : Dst { }
            }
            """;

        var (result, output) = GeneratorTestHelper.RunGeneratorWithCompilation(source);

        result.Diagnostics.Where(d => d.Id == "DM005").Should().ContainSingle();
        output.GetDiagnostics().Where(d => d.IsInGeneratedCode()).Should().BeEmpty();
    }

    [Fact]
    public void ProtectedInternalParameterlessConstructor_InTheSameAssembly_StillGeneratesAndMaps()
    {
        const string source = """
            using DeltaMapper;

            namespace MyApp
            {
                public class Src { public int Id { get; set; } }
                public class Dst { protected internal Dst() { } public int Id { get; set; } }

                [GenerateMap(typeof(Src), typeof(Dst))]
                public partial class P { }

                public static class Probe
                {
                    public static int Run() => P.MapSrcToDst(new Src { Id = 3 }).Id;
                }
            }
            """;

        GeneratorTestHelper.RunGenerator(source).Diagnostics.Should().NotContain(d => d.Id == "DM005");
        GeneratorTestHelper.CompileAndLoad(source).Call<int>("MyApp.Probe", "Run").Should().Be(3);
    }

    [Fact]
    public void RequiredMembers_WithAConstructorThatSetsThem_StillGenerateAndMap_EvenWhenTheGeneratedCodeCannotSetThem()
    {
        const string source = """
            using System.Diagnostics.CodeAnalysis;
            using DeltaMapper;

            namespace MyApp
            {
                public class Src { public int Id { get; set; } }
                public class Dst
                {
                    [SetsRequiredMembers] public Dst() { Field = 7; Missing = 8; }
                    public required int Field;
                    public required int Missing { get; set; }
                    public int Id { get; set; }
                }

                [GenerateMap(typeof(Src), typeof(Dst))]
                public partial class P { }

                public static class Probe
                {
                    public static string Run() { var d = P.MapSrcToDst(new Src { Id = 3 }); return d.Id + "|" + d.Field + "|" + d.Missing; }
                }
            }
            """;

        GeneratorTestHelper.RunGenerator(source).Diagnostics.Should().NotContain(d => d.Id == "DM005");
        GeneratorTestHelper.CompileAndLoad(source).Call<string>("MyApp.Probe", "Run").Should().Be("3|7|8");
    }

    [Fact]
    public void RequiredNestedMember_SetByAConstructorWithSetsRequiredMembers_KeepsItsValueForANullSource()
    {
        const string source = """
            using System.Diagnostics.CodeAnalysis;
            using DeltaMapper;

            namespace MyApp
            {
                public class Inner { public int Id { get; set; } }
                public class Src { public int Id { get; set; } public Inner? Nested { get; set; } }
                public class Dst
                {
                    [SetsRequiredMembers] public Dst() { Nested = new Inner { Id = 9 }; }
                    public required int Id { get; set; }
                    public required Inner Nested { get; set; }
                }

                [GenerateMap(typeof(Src), typeof(Dst))]
                public partial class P { }

                public static class Probe
                {
                    public static string Run() { var d = P.MapSrcToDst(new Src { Id = 3 }); return d.Id + "|" + d.Nested?.Id; }
                }
            }
            """;

        GeneratorTestHelper.RunGenerator(source).Diagnostics.Should().NotContain(d => d.Id == "DM005");
        GeneratorTestHelper.CompileAndLoad(source).Call<string>("MyApp.Probe", "Run").Should().Be("3|9");
    }

    [Fact]
    public void StructRequiredMembers_WithAConstructorThatSetsThem_StillGenerateAndMap()
    {
        const string source = """
            using System.Diagnostics.CodeAnalysis;
            using DeltaMapper;

            namespace MyApp
            {
                public class Src { public int Id { get; set; } }
                public struct Dst
                {
                    [SetsRequiredMembers] public Dst() { Field = 7; }
                    public required int Field;
                    public int Id { get; set; }
                }

                [GenerateMap(typeof(Src), typeof(Dst))]
                public partial class P { }

                public static class Probe
                {
                    public static string Run() { var d = P.MapSrcToDst(new Src { Id = 3 }); return d.Id + "|" + d.Field; }
                }
            }
            """;

        GeneratorTestHelper.RunGenerator(source).Diagnostics.Should().NotContain(d => d.Id == "DM005");
        GeneratorTestHelper.CompileAndLoad(source).Call<string>("MyApp.Probe", "Run").Should().Be("3|7");
    }

    [Fact]
    public void RequiredMember_TheProfileIgnores_RaisesDM005_AndEmitsNothingForThePair()
    {
        const string source = """
            using DeltaMapper;

            namespace MyApp
            {
                public class Src { public int Id { get; set; } public string Name { get; set; } = ""; }
                public class Dst { public required int Id { get; set; } public string Name { get; set; } = ""; }

                [GenerateMap(typeof(Src), typeof(Dst))]
                [IgnoreMember(typeof(Src), typeof(Dst), "Id")]
                public partial class P { }
            }
            """;

        var (result, output) = GeneratorTestHelper.RunGeneratorWithCompilation(source);

        result.Diagnostics.Should().ContainSingle(d => d.Id == "DM005").Which.GetMessage().Should().Contain("Id");
        output.GetDiagnostics().Where(d => d.IsInGeneratedCode()).Should().BeEmpty();
    }

    [Fact]
    public void StructFromMetadataWithoutAParameterlessConstructorSymbol_IsConstructible()
    {
        const string source = """
            using System.Collections.Generic;
            using DeltaMapper;

            namespace MyApp
            {
                public class Src { public int Key { get; set; } public int Value { get; set; } }

                [GenerateMap(typeof(Src), typeof(KeyValuePair<int, int>))]
                public partial class P { }
            }
            """;

        GeneratorTestHelper.RunGenerator(source).Diagnostics.Should().NotContain(d => d.Id == "DM005");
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
    public void ParentPair_WhoseRequiredNestedMemberHasADroppedPair_RaisesDM005_AndEmitsNothingForIt()
    {
        const string source = """
            using DeltaMapper;

            namespace MyApp
            {
                public class SrcInner { public int Id { get; set; } }
                public class Inner { public required int Missing { get; set; } public int Id { get; set; } }
                public class SrcOuter { public int Number { get; set; } public SrcInner Nested { get; set; } = new(); }
                public class Outer { public int Number { get; set; } public required Inner Nested { get; set; } }

                [GenerateMap(typeof(SrcOuter), typeof(Outer))]
                [GenerateMap(typeof(SrcInner), typeof(Inner))]
                public partial class P { }
            }
            """;

        var (result, output) = GeneratorTestHelper.RunGeneratorWithCompilation(source);

        var dm005 = result.Diagnostics.Where(d => d.Id == "DM005").ToList();
        dm005.Should().HaveCount(2);
        dm005.Should().ContainSingle(d => d.GetMessage().Contains("Outer") && d.GetMessage().Contains("Nested"));
        output.GetDiagnostics().Where(d => d.IsInGeneratedCode()).Should().BeEmpty();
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
