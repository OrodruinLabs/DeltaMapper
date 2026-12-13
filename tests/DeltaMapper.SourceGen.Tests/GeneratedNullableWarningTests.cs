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

    private const string NullableElementSource = """
        #nullable enable
        using System.Collections.Generic;
        using System.Linq;
        using DeltaMapper;

        namespace MyApp
        {
            public class Src
            {
                public string? Name { get; set; }
                public List<string?> Tags { get; set; } = new();
                public List<string?>? MaybeTags { get; set; }
                public string?[] Codes { get; set; } = new string?[0];
                public List<string> Plain { get; set; } = new();
            }

            public class Dst
            {
                public string Name { get; set; } = "";
                public List<string> Tags { get; set; } = new();
                public List<string> MaybeTags { get; set; } = new();
                public string[] Codes { get; set; } = new string[0];
                public List<string?> Plain { get; set; } = new();
            }

            public class OptionalDst
            {
                public string? Name { get; set; }
                public List<string>? Tags { get; set; }
                public List<string?>? MaybeTags { get; set; }
                public string[]? Codes { get; set; }
                public List<string?>? Plain { get; set; }
            }

            [GenerateMap(typeof(Src), typeof(Dst))]
            [GenerateMap(typeof(Src), typeof(OptionalDst))]
            public partial class P { }

            public class RuntimeProfile : Profile
            {
                public RuntimeProfile()
                {
                    CreateMap<Src, Dst>();
                    CreateMap<Src, OptionalDst>();
                }
            }

            public static class Probe
            {
                private static readonly IMapper Mapper = MapperConfiguration.Create(c => c.AddProfile<RuntimeProfile>()).CreateMapper();

                private static Src NullValues() => new()
                {
                    Name = null,
                    Tags = new List<string?> { "a", null },
                    MaybeTags = null,
                    Codes = new string?[] { null, "b" },
                    Plain = new List<string> { "c" },
                };

                public static string RuntimeIntoNonNullable() => Describe(Mapper.Map<Src, Dst>(NullValues()));

                public static string GeneratedIntoNonNullable() => Describe(P.MapSrcToDst(NullValues()));

                public static string RuntimeIntoNullable() => Describe(Mapper.Map<Src, OptionalDst>(NullValues()));

                public static string GeneratedIntoNullable() => Describe(P.MapSrcToOptionalDst(NullValues()));

                private static string Describe(Dst dst) => Describe(dst.Name, dst.Tags, dst.MaybeTags, dst.Codes, dst.Plain);

                private static string Describe(OptionalDst dst) => Describe(dst.Name, dst.Tags, dst.MaybeTags, dst.Codes, dst.Plain);

                private static string Describe(string? name, IEnumerable<string?> tags, IEnumerable<string?>? maybeTags, IEnumerable<string?> codes, IEnumerable<string?> plain)
                    => string.Join("|", Show(name), Show(tags), maybeTags is null ? "null" : Show(maybeTags), Show(codes), Show(plain));

                private static string Show(string? value) => value ?? "null";

                private static string Show(IEnumerable<string?> values) => string.Join(",", values.Select(Show));
            }
        }
        """;

    private const string NullableTypeArgumentSource = """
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
                public Dictionary<string, string?> Lookup { get; set; } = new();
                public Dictionary<string, string> Strict { get; set; } = new();
                public KeyValuePair<string, string?> Pair { get; set; }
                public KeyValuePair<string, string> StrictPair { get; set; }
                public List<ItemSource> Items { get; set; } = new();
                public List<ItemSource>? MaybeItems { get; set; }
                public List<ItemSource?> NullableItems { get; set; } = new();
                public ItemSource[] Array { get; set; } = new ItemSource[0];
                public ItemSource?[] NullableArray { get; set; } = new ItemSource?[0];
            }

            public class Dst
            {
                public Dictionary<string, string> Lookup { get; set; } = new();
                public Dictionary<string, string?> Strict { get; set; } = new();
                public KeyValuePair<string, string> Pair { get; set; }
                public KeyValuePair<string, string?> StrictPair { get; set; }
                public List<ItemDest?> Items { get; set; } = new();
                public List<ItemDest>? MaybeItems { get; set; }
                public List<ItemDest> NullableItems { get; set; } = new();
                public ItemDest?[] Array { get; set; } = new ItemDest?[0];
                public ItemDest[] NullableArray { get; set; } = new ItemDest[0];
            }

            [GenerateMap(typeof(ItemSource), typeof(ItemDest))]
            [GenerateMap(typeof(Src), typeof(Dst))]
            public partial class P { }

            public class RuntimeProfile : Profile
            {
                public RuntimeProfile()
                {
                    CreateMap<ItemSource, ItemDest>();
                    CreateMap<Src, Dst>();
                }
            }

            public static class Probe
            {
                private static readonly IMapper Mapper = MapperConfiguration.Create(c => c.AddProfile<RuntimeProfile>()).CreateMapper();

                private static Src Values() => new()
                {
                    Lookup = new Dictionary<string, string?> { ["k"] = null },
                    Strict = new Dictionary<string, string> { ["s"] = "v" },
                    Pair = new KeyValuePair<string, string?>("p", null),
                    StrictPair = new KeyValuePair<string, string>("q", "w"),
                    Items = new List<ItemSource> { new() { Id = 1 } },
                };

                public static string Runtime() => Describe(Mapper.Map<Src, Dst>(Values()));

                public static string Generated() => Describe(P.MapSrcToDst(Values()));

                private static string Describe(Dst dst)
                    => string.Join("|", dst.Lookup["k"] ?? "null", dst.Strict["s"] ?? "null", dst.Pair.Value ?? "null", dst.StrictPair.Value ?? "null", string.Join(",", dst.Items.Select(i => i?.Id.ToString() ?? "null")), dst.MaybeItems is null ? "null" : "set");
            }
        }
        """;

    private const string FlatNullableMemberSource = """
        #nullable enable
        using DeltaMapper;

        namespace MyApp
        {
            public class Src { public int Id { get; set; } public string? Name { get; set; } }
            public class Dst { public int Id { get; set; } public string Name { get; set; } = ""; }

            [GenerateMap(typeof(Src), typeof(Dst))]
            public partial class P { }

            public class RuntimeProfile : Profile
            {
                public RuntimeProfile() => CreateMap<Src, Dst>();
            }

            public static class Probe
            {
                private static readonly IMapper Mapper = MapperConfiguration.Create(c => c.AddProfile<RuntimeProfile>()).CreateMapper();

                public static string Runtime() => Describe(Mapper.Map<Src, Dst>(new Src { Id = 1 }));

                public static string Generated() => Describe(P.MapSrcToDst(new Src { Id = 1 }));

                private static string Describe(Dst dst) => $"{dst.Id}|{dst.Name ?? "null"}";
            }
        }
        """;

    private const string NullableElementDestinationSource = """
        #nullable enable
        using System.Collections.Generic;
        using System.Linq;
        using DeltaMapper;

        namespace MyApp
        {
            public class Node
            {
                public string Name { get; set; } = "";
                public List<Node?> Children { get; set; } = new();
                public Node?[] Siblings { get; set; } = new Node?[0];
            }

            public class NodeDto
            {
                public string Name { get; set; } = "";
                public List<NodeDto?>? Children { get; set; }
                public NodeDto?[]? Siblings { get; set; }
            }

            [GenerateMap(typeof(Node), typeof(NodeDto))]
            public partial class P { }

            public class RuntimeProfile : Profile
            {
                public RuntimeProfile() => CreateMap<Node, NodeDto>();
            }

            public static class Probe
            {
                private static readonly IMapper Mapper = MapperConfiguration.Create(c => c.AddProfile<RuntimeProfile>()).CreateMapper();

                private static Node Tree() => new()
                {
                    Name = "root",
                    Children = new List<Node?> { new() { Name = "leaf" }, null },
                    Siblings = new Node?[] { null, new() { Name = "twin" } },
                };

                public static string Runtime() => Describe(Mapper.Map<Node, NodeDto>(Tree()));

                public static string Generated() => Describe(P.MapNodeToNodeDto(Tree()));

                private static string Describe(NodeDto dto)
                    => string.Join("|", dto.Name, Show(dto.Children), Show(dto.Siblings));

                private static string Show(IEnumerable<NodeDto?>? nodes)
                    => nodes is null ? "null" : string.Join(",", nodes.Select(n => n?.Name ?? "null"));
            }
        }
        """;

    [Theory]
    [InlineData(Source)]
    [InlineData(NullableCollectionSource)]
    [InlineData(NullCollectionSource)]
    [InlineData(NullableElementSource)]
    [InlineData(NullableTypeArgumentSource)]
    [InlineData(FlatNullableMemberSource)]
    [InlineData(NullableElementDestinationSource)]
    public void GeneratedMaps_CompileWithoutNullableWarnings(string source)
    {
        var (_, output) = GeneratorTestHelper.RunGeneratorWithCompilation(source);

        var warnings = output.GetDiagnostics()
            .Where(d => d.IsInGeneratedCode() && d.Id.StartsWith("CS86", StringComparison.Ordinal))
            .Select(d => d.ToString());

        string.Join("\n", warnings).Should().BeEmpty();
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

    [Theory]
    [InlineData("RuntimeIntoNonNullable")]
    [InlineData("GeneratedIntoNonNullable")]
    [InlineData("RuntimeIntoNullable")]
    [InlineData("GeneratedIntoNullable")]
    public void NullMembersAndNullElements_FlowThroughAsTheRuntimeDoes(string probe)
    {
        var assembly = GeneratorTestHelper.CompileAndLoad(NullableElementSource);

        assembly.Call<string>("MyApp.Probe", probe).Should().Be("null|a,null|null|null,b|c");
    }

    [Theory]
    [InlineData("Runtime")]
    [InlineData("Generated")]
    public void NullTypeArgumentsAndMappedElements_FlowThroughAsTheRuntimeDoes(string probe)
    {
        var assembly = GeneratorTestHelper.CompileAndLoad(NullableTypeArgumentSource);

        assembly.Call<string>("MyApp.Probe", probe).Should().Be("null|v|null|w|1|null");
    }

    [Theory]
    [InlineData("Runtime")]
    [InlineData("Generated")]
    public void ANullFlatMember_FlowsIntoANonNullableMember_AsTheRuntimeDoes(string probe)
    {
        var assembly = GeneratorTestHelper.CompileAndLoad(FlatNullableMemberSource);

        assembly.Call<string>("MyApp.Probe", probe).Should().Be("1|null");
    }

    [Theory]
    [InlineData("Runtime")]
    [InlineData("Generated")]
    public void MappedElementsIntoNullableElementDestinations_KeepTheirNulls_AsTheRuntimeDoes(string probe)
    {
        var assembly = GeneratorTestHelper.CompileAndLoad(NullableElementDestinationSource);

        assembly.Call<string>("MyApp.Probe", probe).Should().Be("root|leaf,null|null,twin");
    }
}
