using DeltaMapper.SourceGen.Tests.Helpers;
using FluentAssertions;
using Microsoft.CodeAnalysis;
using Xunit;

namespace DeltaMapper.SourceGen.Tests;

/// <summary>A generated map finds a collection member's element type by the rule Map uses.</summary>
public class GeneratedElementTypeTests
{
    [Fact]
    public void ListSubclassMembers_MapElementByElementAsMapDoes()
    {
        var source = Scaffold(
            types: """
                public class Tag { }

                public class PersonList : List<Person> { }

                public class PersonBag<TTag> : List<Person> { }
                """,
            srcMembers: """
                public PersonList Team { get; set; } = new() { new Person { Name = "Ana" }, new Person { Name = "Ben" } };
                public PersonBag<Tag> Bag { get; set; } = new() { new Person { Name = "Cy" } };
                """,
            dstMembers: """
                public List<PersonDto> Team { get; set; } = new();
                public List<PersonDto> Bag { get; set; } = new();
                """,
            describe: NamesOf("Team") + " + \"|\" + " + NamesOf("Bag"));

        AssertGeneratedMatchesRuntime(source, expected: "Ana,Ben|Cy");
    }

    [Fact]
    public void InterfaceTypedSource_MapsElementByElementAsMapDoes()
    {
        var source = Scaffold(
            types: """
                public interface IPersonList : IList<Person> { }

                public class PersonList : List<Person>, IPersonList { }
                """,
            srcMembers: "public IPersonList Team { get; set; } = new PersonList { new Person { Name = \"Ana\" } };",
            dstMembers: "public List<PersonDto> Team { get; set; } = new();",
            describe: NamesOf("Team"));

        AssertGeneratedMatchesRuntime(source, expected: "Ana");
    }

    [Fact]
    public void DictionaryMember_MapsIntoAListOfKeyValuePairsAsMapDoes()
    {
        var source = Scaffold(
            srcMembers: "public Dictionary<string, int> Scores { get; set; } = new() { [\"a\"] = 1, [\"b\"] = 2 };",
            dstMembers: "public List<KeyValuePair<string, int>> Scores { get; set; } = new();",
            describe: "string.Join(\",\", d.Scores.Select(p => $\"{p.Key}={p.Value}\"))");

        AssertGeneratedMatchesRuntime(source, expected: "a=1,b=2");
    }

    /// <summary>Regression guard: the list and array shapes that compiled before keep mapping the same way.</summary>
    [Fact]
    public void ListAndArrayMembers_StillMapElementByElement()
    {
        var source = Scaffold(
            srcMembers: """
                public List<Person> Team { get; set; } = new() { new Person { Name = "Ana" } };
                public Person[] Crew { get; set; } = [new Person { Name = "Ben" }, new Person { Name = "Cy" }];
                public List<int> Ids { get; set; } = new() { 1, 2 };
                """,
            dstMembers: """
                public List<PersonDto> Team { get; set; } = new();
                public PersonDto[] Crew { get; set; } = [];
                public int[] Ids { get; set; } = [];
                """,
            describe: NamesOf("Team") + " + \"|\" + " + NamesOf("Crew") + " + \"|\" + string.Join(\",\", d.Ids)");

        AssertGeneratedMatchesRuntime(source, expected: "Ana|Ben,Cy|1,2");
    }

    /// <summary>A pair Map cannot build is skipped and reported (DM001), and the runtime refuses it too.</summary>
    [Theory]
    [InlineData("List<Person>", "new() { new Person() }", "HashSet<PersonDto>")]
    [InlineData("List<int>", "new() { 1 }", "int[,]")]
    public void UnbuildableCollectionPair_IsSkippedReportedAndStillCompiles(string srcType, string srcValue, string dstType)
    {
        var source = Scaffold(
            srcMembers: $"public {srcType} Member {{ get; set; }} = {srcValue};",
            dstMembers: $"public {dstType} Member {{ get; set; }} = default!;");

        AssertSkippedAndReported(source);
        RuntimeThrows(source).Should().BeTrue();
    }

