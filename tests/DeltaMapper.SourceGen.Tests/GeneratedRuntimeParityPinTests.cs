using DeltaMapper.SourceGen.Tests.Helpers;
using FluentAssertions;
using Xunit;

namespace DeltaMapper.SourceGen.Tests;

/// <summary>Pins where generated maps and runtime Map differ or agree today; a change on either path fails.</summary>
public class GeneratedRuntimeParityPinTests
{
    private const string CollectionSource = """
        using System.Collections.Generic;
        using System.Linq;
        using DeltaMapper;

        namespace MyApp
        {
            public class Src
            {
                public List<int> SameList { get; set; } = new() { 1 };
                public IList<int> SameIList { get; set; } = new List<int> { 1 };
                public ICollection<int> SameICollection { get; set; } = new List<int> { 1 };
                public IEnumerable<int> SameSequence { get; set; } = new List<int> { 1 };
                public IReadOnlyList<int> SameReadOnlyList { get; set; } = new List<int> { 1 };
                public List<int> ListToReadOnly { get; set; } = new() { 1 };
                public int[] ArrayToReadOnly { get; set; } = new[] { 1 };
            }

            public class Dst
            {
                public List<int> SameList { get; set; } = new();
                public IList<int> SameIList { get; set; } = new List<int>();
                public ICollection<int> SameICollection { get; set; } = new List<int>();
                public IEnumerable<int> SameSequence { get; set; } = new List<int>();
                public IReadOnlyList<int> SameReadOnlyList { get; set; } = new List<int>();
                public IReadOnlyCollection<int> ListToReadOnly { get; set; } = new List<int>();
                public IReadOnlyCollection<int> ArrayToReadOnly { get; set; } = new List<int>();
            }

            [GenerateMap(typeof(Src), typeof(Dst))]
            public partial class P { }

            public class RuntimeProfile : Profile
            {
                public RuntimeProfile() => CreateMap<Src, Dst>();
            }

            public static class Probe
            {
                private static readonly IMapper Mapper = MapperConfiguration.Create(c => c.AddProfile<RuntimeProfile>()).CreateMapper();

                public static string[] Runtime() { var src = new Src(); return Describe(src, Mapper.Map<Src, Dst>(src)); }

                public static string[] Generated() { var src = new Src(); return Describe(src, P.MapSrcToDst(src)); }

                private static string[] Describe(Src src, Dst dst) => new[]
                {
                    Show(nameof(Src.SameList), src.SameList, dst.SameList),
                    Show(nameof(Src.SameIList), src.SameIList, dst.SameIList),
                    Show(nameof(Src.SameICollection), src.SameICollection, dst.SameICollection),
                    Show(nameof(Src.SameSequence), src.SameSequence, dst.SameSequence),
                    Show(nameof(Src.SameReadOnlyList), src.SameReadOnlyList, dst.SameReadOnlyList),
                    Show(nameof(Src.ListToReadOnly), src.ListToReadOnly, dst.ListToReadOnly),
                    Show(nameof(Src.ArrayToReadOnly), src.ArrayToReadOnly, dst.ArrayToReadOnly),
                };

                private static string Show(string member, IEnumerable<int> source, IEnumerable<int> destination)
                {
                    if (ReferenceEquals(source, destination)) return member + "=same";
                    return member + (destination.SequenceEqual(source) ? "=copy" : "=unmapped");
                }
            }
        }
        """;

    // Observed: generated maps copy every collection, runtime Map shares an assignable one.
    private static readonly string[] GeneratedCollectionResult =
    [
        "SameList=copy", "SameIList=copy", "SameICollection=copy", "SameSequence=copy",
        "SameReadOnlyList=copy", "ListToReadOnly=copy", "ArrayToReadOnly=copy",
    ];

    private static readonly string[] RuntimeCollectionResult =
    [
        "SameList=same", "SameIList=same", "SameICollection=same", "SameSequence=same",
        "SameReadOnlyList=same", "ListToReadOnly=same", "ArrayToReadOnly=same",
    ];

    // Each member holds its own name, so the mapped Name says which source member was picked.
    private static string CaseCollisionSource(string firstDeclared, string secondDeclared) => $$"""
        using DeltaMapper;

        namespace MyApp
        {
            public class Src
            {
                public string {{firstDeclared}} { get; set; } = "{{firstDeclared}}";
                public string {{secondDeclared}} { get; set; } = "{{secondDeclared}}";
            }

            public class Dst { public string Name { get; set; } = ""; }

            [GenerateMap(typeof(Src), typeof(Dst))]
            public partial class P { }

            public class RuntimeProfile : Profile
            {
                public RuntimeProfile() => CreateMap<Src, Dst>();
            }

            public static class Probe
            {
                private static readonly IMapper Mapper = MapperConfiguration.Create(c => c.AddProfile<RuntimeProfile>()).CreateMapper();

                public static string Runtime() => Mapper.Map<Src, Dst>(new Src()).Name;

                public static string Generated() => P.MapSrcToDst(new Src()).Name;
            }
        }
        """;

    private const string InitOnlyFlattenedSource = """
        #nullable enable
        using DeltaMapper;

        namespace MyApp
        {
            public class Customer { public int Age { get; set; } }

            public class Src { public Customer? Customer { get; set; } }

            public class Dst { public int CustomerAge { get; init; } = 99; }

            [GenerateMap(typeof(Src), typeof(Dst))]
            public partial class P { }

            public class RuntimeProfile : Profile
            {
                public RuntimeProfile() => CreateMap<Src, Dst>();
            }

            public static class Probe
            {
                private static readonly IMapper Mapper = MapperConfiguration.Create(c => c.AddProfile<RuntimeProfile>()).CreateMapper();

                public static int Runtime() => Mapper.Map<Src, Dst>(new Src()).CustomerAge;

                public static int Generated() => P.MapSrcToDst(new Src()).CustomerAge;
            }
        }
        """;

    // Observed: an initializer cannot leave a member out, so a null link gives an init-only struct member its default.
    [Fact]
    public void AFlattenedInitOnlyStructMember_GeneratedGivesTheDefaultWhereRuntimeKeepsTheInitialValue()
    {
        var assembly = GeneratorTestHelper.CompileAndLoad(InitOnlyFlattenedSource);

        assembly.Call<int>("MyApp.Probe", "Generated").Should().Be(0);
        assembly.Call<int>("MyApp.Probe", "Runtime").Should().Be(99);
    }

    [Fact]
    public void Collections_GeneratedCopiesWhereRuntimeSharesTheSourceInstance()
    {
        var assembly = GeneratorTestHelper.CompileAndLoad(CollectionSource);

        assembly.Call<string[]>("MyApp.Probe", "Generated").Should().Equal(GeneratedCollectionResult);
        assembly.Call<string[]>("MyApp.Probe", "Runtime").Should().Equal(RuntimeCollectionResult);
    }

    // Observed on both paths: the member declared first wins, whatever its casing.
    [Theory]
    [InlineData("NAME", "Name", "NAME", "NAME")]
    [InlineData("Name", "NAME", "Name", "Name")]
    public void ACaseCollidingSource_MapsTheSameMemberOnBothPaths(
        string firstDeclared, string secondDeclared, string expectedGenerated, string expectedRuntime)
    {
        var assembly = GeneratorTestHelper.CompileAndLoad(CaseCollisionSource(firstDeclared, secondDeclared));

        assembly.Call<string>("MyApp.Probe", "Generated").Should().Be(expectedGenerated);
        assembly.Call<string>("MyApp.Probe", "Runtime").Should().Be(expectedRuntime);
    }
}
