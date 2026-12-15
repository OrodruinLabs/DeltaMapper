using DeltaMapper.Middleware;
using DeltaMapper.Runtime;
using FluentAssertions;
using Xunit;

namespace DeltaMapper.UnitTests;

/// <summary>A graph nested deeper than the stack allows ends in a DeltaMapperException, not a crash.</summary>
public class DeepGraphTests
{
    private const int TooDeep = 100_000;
    private const int DeepButFitting = 10_000;
    private const int DeepEnoughToDiff = 2_000;
    private const int StackForDeepDiff = 4 * SmallStack.OneMegabyte;

    // A 2 MB thread leaves room for 10,000 levels on every runner, so the case shows that no cap applies.
    private const int StackForFittingChain = 2 * SmallStack.OneMegabyte;

    private const string DeepMessage =
        "stopped: the object graph is nested too deeply for the stack left on this thread. " +
        "Ignore the member that leads deeper, or map on a thread with a larger stack.";

    public class Node { public int V { get; set; } public Node? Next { get; set; } }

    public class NodeDto { public int V { get; set; } public NodeDto? Next { get; set; } }

    public class Hop { public int V { get; set; } public Hop? Next { get; set; } }

    public class HopDto { public int V { get; set; } public HopDto? Onward { get; set; } }

    public record RecordNode(int V, RecordNode? Next);

    public record RecordNodeDto(int V, RecordNodeDto? Next);

    public interface IBranch { int V { get; } IBranch? Next { get; } }

    public class Branch : IBranch
    {
        public int V { get; set; }
        public IBranch? Next { get; set; }
    }

    public class BranchDto { public int V { get; set; } public BranchDto? Next { get; set; } }

    public class DictionaryNode { public Dictionary<string, DictionaryNode>? Children { get; set; } }

    public class DictionaryNodeDto { public Dictionary<string, DictionaryNodeDto>? Children { get; set; } }

    public class Link { public Link? BoxNext { get; set; } }

    public class LinkDto { public Box? Box { get; set; } }

    public class Box { public LinkDto? Next { get; set; } }

    private sealed class DeepProfile : Profile
    {
        public DeepProfile()
        {
            CreateMap<Node, NodeDto>();
            CreateMap<RecordNode, RecordNodeDto>();
            CreateMap<Branch, BranchDto>();
            CreateMap<Link, LinkDto>();
            CreateMap<DictionaryNode, DictionaryNodeDto>();
        }
    }

    private static IMapper Mapper() => MapperConfiguration.Create(c => c.AddProfile<DeepProfile>()).CreateMapper();

    private static Node ChainOf(int depth)
    {
        var root = new Node { V = 0 };
        var last = root;
        for (var level = 1; level < depth; level++)
        {
            last.Next = new Node { V = level };
            last = last.Next;
        }

        return root;
    }

    private static int DepthOf(NodeDto? node)
    {
        var depth = 0;
        for (; node != null; node = node.Next)
            depth++;
        return depth;
    }

    private static string MessageFor(string source, string destination) => $"Mapping {source} to {destination} {DeepMessage}";

    [Fact]
    public void Map_ChainDeeperThanTheStack_ThrowsNamingTheTypes()
    {
        var mapper = Mapper();
        var chain = ChainOf(TooDeep);

        var act = () => SmallStack.Run(() => mapper.Map<Node, NodeDto>(chain));

        act.Should().Throw<DeltaMapperException>().WithMessage(MessageFor("Node", "NodeDto"));
    }

    [Fact]
    public void Map_ChainBuiltByConstructorsDeeperThanTheStack_Throws()
    {
        var mapper = Mapper();
        RecordNode? chain = null;
        for (var level = 0; level < TooDeep; level++)
            chain = new RecordNode(level, chain);

        var act = () => SmallStack.Run(() => mapper.Map<RecordNode, RecordNodeDto>(chain!));

        act.Should().Throw<DeltaMapperException>().WithMessage(MessageFor("RecordNode", "RecordNodeDto"));
    }

