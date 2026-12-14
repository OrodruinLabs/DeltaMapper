using System.Globalization;
using FluentAssertions;
using Xunit;
using static DeltaMapper.UnitTests.TestMappers;

namespace DeltaMapper.UnitTests;

/// <summary>A child map that is no leaf keeps its hook, sharing and identity when a parent reaches it twice.</summary>
public class LeafChildBoundaryTests
{
    private const string ChildName = "child";
    private const string CycleName = "cycle";
    private const string StampText = "2001-02-03";
    private const int SourceNumber = 21;

    private sealed class Pair<T>
    {
        public T? Left { get; set; }
        public T? Right { get; set; }
    }

    private sealed class PairDto<T>
    {
        public T? Left { get; set; }
        public T? Right { get; set; }
    }

    private sealed class Named
    {
        public string Name { get; set; } = "";
    }

    private sealed class NamedDto
    {
        public string Name { get; set; } = "";
    }

    private sealed class Numbered
    {
        public int Number { get; set; }
    }

    private sealed class NumberedDto
    {
        public int Doubled { get; set; }
    }

    private sealed class Stamped
    {
        public string Born { get; set; } = "";
    }

    private sealed class StampedDto
    {
        public DateTime Born { get; set; }
    }

    private sealed class Node
    {
        public string Name { get; set; } = "";
        public Node? Next { get; set; }
    }

    private sealed class NodeDto
    {
        public string Name { get; set; } = "";
        public NodeDto? Next { get; set; }
    }

    private sealed class Wrapper
    {
        public Named? Inner { get; set; }
    }

    private sealed class WrapperDto
    {
        public NamedDto? Inner { get; set; }
    }

    /// <summary>Counts how often a hook, factory, MapFrom or converter of a test runs.</summary>
    private sealed class Runs
    {
        internal int Count { get; private set; }

        internal T Once<T>(T value)
        {
            Count++;
            return value;
        }
    }

    private static PairDto<TDto> MapPair<T, TDto>(IMapper mapper, Pair<T> pair, bool throughList)
        => throughList
            ? mapper.Map<Pair<T>, PairDto<TDto>>(new[] { pair })[0]
            : mapper.Map<Pair<T>, PairDto<TDto>>(pair);

    private static Pair<T> Sharing<T>(T child) => new() { Left = child, Right = child };

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Map_ChildWithAfterMap_RunsTheHookOnceAndSharesTheDestination(bool throughList)
    {
        var runs = new Runs();
        var mapper = MapperFor(maps =>
        {
            maps.Add<Named, NamedDto>().AfterMap((_, _) => runs.Once(0));
            maps.Add<Pair<Named>, PairDto<NamedDto>>();
        });

        var result = MapPair<Named, NamedDto>(mapper, Sharing(new Named { Name = ChildName }), throughList);

        result.Right.Should().BeSameAs(result.Left);
        result.Left!.Name.Should().Be(ChildName);
        runs.Count.Should().Be(1);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Map_ChildWithConstructUsing_RunsTheFactoryOnceAndSharesTheDestination(bool throughList)
    {
        var runs = new Runs();
        var mapper = MapperFor(maps =>
        {
            maps.Add<Named, NamedDto>().ConstructUsing(source => runs.Once(new NamedDto { Name = source.Name }));
            maps.Add<Pair<Named>, PairDto<NamedDto>>();
        });

        var result = MapPair<Named, NamedDto>(mapper, Sharing(new Named { Name = ChildName }), throughList);

        result.Right.Should().BeSameAs(result.Left);
        result.Left!.Name.Should().Be(ChildName);
        runs.Count.Should().Be(1);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Map_ChildWithMapFrom_RunsTheExpressionOnceAndSharesTheDestination(bool throughList)
    {
        var runs = new Runs();
        var mapper = MapperFor(maps =>
        {
            maps.Add<Numbered, NumberedDto>()
                .ForMember(dto => dto.Doubled, member => member.MapFrom(source => runs.Once(source.Number * 2)));
            maps.Add<Pair<Numbered>, PairDto<NumberedDto>>();
        });

        var result = MapPair<Numbered, NumberedDto>(mapper, Sharing(new Numbered { Number = SourceNumber }), throughList);

        result.Right.Should().BeSameAs(result.Left);
        result.Left!.Doubled.Should().Be(SourceNumber * 2);
        runs.Count.Should().Be(1);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Map_ChildWithAConverterMember_RunsTheConverterOnceAndSharesTheDestination(bool throughList)
    {
        var runs = new Runs();
        var configuration = ConfigurationFor(
            maps =>
            {
                maps.Add<Stamped, StampedDto>();
                maps.Add<Pair<Stamped>, PairDto<StampedDto>>();
            },
            builder => builder.CreateTypeConverter<string, DateTime>(
                text => runs.Once(DateTime.Parse(text, CultureInfo.InvariantCulture))));

        var result = MapPair<Stamped, StampedDto>(
            configuration.CreateMapper(), Sharing(new Stamped { Born = StampText }), throughList);

        result.Right.Should().BeSameAs(result.Left);
        result.Left!.Born.Should().Be(new DateTime(2001, 2, 3));
        runs.Count.Should().Be(1);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Map_ChildOnACycle_SharesTheDestinationAndClosesTheCycle(bool throughList)
    {
        var mapper = MapperFor(maps =>
        {
            maps.Add<Node, NodeDto>();
            maps.Add<Pair<Node>, PairDto<NodeDto>>();
        });
        var first = new Node { Name = ChildName };
        first.Next = new Node { Name = CycleName, Next = first };

        var result = MapPair<Node, NodeDto>(mapper, Sharing(first), throughList);

        result.Right.Should().BeSameAs(result.Left);
        result.Left!.Next!.Name.Should().Be(CycleName);
        result.Left.Next.Next.Should().BeSameAs(result.Left);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Map_ChildWithItsOwnNestedMap_KeepsTheGrandchildShared(bool throughList)
    {
        var mapper = MapperFor(maps =>
        {
            maps.Add<Named, NamedDto>();
            maps.Add<Wrapper, WrapperDto>();
            maps.Add<Pair<Wrapper>, PairDto<WrapperDto>>();
        });
        var grandchild = new Named { Name = ChildName };
        var pair = new Pair<Wrapper> { Left = new Wrapper { Inner = grandchild }, Right = new Wrapper { Inner = grandchild } };

        var result = MapPair<Wrapper, WrapperDto>(mapper, pair, throughList);

        result.Right.Should().NotBeSameAs(result.Left, "the two wrappers are distinct source objects");
        result.Right!.Inner.Should().BeSameAs(result.Left!.Inner);
        result.Left.Inner!.Name.Should().Be(ChildName);
    }
}