    /// <summary>Map copies a multi-dimension array; the generator has no flattening to emit: DM001.</summary>
    [Theory]
    [InlineData("List<int>")]
    [InlineData("int[]")]
    public void MultiDimensionArraySource_IsSkippedReportedAndStillCompiles(string dstType)
    {
        var source = Scaffold(
            srcMembers: "public int[,] Member { get; set; } = new int[,] { { 1, 2 }, { 3, 4 } };",
            dstMembers: $"public {dstType} Member {{ get; set; }} = default!;");

        AssertSkippedAndReported(source);
    }

    /// <summary>Guard: a type with two <c>IEnumerable&lt;T&gt;</c> interfaces has no element type, as in Map.</summary>
    [Fact]
    public void SourceWithTwoEnumerableInterfaces_IsSkippedReportedAndStillCompiles()
    {
        var source = Scaffold(
            types: """
                public class Twin : IEnumerable<Person>, IEnumerable<string>
                {
                    public IEnumerator<Person> GetEnumerator() { yield return new Person(); }

                    IEnumerator<string> IEnumerable<string>.GetEnumerator() { yield return ""; }

                    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
                }
                """,
            srcMembers: "public Twin Member { get; set; } = new();",
            dstMembers: "public List<PersonDto> Member { get; set; } = new();");

        AssertSkippedAndReported(source);
        RuntimeThrows(source).Should().BeTrue();
    }

    /// <summary>A string is not a collection of chars: the generator skips it and Map does not throw.</summary>
    [Fact]
    public void StringMember_IsNotTreatedAsACollectionOfChars()
    {
        var source = Scaffold(
            srcMembers: "public string Member { get; set; } = \"abc\";",
            dstMembers: "public List<char> Member { get; set; } = default!;");

        AssertSkippedAndReported(source);
        RuntimeThrows(source).Should().BeFalse();
    }

    private static string NamesOf(string member) => $"string.Join(\",\", d.{member}.Select(p => p.Name))";

    private static void AssertGeneratedMatchesRuntime(string source, string expected)
    {
        var assembly = GeneratorTestHelper.CompileAndLoad(source);

        var runtime = assembly.Call<string>("MyApp.Probe", "Runtime");
        runtime.Should().Be(expected);
        assembly.Call<string>("MyApp.Probe", "Generated").Should().Be(runtime);
    }

    private static void AssertSkippedAndReported(string source)
    {
        var (_, output) = GeneratorTestHelper.RunGeneratorWithCompilation(source);

        output.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error).Should().BeEmpty();
        GeneratorTestHelper.Dm001Messages(source).Should().ContainSingle(m => m.Contains("Member"));
    }

    private static bool RuntimeThrows(string source)
        => GeneratorTestHelper.CompileAndLoad(source).Call<bool>("MyApp.Probe", "RuntimeThrows");

    /// <summary>A Src to Dst map, generated and registered at run time, with a Probe over both.</summary>
    private static string Scaffold(string srcMembers, string dstMembers, string types = "", string describe = "\"\"")
        => $$"""
            using System;
            using System.Collections;
            using System.Collections.Generic;
            using System.Linq;
            using DeltaMapper;

            namespace MyApp
            {
                public class Person { public string Name { get; set; } = ""; }

                public class PersonDto { public string Name { get; set; } = ""; }

                {{types}}

                public class Src
                {
                    {{srcMembers}}
                }

                public class Dst
                {
                    {{dstMembers}}
                }

                [GenerateMap(typeof(Src), typeof(Dst))]
                [GenerateMap(typeof(Person), typeof(PersonDto))]
                public partial class P { }

                public class RuntimeProfile : Profile
                {
                    public RuntimeProfile()
                    {
                        CreateMap<Src, Dst>();
                        CreateMap<Person, PersonDto>();
                    }
                }

                public static class Probe
                {
                    public static string Generated() => Describe(P.MapSrcToDst(new Src()));

                    public static string Runtime() => Describe(MapAtRunTime());

                    public static bool RuntimeThrows()
                    {
                        try
                        {
                            MapAtRunTime();
                            return false;
                        }
                        catch (Exception)
                        {
                            return true;
                        }
                    }

                    private static Dst MapAtRunTime()
                        => MapperConfiguration.Create(c => c.AddProfile<RuntimeProfile>()).CreateMapper().Map<Src, Dst>(new Src());

                    private static string Describe(Dst d) => {{describe}};
                }
            }
            """;
}
