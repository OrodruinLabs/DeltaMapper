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

    /// <summary>The generic interfaces <c>List&lt;T&gt;</c> implements, so a new one fails the theory below.</summary>
    public static IEnumerable<object[]> ListInterfaces
        => typeof(List<>).GetInterfaces()
            .Where(type => type.IsGenericType)
            .Select(type => type.Name[..type.Name.IndexOf('`')])
            .Distinct()
            .Select(name => new object[] { name });

    /// <summary>Every destination a <c>List&lt;T&gt;</c> is assignable to is built element by element.</summary>
    [Theory]
    [MemberData(nameof(ListInterfaces))]
    public void DestinationAListImplements_IsBuiltElementByElementAsMapDoes(string destination)
    {
        var source = Scaffold(
            srcMembers: """
                public List<Person> Team { get; set; } = new() { new Person { Name = "Ana" }, new Person { Name = "Ben" } };
                public List<int> Ids { get; set; } = new() { 1, 2 };
                """,
            dstMembers: $$"""
                public {{destination}}<PersonDto> Team { get; set; } = new List<PersonDto>();
                public {{destination}}<int> Ids { get; set; } = new List<int>();
                """,
            describe: NamesOf("Team") + " + \"|\" + string.Join(\",\", d.Ids)");

        AssertGeneratedMatchesRuntime(source, expected: "Ana,Ben|1,2");
    }

    /// <summary>A same-type member keeps its elements and a null source gives a null destination.</summary>
    [Theory]
    [InlineData("new List<int> { 1, 2 }", "1,2")]
    [InlineData("null", "null")]
    public void SameTypeReadOnlyCollectionMember_KeepsElementsAndNullAsMapDoes(string value, string expected)
    {
        var source = Scaffold(
            srcMembers: $"public IReadOnlyCollection<int> Ids {{ get; set; }} = {value};",
            dstMembers: "public IReadOnlyCollection<int> Ids { get; set; } = new List<int> { 9 };",
            describe: "d.Ids is null ? \"null\" : string.Join(\",\", d.Ids)");

        AssertGeneratedMatchesRuntime(source, expected);
    }

    /// <summary>A same-type member shares the source instance, as Map does and as before the gate widened.</summary>
    [Theory]
    [InlineData("int")]
    [InlineData("Person")]
    public void SameTypeReadOnlyCollectionMember_SharesTheSourceInstanceAsMapDoes(string element)
    {
        var source = Scaffold(
            srcMembers: $$"""
                public static readonly IReadOnlyCollection<{{element}}> Shared = new List<{{element}}>();
                public IReadOnlyCollection<{{element}}> Items { get; set; } = Shared;
                """,
            dstMembers: $"public IReadOnlyCollection<{element}> Items {{ get; set; }} = new List<{element}>();",
            describe: "ReferenceEquals(d.Items, Src.Shared).ToString()");

        AssertGeneratedMatchesRuntime(source, expected: "True");
    }

    /// <summary>A constant cannot stand for a collection: the list is built and null stays null.</summary>
    [Fact]
    public void ListIntoReadOnlyCollectionMemberWithANullSubstitute_IsBuiltWithoutTheSubstitute()
    {
        var source = Scaffold(
            srcMembers: "public List<int> Ids { get; set; } = null!;",
            dstMembers: "public IReadOnlyCollection<int> Ids { get; set; } = new List<int> { 9 };",
            describe: "d.Ids is null ? \"null\" : string.Join(\",\", d.Ids)",
            attributes: "[NullSubstitute(typeof(Src), typeof(Dst), \"Ids\", -1)]");

        GeneratorTestHelper.CompileAndLoad(source).Call<string>("MyApp.Probe", "Generated").Should().Be("null");
    }

    /// <summary>A generic that enumerates its argument and another type maps by the argument.</summary>
    [Theory]
    [InlineData("List<PersonDto>", "Ana,Ben")]
    [InlineData("PersonDto[]", "Ana,Ben")]
    public void SourceEnumeratingItsArgumentAndAnotherType_MapsByTheArgumentAsMapDoes(string dstType, string expected)
    {
        var source = Scaffold(
            types: MixedType,
            srcMembers: """
                public Mixed<Person> Member { get; set; } = new(new Person { Name = "Ana" }, new Person { Name = "Ben" });
                """,
            dstMembers: $"public {dstType} Member {{ get; set; }} = default!;",
            describe: NamesOf("Member"));

        AssertGeneratedMatchesRuntime(source, expected);
    }

    /// <summary>The same source with equal elements copies them without a per-element map.</summary>
    [Theory]
    [InlineData("List<int>")]
    [InlineData("int[]")]
    public void SourceEnumeratingItsArgumentAndAnotherType_CopiesEqualElementsAsMapDoes(string dstType)
    {
        var source = Scaffold(
            types: MixedType,
            srcMembers: "public Mixed<int> Member { get; set; } = new(1, 2);",
            dstMembers: $"public {dstType} Member {{ get; set; }} = default!;",
            describe: "string.Join(\",\", d.Member)");

        AssertGeneratedMatchesRuntime(source, expected: "1,2");
    }

    /// <summary>A nullable element type argument is written in the call and compiles without a warning.</summary>
    [Fact]
    public void SourceEnumeratingANullableArgumentAndAnotherType_CompilesWithoutNullableWarnings()
    {
        var source = Scaffold(
            types: MixedType,
            srcMembers: "public Mixed<string?> Member { get; set; } = new(\"a\", null);",
            dstMembers: "public List<string> Member { get; set; } = default!;",
            describe: "string.Join(\",\", d.Member.Select(s => s ?? \"null\"))",
            directives: "#nullable enable");

        AssertGeneratedMatchesRuntime(source, expected: "a,null");
        AssertNoNullableWarningsInGeneratedCode(source);
    }

    /// <summary>An interface that enumerates its argument and another type maps by the argument.</summary>
    [Fact]
    public void InterfaceSourceEnumeratingTwoTypes_MapsByTheArgumentAsMapDoes()
    {
        var source = Scaffold(
            types: MixedType + """

                public interface IMixed<T> : IEnumerable<T>, IEnumerable<List<T>> { }

                public class MixedPeople : Mixed<Person>, IMixed<Person>
                {
                    public MixedPeople(params Person[] people) : base(people) { }
                }
                """,
            srcMembers: "public IMixed<Person> Member { get; set; } = new MixedPeople(new Person { Name = \"Ana\" });",
            dstMembers: "public List<PersonDto> Member { get; set; } = new();",
            describe: NamesOf("Member"));

        AssertGeneratedMatchesRuntime(source, expected: "Ana");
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
    [Fact]
    public void UnbuildableCollectionPair_IsSkippedReportedAndStillCompiles()
    {
        var source = Scaffold(
            srcMembers: "public List<int> Member { get; set; } = new() { 1 };",
            dstMembers: "public int[,] Member { get; set; } = default!;");

        AssertSkippedAndReported(source);
        RuntimeThrows(source).Should().BeTrue();
    }

    /// <summary>The generator has no set output yet, so it skips and reports; the runtime builds the set.</summary>
    [Fact]
    public void SetMember_IsSkippedAndReportedWhileTheRuntimeBuildsIt()
    {
        var source = Scaffold(
            srcMembers: "public List<Person> Member { get; set; } = new() { new Person { Name = \"a\" } };",
            dstMembers: "public HashSet<PersonDto> Member { get; set; } = default!;",
            describe: NamesOf("Member"));

        AssertSkippedAndReported(source);
        GeneratorTestHelper.CompileAndLoad(source).Call<string>("MyApp.Probe", "Runtime").Should().Be("a");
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

    private const string MixedType = """
        public class Mixed<T> : IEnumerable<T>, IEnumerable<List<T>>
        {
            private readonly T[] _items;

            public Mixed(params T[] items) => _items = items;

            public IEnumerator<T> GetEnumerator() => ((IEnumerable<T>)_items).GetEnumerator();

            IEnumerator<List<T>> IEnumerable<List<T>>.GetEnumerator() { yield return new List<T>(_items); }

            IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
        }
        """;

    private static string NamesOf(string member) => $"string.Join(\",\", d.{member}.Select(p => p.Name))";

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

    private static void AssertSkippedAndReported(string source)
    {
        var (_, output) = GeneratorTestHelper.RunGeneratorWithCompilation(source);

        output.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error).Should().BeEmpty();
        GeneratorTestHelper.Dm001Messages(source).Should().ContainSingle(m => m.Contains("Member"));
    }

    private static bool RuntimeThrows(string source)
        => GeneratorTestHelper.CompileAndLoad(source).Call<bool>("MyApp.Probe", "RuntimeThrows");

    /// <summary>A Src to Dst map, generated and registered at run time, with a Probe over both.</summary>
    private static string Scaffold(
        string srcMembers,
        string dstMembers,
        string types = "",
        string describe = "\"\"",
        string directives = "",
        string attributes = "")
        => $$"""
            {{directives}}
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
                {{attributes}}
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
