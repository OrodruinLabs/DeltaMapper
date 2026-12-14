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
    public void Map_FlatPair_AllocatesOnlyTheDestinationAndTheContext()
    {
        var config = ConfigurationFor(p => p.Add<StringSource, StringDestination>());
        var mapper = config.CreateMapper();
        var source = new StringSource { First = "a", Second = "b", Third = "c" };

        var mapped = AllocationMeter.BytesPerCall(() => mapper.Map<StringSource, StringDestination>(source));
        var expected = AllocationMeter.BytesPerCall(() => new StringDestination { First = source.First, Second = source.Second, Third = source.Third })
            + AllocationMeter.BytesPerCall(() => new MapperContext(config));

        mapped.Should().BeLessThanOrEqualTo(expected, "a pair no other map can reach again keeps no identity table");
    }

    [Fact]
    public void Map_NestedMemberReachedOnce_AllocatesOnlyTheDestinationsAndTheContext()
    {
        var config = ConfigurationFor(p => { p.Add<Line, LineDto>(); p.Add<NestedOrder, NestedOrderDto>(); });
        var mapper = config.CreateMapper();
        var order = new NestedOrder { Main = new Line { Id = 1, Label = "a" } };

        var mapped = AllocationMeter.BytesPerCall(() => mapper.Map<NestedOrder, NestedOrderDto>(order));
        var expected = AllocationMeter.BytesPerCall(() => new NestedOrderDto { Main = new LineDto { Id = order.Main.Id, Label = order.Main.Label } })
            + AllocationMeter.BytesPerCall(() => new MapperContext(config));

        mapped.Should().BeLessThanOrEqualTo(expected, "a child reached by one member keeps no identity table and boxes no value");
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

    private const int PiecesInBasket = 10;

    private static readonly MapperConfiguration EmptyConfiguration = new();

    private static BasketDto HandWritten(Basket basket)
    {
        var pieces = new List<PieceDto>(basket.Pieces.Count);
        foreach (var piece in basket.Pieces)
            pieces.Add(new PieceDto { Id = piece.Id, Label = piece.Label });
        return new BasketDto { Id = basket.Id, Pieces = pieces };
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

    private sealed class IntSource { public int First { get; set; } public int Second { get; set; } public int Third { get; set; } }

    private sealed class IntDestination { public int First { get; set; } public int Second { get; set; } public int Third { get; set; } }

    private sealed class StringSource { public string First { get; set; } = ""; public string Second { get; set; } = ""; public string Third { get; set; } = ""; }

    private sealed class StringDestination { public string First { get; set; } = ""; public string Second { get; set; } = ""; public string Third { get; set; } = ""; }
}
