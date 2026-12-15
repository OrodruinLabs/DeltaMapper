using DeltaMapper.Runtime;
using FluentAssertions;
using Xunit;
using static DeltaMapper.UnitTests.TestMappers;

namespace DeltaMapper.UnitTests;

public class RuntimeAllocationTests
{
    [Fact]
    public void Map_IntMembers_AllocateNoMoreOverAHandWrittenMapThanStringMembers()
    {
        var intOverhead = OverheadOverHandWritten(
            new IntSource { First = 1, Second = 2, Third = 3 },
            s => new IntDestination { First = s.First, Second = s.Second, Third = s.Third });
        var stringOverhead = OverheadOverHandWritten(
            new StringSource { First = "a", Second = "b", Third = "c" },
            s => new StringDestination { First = s.First, Second = s.Second, Third = s.Third });

        intOverhead.Should().Be(stringOverhead, "a Direct member copies its value without boxing it");
    }

    [Fact]
    public void Map_FlatPair_AllocatesOnlyTheDestination()
    {
        var config = ConfigurationFor(p => p.Add<StringSource, StringDestination>());
        var mapper = config.CreateMapper();
        var source = new StringSource { First = "a", Second = "b", Third = "c" };

        var mapped = AllocationMeter.BytesPerCall(() => mapper.Map<StringSource, StringDestination>(source));
        var expected = AllocationMeter.BytesPerCall(() => new StringDestination { First = source.First, Second = source.Second, Third = source.Third });

        mapped.Should().BeLessThanOrEqualTo(expected, "a pair that keeps no identity state runs on a shared read-only context");
    }

    [Fact]
    public void Map_FlatPairOnAProviderBoundMapper_AllocatesOnlyTheDestination()
    {
        var config = ConfigurationFor(p => p.Add<StringSource, StringDestination>());
        var mapper = config.CreateMapper(new FixedServiceProvider());
        var source = new StringSource { First = "a", Second = "b", Third = "c" };

        var mapped = AllocationMeter.BytesPerCall(() => mapper.Map<StringSource, StringDestination>(source));
        var expected = AllocationMeter.BytesPerCall(() => new StringDestination { First = source.First, Second = source.Second, Third = source.Third });

        mapped.Should().BeLessThanOrEqualTo(expected, "a provider costs a map that reads no service nothing");
    }

    [Fact]
    public void CreateMapperWithProvider_NoResolvers_AllocatesAsCreateMapper()
    {
        var config = ConfigurationFor(p => { p.Add<Piece, PieceDto>(); p.Add<Basket, BasketDto>(); });
        var plain = config.CreateMapper();
        var bound = config.CreateMapper(new FixedServiceProvider());
        var basket = new Basket { Id = 1, Pieces = [.. Enumerable.Range(1, PiecesInBasket).Select(i => new Piece { Id = i, Label = "Piece " + i })] };
        Basket[] baskets = [basket];

        AllocationMeter.BytesPerCall(() => bound.Map<Basket, BasketDto>(basket))
            .Should().BeLessThanOrEqualTo(AllocationMeter.BytesPerCall(() => plain.Map<Basket, BasketDto>(basket)),
                "a map call with no resolver keeps the context of a mapper with no provider");
        AllocationMeter.BytesPerCall(() => bound.Map<Basket, BasketDto>(baskets))
            .Should().BeLessThanOrEqualTo(AllocationMeter.BytesPerCall(() => plain.Map<Basket, BasketDto>(baskets)),
                "a list call with no resolver keeps the context of a mapper with no provider");
    }

    [Fact]
    public void Map_NestedMemberReachedOnce_AllocatesOnlyTheDestinations()
    {
        var config = ConfigurationFor(p => { p.Add<Line, LineDto>(); p.Add<NestedOrder, NestedOrderDto>(); });
        var mapper = config.CreateMapper();
        var order = new NestedOrder { Main = new Line { Id = 1, Label = "a" } };

        var mapped = AllocationMeter.BytesPerCall(() => mapper.Map<NestedOrder, NestedOrderDto>(order));
        var expected = AllocationMeter.BytesPerCall(() => new NestedOrderDto { Main = new LineDto { Id = order.Main.Id, Label = order.Main.Label } });

        mapped.Should().BeLessThanOrEqualTo(expected, "a child reached by one member keeps no identity state and boxes no value");
    }

