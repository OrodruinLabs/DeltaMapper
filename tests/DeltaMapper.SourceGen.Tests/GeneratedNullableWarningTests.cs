using DeltaMapper.SourceGen.Tests.Helpers;
using FluentAssertions;
using Xunit;

namespace DeltaMapper.SourceGen.Tests;

/// <summary>Generated maps compile without nullable warnings and map a tree as the runtime does.</summary>
public class GeneratedNullableWarningTests
{
    private const string Source = """
        #nullable enable
        using System.Collections.Generic;
        using DeltaMapper;

        namespace MyApp
        {
            public class Node
            {
                public string Name { get; set; } = "";
                public Node? Parent { get; set; }
                public List<Node> Children { get; set; } = new();
            }

            public class NodeDto
            {
                public string Name { get; set; } = "";
                public NodeDto? Parent { get; set; }
                public List<NodeDto> Children { get; set; } = new();
            }

            public class ItemSource { public int Id { get; set; } public string Label { get; set; } = ""; }
            public class ItemDest { public int Id { get; set; } public string Label { get; set; } = ""; }
            public class CollectionSource { public int Id { get; set; } public List<ItemSource> Items { get; set; } = new(); }
            public class CollectionDest { public int Id { get; set; } public List<ItemDest> Items { get; set; } = new(); }

            [GenerateMap(typeof(Node), typeof(NodeDto))]
            public partial class TreeGenProfile { }

            [GenerateMap(typeof(ItemSource), typeof(ItemDest))]
            [GenerateMap(typeof(CollectionSource), typeof(CollectionDest))]
            public partial class CollectionGenProfile { }

            public class RuntimeProfile : Profile
            {
                public RuntimeProfile() => CreateMap<Node, NodeDto>();
            }

            public static class Probe
            {
                private static Node Tree(bool withChildren)
                {
                    var root = new Node { Name = "root" };
                    if (withChildren)
                        root.Children.Add(new Node { Name = "leaf" });
                    return root;
                }

                public static string Runtime(bool withChildren)
                    => Describe(MapperConfiguration.Create(c => c.AddProfile<RuntimeProfile>()).CreateMapper()
                        .Map<Node, NodeDto>(Tree(withChildren)));

                public static string Generated(bool withChildren) => Describe(TreeGenProfile.MapNodeToNodeDto(Tree(withChildren)));

                private static string Describe(NodeDto root)
                    => $"{root.Name}|{(root.Parent is null ? "no parent" : "parent")}|{root.Children.Count}";
            }
        }
        """;

    private const string NullableCollectionSource = """
        #nullable enable
        using System.Collections.Generic;
        using DeltaMapper;

        namespace MyApp
        {
            public class ItemSource { public int Id { get; set; } }
            public class ItemDest { public int Id { get; set; } }
            public class Src { public List<ItemSource>? Items { get; set; } public int[]? Numbers { get; set; } }
            public class Dst { public List<ItemDest> Items { get; set; } = new(); public int[] Numbers { get; set; } = new int[0]; }
            public class OptionalDst { public List<ItemDest>? Items { get; set; } public int[]? Numbers { get; set; } }

            [GenerateMap(typeof(ItemSource), typeof(ItemDest))]
            [GenerateMap(typeof(Src), typeof(Dst))]
            [GenerateMap(typeof(Src), typeof(OptionalDst))]
            public partial class P { }
        }
        """;

    private const string NullCollectionSource = """
        #nullable enable
        using System.Collections.Generic;
        using System.Linq;
        using DeltaMapper;

        namespace MyApp
        {
            public class ItemSource { public int Id { get; set; } }
            public class ItemDest { public int Id { get; set; } }

            public class Src
            {
                public List<int> Ids { get; set; } = null!;
                public List<ItemSource> Items { get; set; } = null!;
                public List<int>? MaybeIds { get; set; }
                public List<ItemSource>? MaybeItems { get; set; }
            }

            public class Dst
            {
                public List<int> Ids { get; set; } = new();
                public List<ItemDest> Items { get; set; } = new();
                public List<int> MaybeIds { get; set; } = new();
                public List<ItemDest> MaybeItems { get; set; } = new();
            }

            public class OptionalDst
            {
                public List<int>? Ids { get; set; }
                public List<ItemDest>? Items { get; set; }
                public List<int>? MaybeIds { get; set; }
                public List<ItemDest>? MaybeItems { get; set; }
            }

            [GenerateMap(typeof(ItemSource), typeof(ItemDest))]
            [GenerateMap(typeof(Src), typeof(Dst))]
            [GenerateMap(typeof(Src), typeof(OptionalDst))]
            public partial class P { }

            public class RuntimeProfile : Profile
            {
                public RuntimeProfile()
                {
                    CreateMap<ItemSource, ItemDest>();
                    CreateMap<Src, Dst>();
                    CreateMap<Src, OptionalDst>();
                }
            }

            public static class Probe
            {
                private static readonly IMapper Mapper = MapperConfiguration.Create(c => c.AddProfile<RuntimeProfile>()).CreateMapper();

                public static string RuntimeIntoNonNullable() => Describe(Mapper.Map<Src, Dst>(new Src()));

                public static string GeneratedIntoNonNullable() => Describe(P.MapSrcToDst(new Src()));

                public static string RuntimeIntoNullable() => Describe(Mapper.Map<Src, OptionalDst>(new Src()));

                public static string GeneratedIntoNullable() => Describe(P.MapSrcToOptionalDst(new Src()));

                private static string Describe(Dst dst) => Describe(dst.Ids, dst.Items, dst.MaybeIds, dst.MaybeItems);

                private static string Describe(OptionalDst dst) => Describe(dst.Ids, dst.Items, dst.MaybeIds, dst.MaybeItems);

                private static string Describe(params object?[] collections)
                    => string.Join("|", collections.Select(c => c is null ? "null" : "set"));
            }
        }
        """;

    [Theory]
    [InlineData(Source)]
    [InlineData(NullableCollectionSource)]
    [InlineData(NullCollectionSource)]
    public void GeneratedMaps_CompileWithoutNullableWarnings(string source)
    {
        var (_, output) = GeneratorTestHelper.RunGeneratorWithCompilation(source);

        var warnings = output.GetDiagnostics()
            .Where(d => d.IsInGeneratedCode() && d.Id.StartsWith("CS86", StringComparison.Ordinal))
            .Select(d => d.ToString());

        warnings.Should().BeEmpty();
    }

    [Theory]
    [InlineData(false, "root|no parent|0")]
    [InlineData(true, "root|no parent|1")]
    public void ATreeWithANullParent_MapsAsTheRuntimeDoes(bool withChildren, string expected)
    {
        var assembly = GeneratorTestHelper.CompileAndLoad(Source);

        assembly.Call<string>("MyApp.Probe", "Runtime", withChildren).Should().Be(expected);
        assembly.Call<string>("MyApp.Probe", "Generated", withChildren).Should().Be(expected);
    }

    [Theory]
    [InlineData("RuntimeIntoNonNullable")]
    [InlineData("GeneratedIntoNonNullable")]
    [InlineData("RuntimeIntoNullable")]
    [InlineData("GeneratedIntoNullable")]
    public void ANullSourceCollection_MapsToANullDestination_AsTheRuntimeDoes(string probe)
    {
        var assembly = GeneratorTestHelper.CompileAndLoad(NullCollectionSource);

        assembly.Call<string>("MyApp.Probe", probe).Should().Be("null|null|null|null");
    }
}
