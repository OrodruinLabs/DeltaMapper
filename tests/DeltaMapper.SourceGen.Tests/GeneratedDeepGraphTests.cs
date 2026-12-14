using System.Reflection;
using DeltaMapper.SourceGen.Tests.Helpers;
using DeltaMapper.UnitTests;
using FluentAssertions;
using Microsoft.CodeAnalysis;
using Xunit;

namespace DeltaMapper.SourceGen.Tests;

/// <summary>A generated map on a cycle of the profile's pairs stops on a low stack; others run no check.</summary>
public class GeneratedDeepGraphTests
{
    private const int TooDeep = 100_000;
    private const int DeepButFitting = 10_000;

    // The test compilation is unoptimised, so its frames are larger than a release build's.
    private const int StackForUnoptimisedFrames = 4 * SmallStack.OneMegabyte;
    private const string StackCheck = "TryEnsureSufficientExecutionStack";

    private const string Source = """
        using System;
        using System.Collections.Generic;
        using System.Linq;
        using DeltaMapper;

        namespace MyApp
        {
            public class Node { public int V { get; set; } public Node? Next { get; set; } }
            public class NodeDto { public int V { get; set; } public NodeDto? Next { get; set; } }

            public class Folder { public string Name { get; set; } = ""; public List<File> Files { get; set; } = new(); }
            public class FolderDto { public string Name { get; set; } = ""; public List<FileDto> Files { get; set; } = new(); }
            public class File { public string Name { get; set; } = ""; public Folder? Parent { get; set; } }
            public class FileDto { public string Name { get; set; } = ""; public FolderDto? Parent { get; set; } }

            public class Flat { public int V { get; set; } }
            public class FlatDto { public int V { get; set; } }

            public class Holder { public Flat? Inner { get; set; } }
            public class HolderDto { public FlatDto? Inner { get; set; } }

            public class Basket { public List<Flat> Items { get; set; } = new(); }
            public class BasketDto { public List<FlatDto> Items { get; set; } = new(); }

            public class Link { public Link? Next { get; set; } }
            public class LinkDto { public LinkDto? Next { get; init; } }

            public class Stage { public Stage? Next { get; set; } }
            public class StageDto { public required StageDto? Next { get; set; } }

            public class Tree { public List<Tree>? Kids { get; set; } }
            public class TreeDto { public List<TreeDto>? Kids { get; set; } }

            public class Dir { public Dir[]? Subdirs { get; set; } }
            public class DirDto { public DirDto[]? Subdirs { get; set; } }

            public class Hub { public IEnumerable<Hub>? Spokes { get; set; } }
            public class HubDto { public List<HubDto>? Spokes { get; set; } }

            [GenerateMap(typeof(Node), typeof(NodeDto))]
            [GenerateMap(typeof(Folder), typeof(FolderDto))]
            [GenerateMap(typeof(File), typeof(FileDto))]
            [GenerateMap(typeof(Flat), typeof(FlatDto))]
            [GenerateMap(typeof(Holder), typeof(HolderDto))]
            [GenerateMap(typeof(Basket), typeof(BasketDto))]
            [GenerateMap(typeof(Link), typeof(LinkDto))]
            [GenerateMap(typeof(Stage), typeof(StageDto))]
            [GenerateMap(typeof(Tree), typeof(TreeDto))]
            [GenerateMap(typeof(Dir), typeof(DirDto))]
            [GenerateMap(typeof(Hub), typeof(HubDto))]
            public partial class P { }

            public class Unrelated { }

            public class GeneratedOnlyProfile : Profile
            {
                public GeneratedOnlyProfile() => CreateMap<Unrelated, Unrelated>();
            }

            public class RuntimeProfile : Profile
            {
                public RuntimeProfile() => CreateMap<Node, NodeDto>();
            }

            public static class Probe
            {
                private static readonly IMapper GeneratedOnly = MapperConfiguration
                    .Create(c => c.AddProfile<GeneratedOnlyProfile>()).CreateMapper();

                private static readonly IMapper Runtime = MapperConfiguration
                    .Create(c => c.AddProfile<RuntimeProfile>()).CreateMapper();

                public static Node Chain(int depth)
                {
                    var root = new Node();
                    var last = root;
                    for (var level = 1; level < depth; level++)
                    {
                        last.Next = new Node { V = level };
                        last = last.Next;
                    }

                    return root;
                }

                public static int DepthOf(NodeDto? node)
                {
                    var depth = 0;
                    for (; node != null; node = node.Next)
                        depth++;
                    return depth;
                }

                public static int ThroughMapper(int depth) => DepthOf(GeneratedOnly.Map<Node, NodeDto>(Chain(depth)));

                public static int ThroughPublicMethod(int depth) => DepthOf(P.MapNodeToNodeDto(Chain(depth)));

                public static int ThroughRuntimeMap(int depth) => DepthOf(Runtime.Map<Node, NodeDto>(Chain(depth)));

                public static int OntoExistingDestination(int depth)
                    => DepthOf(GeneratedOnly.Map(Chain(depth), new NodeDto()));

                public static int ThroughInitOnlyMember(int depth)
                    => Length(GeneratedOnly.Map<Link, LinkDto>(ChainOf(depth, () => new Link(), (parent, child) => parent.Next = child)), dto => dto.Next);

                public static int ThroughRequiredMember(int depth)
                    => Length(GeneratedOnly.Map<Stage, StageDto>(ChainOf(depth, () => new Stage(), (parent, child) => parent.Next = child)), dto => dto.Next);

                public static int ThroughListCopy(int depth)
                    => Length(
                        GeneratedOnly.Map<Tree, TreeDto>(ChainOf(depth, () => new Tree(), (parent, child) => parent.Kids = new List<Tree> { child })),
                        dto => dto.Kids?.SingleOrDefault());

                public static int ThroughArrayCopy(int depth)
                    => Length(
                        GeneratedOnly.Map<Dir, DirDto>(ChainOf(depth, () => new Dir(), (parent, child) => parent.Subdirs = new[] { child })),
                        dto => dto.Subdirs?.SingleOrDefault());

                public static int ThroughEnumerableSource(int depth)
                    => Length(
                        GeneratedOnly.Map<Hub, HubDto>(ChainOf(depth, () => new Hub(), (parent, child) => parent.Spokes = new[] { child })),
                        dto => dto.Spokes?.SingleOrDefault());

                private static T ChainOf<T>(int depth, Func<T> create, Action<T, T> link)
                {
                    var root = create();
                    for (var level = 1; level < depth; level++)
                    {
                        var parent = create();
                        link(parent, root);
                        root = parent;
                    }

                    return root;
                }

                private static int Length<T>(T? root, Func<T, T?> next) where T : class
                {
                    var length = 0;
                    for (var node = root; node != null; node = next(node))
                        length++;
                    return length;
                }
            }
        }
        """;