    [Fact]
    public void Map_CollectionMember_AllocatesOnlyTheDestinationsTheListAndTheContext()
    {
        var mapper = MapperFor(p => { p.Add<Line, LineDto>(); p.Add<ListedOrder, ListedOrderDto>(); });
        var order = new ListedOrder { Lines = [new Line { Id = 1, Label = "a" }, new Line { Id = 2, Label = "b" }] };
        object[] listedChildren = [.. order.Lines];

        var mapped = AllocationMeter.BytesPerCall(() => mapper.Map<ListedOrder, ListedOrderDto>(order));
        var expected = AllocationMeter.BytesPerCall(() => HandWritten(order))
            + AllocationMeter.BytesPerCall(() => ContextWithRegistrations(order, listedChildren));

        mapped.Should().BeLessThanOrEqualTo(expected, "a collection member loops over typed elements, with no buffer or enumerator");
    }

    [Fact]
    public void Map_ListMemberOfTenElementsReachedOnlyThroughThatList_AllocatesOnlyTheObjectsTheListAndTheContext()
    {
        var config = ConfigurationFor(p => { p.Add<Piece, PieceDto>(); p.Add<Basket, BasketDto>(); });
        var mapper = config.CreateMapper();
        var basket = new Basket { Id = 1, Pieces = [.. Enumerable.Range(1, PiecesInBasket).Select(i => new Piece { Id = i, Label = "Piece " + i })] };

        var mapped = AllocationMeter.BytesPerCall(() => mapper.Map<Basket, BasketDto>(basket));
        var expected = AllocationMeter.BytesPerCall(() => HandWritten(basket))
            + AllocationMeter.BytesPerCall(() => new MapperContext(config));

        mapped.Should().BeLessThanOrEqualTo(expected, "elements that can repeat only within their own list need no identity table");
    }

    [Fact]
    public void Map_StructSourceWhoseDestinationRepeatsInAList_AllocatesNoMoreThanWhenNothingRepeats()
    {
        var repeating = MapperFor(p => { p.Add<Dot, DotDto>(); p.Add<Trail, TrailDto>(); });
        var alone = MapperFor(p => p.Add<Dot, DotDto>());
        var dot = new Dot { X = 1 };

        var mapped = AllocationMeter.BytesPerCall(() => repeating.Map<Dot, DotDto>(dot));
        var expected = AllocationMeter.BytesPerCall(() => alone.Map<Dot, DotDto>(dot));

        mapped.Should().BeLessThanOrEqualTo(expected, "a boxed struct cannot be found again, so no context records it unless it tracks all");
    }

    [Fact]
    public void Map_SelfReferencingTree_AllocatesOnlyTheObjectsTheListsTheContextAndOneTrackerEntryPerNode()
    {
        var mapper = MapperFor(p => p.Add<ListTreeNode, ListTreeNodeDto>());
        var tree = BuildTree(TreeDepth);
        var descendants = AllNodes(tree).Skip(1).ToArray<object>();

        var mapped = AllocationMeter.BytesPerCall(() => mapper.Map<ListTreeNode, ListTreeNodeDto>(tree));
        var expected = AllocationMeter.BytesPerCall(() => HandWritten(tree))
            + AllocationMeter.BytesPerCall(() => ContextWithRegistrations(tree, descendants));

        mapped.Should().BeLessThanOrEqualTo(expected + OneOffAllocationBytes, "a list of a cycle's own type loops over typed elements, with no buffer or enumerator");
    }

    [Fact]
    public void Map_FuncConverterMember_AllocatesAsAHandWrittenMapCallingTheFunc()
    {
        Func<string, Caption> convert = static text => new Caption(text);
        var config = ConfigurationFor(p => p.Add<CaptionSource, CaptionDestination>(), cfg => cfg.CreateTypeConverter(convert));
        var mapper = config.CreateMapper();
        var source = new CaptionSource { Text = "a" };

        var mapped = AllocationMeter.BytesPerCall(() => mapper.Map<CaptionSource, CaptionDestination>(source));
        var expected = AllocationMeter.BytesPerCall(() => new CaptionDestination { Text = convert(source.Text) });

        mapped.Should().BeLessThanOrEqualTo(expected + OneOffAllocationBytes, "a Func converter adds no per-call allocation");
    }

    private const int PiecesInBasket = 10;

    /// <summary>AllocationMeter floors each average, and 8 B is below the smallest heap object.</summary>
    private const long OneOffAllocationBytes = 8;