    [Fact]
    public void Map_ChainTypedAsAnInterfaceDeeperThanTheStack_Throws()
    {
        var mapper = Mapper();
        var chain = new Branch();
        for (var level = 0; level < TooDeep; level++)
            chain = new Branch { Next = chain };

        var act = () => SmallStack.Run(() => mapper.Map<Branch, BranchDto>(chain));

        act.Should().Throw<DeltaMapperException>().WithMessage(MessageFor("Branch", "BranchDto"));
    }

    [Fact]
    public void Map_ChainThroughDictionaryValuesDeeperThanTheStack_Throws()
    {
        var mapper = Mapper();
        var chain = new DictionaryNode();
        for (var level = 0; level < TooDeep; level++)
            chain = new DictionaryNode { Children = new Dictionary<string, DictionaryNode> { ["child"] = chain } };

        var act = () => SmallStack.Run(() => mapper.Map<DictionaryNode, DictionaryNodeDto>(chain));

        act.Should().Throw<DeltaMapperException>().WithMessage(MessageFor("DictionaryNode", "DictionaryNodeDto"));
    }

    [Fact]
    public void Map_ChainMappedBackThroughTheMapperUnderMiddleware_ThrowsAtTheDispatch()
    {
        IMapper? mapper = null;
        mapper = MapperConfiguration
            .Create(c => c.AddProfile(new MappedBackProfile(() => mapper!)).Use<PassThrough>())
            .CreateMapper();
        var chain = ChainOf(TooDeep);

        var act = () => SmallStack.Run(() => mapper.Map<Node, NodeDto>(chain));

        act.Should().Throw<DeltaMapperException>().WithMessage(MessageFor("Node", "NodeDto"));
    }

    [Theory]
    [InlineData(CodeThatMapsBack.MapFrom)]
    [InlineData(CodeThatMapsBack.BeforeMap)]
    [InlineData(CodeThatMapsBack.AfterMap)]
    [InlineData(CodeThatMapsBack.ConstructUsing)]
    [InlineData(CodeThatMapsBack.Condition)]
    public void Map_ChainMappedBackThroughTheMapperWithoutMiddleware_Throws(CodeThatMapsBack code)
    {
        IMapper? mapper = null;
        mapper = MapperConfiguration.Create(c => c.AddProfile(new HookedProfile(() => mapper!, code))).CreateMapper();
        var chain = new Hop();
        for (var level = 0; level < TooDeep; level++)
            chain = new Hop { Next = chain };

        var act = () => SmallStack.Run(() => mapper.Map<Hop, HopDto>(chain));

        act.Should().Throw<DeltaMapperException>().WithMessage(MessageFor("Hop", "HopDto"));
    }

    [Fact]
    public void Map_ChainMappedBackThroughATypeConverterWithoutMiddleware_Throws()
    {
        IMapper? mapper = null;
        mapper = MapperConfiguration
            .Create(c => c.AddProfile<DeepProfile>().CreateTypeConverter<Node, NodeDto>(node => mapper!.Map<Node, NodeDto>(node)))
            .CreateMapper();
        var chain = ChainOf(TooDeep);

        var act = () => SmallStack.Run(() => mapper.Map<Node, NodeDto>(chain));

        act.Should().Throw<DeltaMapperException>().WithMessage(MessageFor("Node", "NodeDto"));
    }

    /// <summary>A map whose next link is mapped by the mapper itself, which the plan cannot see as a cycle.</summary>
    private sealed class MappedBackProfile : Profile
    {
        public MappedBackProfile(Func<IMapper> mapper) => CreateMap<Node, NodeDto>().ForMember(
            d => d.Next,
            o => o.MapFrom(s => s.Next == null ? null : mapper().Map<Node, NodeDto>(s.Next)));
    }

    public enum CodeThatMapsBack { MapFrom, BeforeMap, AfterMap, ConstructUsing, Condition }

