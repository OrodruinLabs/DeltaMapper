using DeltaMapper.Planning;
using DeltaMapper.Runtime;
using FluentAssertions;
using Xunit;

namespace DeltaMapper.UnitTests.Planning;

public class DirectChildCallTests
{
    private static (Type, Type)? ChildPairOf<TSource, TDestination>(Action<MapsProfile> maps, string memberName)
    {
        var plans = PlansFor.Maps(maps);
        var plan = plans[(typeof(TSource), typeof(TDestination))];
        var member = plan.Members.Single(candidate => candidate.Parameter?.Name == memberName || candidate.Property?.Name == memberName);
        var children = InlinableChildren.For(plans.ToDictionary(entry => entry.Key, _ => new CompiledMap()));
        var direct = DirectChildCall.Of(member, children);
        if (direct is { } child)
            TypeMapGraph.ChildMaps(member).Select(edge => edge.Pair).Should()
                .Contain(child.Pair, "a direct call is always an edge of the identity graph");
        return direct?.Pair;
    }

    [Fact]
    public void Of_PlainNestedProperty_IsItsChildMap()
        => ChildPairOf<Holder, HolderDto>(p => { p.Add<Leaf, LeafDto>(); p.Add<Holder, HolderDto>(); }, nameof(HolderDto.Only))
            .Should().Be((typeof(Leaf), typeof(LeafDto)));

    [Fact]
    public void Of_ConstructorParameterOfANestedType_IsNone()
        => ChildPairOf<Holder, HolderRecordDto>(p => { p.Add<Leaf, LeafDto>(); p.Add<Holder, HolderRecordDto>(); }, "Only")
            .Should().BeNull("a constructor parameter takes its value from its resolver");

    [Fact]
    public void Of_ConstructorParameterOfAListOfClasses_IsNone()
        => ChildPairOf<ListHolder, ListHolderRecordDto>(p => { p.Add<Leaf, LeafDto>(); p.Add<ListHolder, ListHolderRecordDto>(); }, "Items")
            .Should().BeNull("a constructor parameter takes its value from its resolver");

    [Fact]
    public void Of_ListPropertyOfClasses_IsTheElementMap()
        => ChildPairOf<ListHolder, ListHolderDto>(p => { p.Add<Leaf, LeafDto>(); p.Add<ListHolder, ListHolderDto>(); }, nameof(ListHolderDto.Items))
            .Should().Be((typeof(Leaf), typeof(LeafDto)));

    [Fact]
    public void Of_ListPropertyOfStructs_IsNone()
        => ChildPairOf<MarkedList, MarkedListDto>(p => { p.Add<Mark, MarkDto>(); p.Add<MarkedList, MarkedListDto>(); }, nameof(MarkedListDto.Marks))
            .Should().BeNull("a struct element is left to the resolver, which reports a null one");

    [Fact]
    public void Of_ListPropertyCopiedAsItIs_IsNone()
        => ChildPairOf<NameList, NameListDto>(p => p.Add<NameList, NameListDto>(), nameof(NameListDto.Names))
            .Should().BeNull("a list of strings calls no child map");

    private sealed class Leaf { public string Name { get; set; } = ""; }

    private sealed class LeafDto { public string Name { get; set; } = ""; }

    private sealed class Holder { public Leaf? Only { get; set; } }

    private sealed class HolderDto { public LeafDto? Only { get; set; } }

    private sealed record HolderRecordDto(LeafDto? Only);

    private sealed class ListHolder { public List<Leaf> Items { get; set; } = []; }

    private sealed class ListHolderDto { public List<LeafDto> Items { get; set; } = []; }

    private sealed record ListHolderRecordDto(List<LeafDto> Items);

    private struct Mark { public int Id { get; set; } }

    private sealed class MarkDto { public int Id { get; set; } }

    private sealed class MarkedList { public List<Mark> Marks { get; set; } = []; }

    private sealed class MarkedListDto { public List<MarkDto> Marks { get; set; } = []; }

    private sealed class NameList { public List<string> Names { get; set; } = []; }

    private sealed class NameListDto { public List<string> Names { get; set; } = []; }
}