    private const int TreeDepth = 2;
    private const int TreeFanOut = 3;

    private static readonly MapperConfiguration EmptyConfiguration = new();

    private static BasketDto HandWritten(Basket basket)
    {
        var pieces = new List<PieceDto>(basket.Pieces.Count);
        foreach (var piece in basket.Pieces)
            pieces.Add(new PieceDto { Id = piece.Id, Label = piece.Label });
        return new BasketDto { Id = basket.Id, Pieces = pieces };
    }

    private static ListTreeNode BuildTree(int depth) => new()
    {
        Id = depth,
        Children = depth == 0 ? [] : [.. Enumerable.Range(0, TreeFanOut).Select(_ => BuildTree(depth - 1))],
    };

    private static List<ListTreeNode> AllNodes(ListTreeNode root)
        => [root, .. root.Children.SelectMany(AllNodes)];

    private static ListTreeNodeDto HandWritten(ListTreeNode node)
    {
        var children = new List<ListTreeNodeDto>(node.Children.Count);
        foreach (var child in node.Children)
            children.Add(HandWritten(child));
        return new ListTreeNodeDto { Id = node.Id, Children = children };
    }

    private static ListedOrderDto HandWritten(ListedOrder order)
    {
        var lines = new List<LineDto>(order.Lines.Count);
        foreach (var line in order.Lines)
            lines.Add(new LineDto { Id = line.Id, Label = line.Label });
        return new ListedOrderDto { Lines = lines };
    }

    private static MapperContext ContextWithRegistrations(object parent, object[] children)
    {
        var ctx = new MapperContext(EmptyConfiguration);
        ctx.Register(parent, parent.GetType(), parent);
        foreach (var child in children)
            ctx.Register(child, child.GetType(), child);
        return ctx;
    }

    private sealed class Line { public int Id { get; set; } public string Label { get; set; } = ""; }

    private sealed class LineDto { public int Id { get; set; } public string Label { get; set; } = ""; }

    private sealed class NestedOrder { public Line Main { get; set; } = new(); }

    private sealed class NestedOrderDto { public LineDto? Main { get; set; } }

    private sealed class ListedOrder { public List<Line> Lines { get; set; } = []; }

    private sealed class ListedOrderDto { public List<LineDto>? Lines { get; set; } }

    private sealed class Piece { public int Id { get; set; } public string Label { get; set; } = ""; }

    private sealed class PieceDto { public int Id { get; set; } public string Label { get; set; } = ""; }

    private sealed class Basket { public int Id { get; set; } public List<Piece> Pieces { get; set; } = []; }

    private sealed class BasketDto { public int Id { get; set; } public List<PieceDto>? Pieces { get; set; } }

    private sealed class ListTreeNode { public int Id { get; set; } public List<ListTreeNode> Children { get; set; } = []; }

    private sealed class ListTreeNodeDto { public int Id { get; set; } public List<ListTreeNodeDto>? Children { get; set; } }

    private struct Dot { public int X { get; set; } }

    private sealed class DotDto { public int X { get; set; } }

    private sealed class Trail { public List<Dot> Dots { get; set; } = []; }

    private sealed class TrailDto { public List<DotDto>? Dots { get; set; } }

    /// <summary>The bytes one runtime Map allocates beyond a hand-written map of the same pair.</summary>
    private static long OverheadOverHandWritten<TSource, TDestination>(TSource source, Func<TSource, TDestination> handWritten)
        where TSource : class
        where TDestination : class
    {
        var mapper = MapperFor(p => p.Add<TSource, TDestination>());

        var mapped = AllocationMeter.BytesPerCall(() => mapper.Map<TSource, TDestination>(source));
        var written = AllocationMeter.BytesPerCall(() => handWritten(source));

        return mapped - written;
    }

    private sealed class CaptionSource { public string Text { get; set; } = ""; }

    private sealed record Caption(string Value);

    private sealed class CaptionDestination { public Caption? Text { get; set; } }

    private sealed class IntSource { public int First { get; set; } public int Second { get; set; } public int Third { get; set; } }

    private sealed class IntDestination { public int First { get; set; } public int Second { get; set; } public int Third { get; set; } }

    private sealed class StringSource { public string First { get; set; } = ""; public string Second { get; set; } = ""; public string Third { get; set; } = ""; }

    private sealed class StringDestination { public string First { get; set; } = ""; public string Second { get; set; } = ""; public string Third { get; set; } = ""; }
}