    /// <summary>Hop to HopDto shares no member that leads deeper, so only the code below maps the next hop.</summary>
    /// <remarks>Condition guards V, the one mapped member: a Condition on an unmapped member never runs.</remarks>
    private sealed class HookedProfile : Profile
    {
        public HookedProfile(Func<IMapper> mapper, CodeThatMapsBack code)
        {
            Func<Hop, HopDto?> onward = hop => hop.Next == null ? null : mapper().Map<Hop, HopDto>(hop.Next);
            var map = CreateMap<Hop, HopDto>();
            switch (code)
            {
                case CodeThatMapsBack.MapFrom:
                    map.ForMember(d => d.Onward, o => o.MapFrom(s => onward(s)));
                    break;
                case CodeThatMapsBack.BeforeMap:
                    map.BeforeMap((s, d) => d.Onward = onward(s));
                    break;
                case CodeThatMapsBack.AfterMap:
                    map.AfterMap((s, d) => d.Onward = onward(s));
                    break;
                case CodeThatMapsBack.ConstructUsing:
                    map.ConstructUsing(s => new HopDto { Onward = onward(s) });
                    break;
                case CodeThatMapsBack.Condition:
                    map.ForMember(d => d.V, o => o.Condition(s => onward(s) != null));
                    break;
            }
        }
    }

    private sealed class PassThrough : IMappingMiddleware
    {
        public object Map(object source, Type destType, MapperContext ctx, Func<object> next) => next();
    }

    [Fact]
    public void Map_ChainMappedBackThroughTheConverterOfAPart_Throws()
    {
        IMapper? mapper = null;
        mapper = MapperConfiguration.Create(c => c.AddProfile<DeepProfile>().ConvertSimpleTypes()
            .CreateTypeConverter<Link, LinkDto>(link => mapper!.Map<Link, LinkDto>(link))).CreateMapper();
        var chain = new Link();
        for (var level = 1; level < TooDeep; level++)
            chain = new Link { BoxNext = chain };

        var act = () => SmallStack.Run(() => mapper.Map<Link, LinkDto>(chain));

        act.Should().Throw<DeltaMapperException>().WithMessage(MessageFor(nameof(Link), nameof(LinkDto)));
    }

    [Fact]
    public void Map_ChainThatFitsInTheStack_MapsEveryLevel()
    {
        var mapper = Mapper();
        var chain = ChainOf(DeepButFitting);

        var mapped = SmallStack.Run(() => mapper.Map<Node, NodeDto>(chain), StackForFittingChain);

        DepthOf(mapped).Should().Be(DeepButFitting);
    }

    [Fact]
    public void Patch_ChainsDeeperThanTheStack_ThrowsNamingTheTypeAndTheBranch()
    {
        var mapper = SharedLinkMapper();
        var source = ChainOf(TooDeep);
        var destination = ChainOf(TooDeep);

        var act = () => SmallStack.Run(() => mapper.Patch(source, destination));

        act.Should().Throw<DeltaMapperException>().WithMessage($"Comparing Node member 'Next' {DeepMessage}");
    }

    [Fact]
    public void Patch_ChainsThatFitInTheStack_ReportTheChangeAtTheBottom()
    {
        var mapper = SharedLinkMapper();
        var source = ChainOf(DeepEnoughToDiff);
        var destination = ChainOf(DeepEnoughToDiff);
        LastOf(source).V = -1;

        var diff = SmallStack.Run(() => mapper.Patch(source, destination), StackForDeepDiff);

        var path = string.Join('.', Enumerable.Repeat("Next", DeepEnoughToDiff - 1)) + ".V";
        diff.Changes.Should().Equal(new PropertyChange(path, DeepEnoughToDiff - 1, -1, ChangeKind.Modified));
    }

    /// <summary>A map that copies the next link by reference: the map is shallow and only the diff goes deep.</summary>
    private static IMapper SharedLinkMapper() => MapperConfiguration
        .Create(c => c.AddProfile<SharedLinkProfile>())
        .CreateMapper();

    private static Node LastOf(Node node)
    {
        while (node.Next != null)
            node = node.Next;
        return node;
    }

    private sealed class SharedLinkProfile : Profile
    {
        public SharedLinkProfile() => CreateMap<Node, Node>().ForMember(d => d.Next, o => o.MapFrom(s => s.Next));
    }
}