    [Theory]
    [InlineData("Node", "NodeDto")]
    [InlineData("Folder", "FolderDto")]
    [InlineData("File", "FileDto")]
    public void PairOnACycle_ChecksTheStackInBothMethods(string source, string destination)
    {
        var trees = GeneratorTestHelper.RunGenerator(Source).GeneratedTrees;

        TextOf(trees, source, destination, "").Should().Contain(StackCheck);
        TextOf(trees, source, destination, "-Factory").Should().Contain(StackCheck);
    }

    [Theory]
    [InlineData("Flat", "FlatDto")]
    [InlineData("Holder", "HolderDto")]
    [InlineData("Basket", "BasketDto")]
    public void PairOffEveryCycle_ChecksNothing(string source, string destination)
    {
        var trees = GeneratorTestHelper.RunGenerator(Source).GeneratedTrees;

        TextOf(trees, source, destination, "").Should().NotContain(StackCheck);
        TextOf(trees, source, destination, "-Factory").Should().NotContain(StackCheck);
    }

    [Fact]
    public void GeneratedOnlyChainDeeperThanTheStack_ThrowsTheMessageOfTheRuntimePath()
    {
        var assembly = GeneratorTestHelper.CompileAndLoad(Source);

        var generated = ThrownMessage(assembly, "ThroughMapper", TooDeep);
        var runtime = ThrownMessage(assembly, "ThroughRuntimeMap", TooDeep);

        generated.Should().Be(runtime).And.StartWith("Mapping Node to NodeDto stopped:");
    }

    [Fact]
    public void PublicGeneratedMethodOnAChainDeeperThanTheStack_Throws()
    {
        var assembly = GeneratorTestHelper.CompileAndLoad(Source);

        ThrownMessage(assembly, "ThroughPublicMethod", TooDeep).Should().StartWith("Mapping Node to NodeDto stopped:");
    }

    [Theory]
    [InlineData("OntoExistingDestination", "Node", "NodeDto")]
    [InlineData("ThroughInitOnlyMember", "Link", "LinkDto")]
    [InlineData("ThroughRequiredMember", "Stage", "StageDto")]
    [InlineData("ThroughListCopy", "Tree", "TreeDto")]
    [InlineData("ThroughArrayCopy", "Dir", "DirDto")]
    [InlineData("ThroughEnumerableSource", "Hub", "HubDto")]
    public void GeneratedChainDeeperThanTheStackThroughAMemberKind_Throws(string probe, string source, string destination)
    {
        var assembly = GeneratorTestHelper.CompileAndLoad(Source);

        ThrownMessage(assembly, probe, TooDeep).Should().StartWith($"Mapping {source} to {destination} stopped:");
    }

    [Theory]
    [InlineData("ThroughMapper")]
    [InlineData("ThroughPublicMethod")]
    public void GeneratedChainThatFitsInTheStack_MapsEveryLevel(string probe)
    {
        var assembly = GeneratorTestHelper.CompileAndLoad(Source);

        SmallStack.Run(() => assembly.Call<int>("MyApp.Probe", probe, DeepButFitting), StackForUnoptimisedFrames).Should().Be(DeepButFitting);
    }

    private static string ThrownMessage(Assembly assembly, string probe, int depth)
    {
        var act = () => SmallStack.Run(() => assembly.Call<int>("MyApp.Probe", probe, depth));
        return act.Should().Throw<TargetInvocationException>().WithInnerException<DeltaMapperException>().Which.Message;
    }

    private static string TextOf(IEnumerable<SyntaxTree> trees, string source, string destination, string suffix)
        => trees.Single(tree => tree.FilePath.EndsWith($"MyApp.P-MyApp.{source}-MyApp.{destination}{suffix}.g.cs", StringComparison.Ordinal))
            .GetText().ToString();
}
