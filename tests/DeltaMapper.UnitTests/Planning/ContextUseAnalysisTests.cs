using DeltaMapper.Planning;
using DeltaMapper.Runtime;
using FluentAssertions;
using Xunit;

namespace DeltaMapper.UnitTests.Planning;

public class ContextUseAnalysisTests
{
    private static bool UsesContext<TSource, TDestination>(Action<MapsProfile> maps)
        => UsesContext<TSource, TDestination>(PlansFor.Maps(maps), canCallChildrenDirectly: true);

    private static bool UsesContext<TSource, TDestination>(Dictionary<(Type, Type), TypeMapPlan> plans, bool canCallChildrenDirectly)
    {
        var compiled = plans.ToDictionary(plan => plan.Key, _ => new CompiledMap());
        var children = canCallChildrenDirectly ? InlinableChildren.For(compiled) : InlinableChildren.None;
        return ContextUseAnalysis.For(plans, children, IdentityAnalysis.For(plans, children))
            .Uses(typeof(TSource), typeof(TDestination));
    }

    private static void AddHolderMaps(MapsProfile p)
    {
        p.Add<Leaf, LeafDto>();
        p.Add<Holder, HolderDto>();
    }

    // ── Maps that keep no state in the call's context ───────────────────────

    [Fact]
    public void Uses_FlatPair_IsFalse()
        => UsesContext<Leaf, LeafDto>(p => p.Add<Leaf, LeafDto>()).Should().BeFalse();

    [Fact]
    public void Uses_PairWithOneNestedMemberReachedOnce_IsFalse()
        => UsesContext<Holder, HolderDto>(AddHolderMaps).Should().BeFalse();

    [Fact]
    public void Uses_PairWithHooksThatTakeNoContext_IsFalse()
        => UsesContext<Leaf, LeafDto>(p => p.Add<Leaf, LeafDto>().BeforeMap((s, d) => { }).AfterMap((s, d) => { }))
            .Should().BeFalse();

    [Fact]
    public void Uses_ConstructorPairOutsideAnyCycle_IsFalse()
        => UsesContext<Leaf, LeafRecordDto>(p => p.Add<Leaf, LeafRecordDto>()).Should().BeFalse();

    // ── Maps that write to the call's context ───────────────────────────────

    [Fact]
    public void Uses_PairThatRecordsItsDestinationAlways_IsTrue()
        => UsesContext<SelfLink, SelfLinkDto>(p => p.Add<SelfLink, SelfLinkDto>()).Should().BeTrue();

    private static void AddRingMaps(MapsProfile p)
    {
        p.Add<RingA, RingADto>();
        p.Add<RingB, RingBDto>();
    }

    [Fact]
    public void Uses_FirstPairOfAMutualPropertyCycle_IsTrue()
        => UsesContext<RingA, RingADto>(AddRingMaps).Should().BeTrue();

    [Fact]
    public void Uses_SecondPairOfAMutualPropertyCycle_IsTrue()
        => UsesContext<RingB, RingBDto>(AddRingMaps).Should().BeTrue();

    [Fact]
    public void Uses_PairThatHoldsAListOfItself_IsTrue()
        => UsesContext<SelfList, SelfListDto>(p => p.Add<SelfList, SelfListDto>()).Should().BeTrue();

    [Fact]
    public void Uses_PairWhoseChildIsOnAPropertyCycle_IsTrue()
        => UsesContext<RingEntry, RingEntryDto>(p => { AddRingMaps(p); p.Add<RingEntry, RingEntryDto>(); })
            .Should().BeTrue();

    [Fact]
    public void Uses_PairWhoseChildRecordsItsDestinationAlways_IsTrue()
        => UsesContext<TwoMemberHolder, TwoMemberHolderDto>(p => { p.Add<Leaf, LeafDto>(); p.Add<TwoMemberHolder, TwoMemberHolderDto>(); })
            .Should().BeTrue();

    [Fact]
    public void Uses_PairWhoseChildIsFurtherDownARecordingPair_IsTrue()
        => UsesContext<Shelf, ShelfDto>(p => { p.Add<Tag, TagDto>(); p.Add<Crate, CrateDto>(); p.Add<Shelf, ShelfDto>(); })
            .Should().BeTrue();

    [Fact]
    public void Uses_ConstructorPairOnACycle_IsTrue()
        => UsesContext<RingRecord, RingRecordDto>(p => { p.Add<RingRecord, RingRecordDto>(); p.Add<RingBack, RingBackDto>(); })
            .Should().BeTrue("a constructor type on a cycle marks its source while its arguments are read");

    [Fact]
    public void Uses_PairWhoseListElementRepeatsOnlyInThatList_IsTrue()
        => UsesContext<ListHolder, ListHolderDto>(p => { p.Add<Leaf, LeafDto>(); p.Add<ListHolder, ListHolderDto>(); })
            .Should().BeTrue("a list longer than the scanned length records each element in the context");

    // ── Maps whose child runs through a resolver, which hands the context on ─

    [Fact]
    public void Uses_PairWhoseNestedChildHasNoMap_IsTrue()
        => UsesContext<Holder, HolderDto>(p => p.Add<Holder, HolderDto>()).Should().BeTrue();

    [Fact]
    public void Uses_PairWhoseChildrenCannotBeCalledDirectly_IsTrue()
        => UsesContext<Holder, HolderDto>(PlansFor.Maps(AddHolderMaps), canCallChildrenDirectly: false)
            .Should().BeTrue("a child run through the registry is not known to leave the context alone");

    [Fact]
    public void Uses_PairWhoseNestedMemberHasACondition_IsTrue()
        => UsesContext<Holder, HolderDto>(p =>
        {
            p.Add<Leaf, LeafDto>();
            p.Add<Holder, HolderDto>().ForMember(d => d.Only, o => o.Condition(s => s.Only != null));
        }).Should().BeTrue();

    [Fact]
    public void Uses_PairWhoseNestedMemberHasANullSubstitute_IsTrue()
        => UsesContext<Holder, HolderDto>(p =>
        {
            p.Add<Leaf, LeafDto>();
            p.Add<Holder, HolderDto>().ForMember(d => d.Only, o => o.NullSubstitute(new LeafDto()));
        }).Should().BeTrue();

    [Fact]
    public void Uses_PairWhoseNestedMemberComesFromAnIncludedMember_IsTrue()
        => UsesContext<IncludingHolder, IncludingHolderDto>(p =>
        {
            p.Add<Leaf, LeafDto>();
            p.Add<IncludingHolder, IncludingHolderDto>().IncludeMembers(s => s.Body);
        }).Should().BeTrue();

    [Fact]
    public void Uses_PairWithADictionaryOfChildren_IsTrue()
        => UsesContext<DictionaryHolder, DictionaryHolderDto>(p => { p.Add<Leaf, LeafDto>(); p.Add<DictionaryHolder, DictionaryHolderDto>(); })
            .Should().BeTrue();

    [Fact]
    public void Uses_PairWhoseConstructorParameterIsANestedChild_IsTrue()
        => UsesContext<Holder, HolderRecordDto>(p => { p.Add<Leaf, LeafDto>(); p.Add<Holder, HolderRecordDto>(); })
            .Should().BeTrue("a constructor parameter runs through its resolver, which hands the context to the child");

    [Fact]
    public void Uses_PairWhoseConstructorParameterIsAListOfChildren_IsTrue()
        => UsesContext<ListHolder, ListHolderRecordDto>(p => { p.Add<Leaf, LeafDto>(); p.Add<ListHolder, ListHolderRecordDto>(); })
            .Should().BeTrue("a constructor parameter runs through its resolver, which hands the context to each element");

    [Fact]
    public void Uses_PairWhoseMemberIsAnInterfaceMappedByInstance_IsTrue()
        => UsesContext<Visit, VisitDto>(p => { p.Add<Place, PlaceDto>(); p.Add<Visit, VisitDto>(); })
            .Should().BeTrue("an interface member picks the map of the instance at run time");

    [Fact]
    public void Uses_PairWhoseListHoldsInterfaceElements_IsTrue()
        => UsesContext<Tour, TourDto>(p => { p.Add<Place, PlaceDto>(); p.Add<Tour, TourDto>(); })
            .Should().BeTrue("an interface element picks the map of the instance at run time");

    [Fact]
    public void Uses_PairWhoseListHoldsStructElements_IsTrue()
        => UsesContext<MarkedList, MarkedListDto>(p => { p.Add<Mark, MarkDto>(); p.Add<MarkedList, MarkedListDto>(); })
            .Should().BeTrue("a list of structs maps through its resolver, which hands the context to each element");

    // ── Models ──────────────────────────────────────────────────────────────

    private sealed class Leaf { public string Name { get; set; } = ""; }

    private sealed class LeafDto { public string Name { get; set; } = ""; }

    private sealed record LeafRecordDto(string Name);

    private sealed class Holder { public Leaf? Only { get; set; } }

    private sealed class HolderDto { public LeafDto? Only { get; set; } }

    private sealed record HolderRecordDto(LeafDto? Only);

    private sealed class TwoMemberHolder { public Leaf? First { get; set; } public Leaf? Second { get; set; } }

    private sealed class TwoMemberHolderDto { public LeafDto? First { get; set; } public LeafDto? Second { get; set; } }

    private sealed class SelfLink { public SelfLink? Next { get; set; } }

    private sealed class SelfLinkDto { public SelfLinkDto? Next { get; set; } }

    private sealed class SelfList { public List<SelfList> Next { get; set; } = []; }

    private sealed class SelfListDto { public List<SelfListDto> Next { get; set; } = []; }

    private sealed class RingA { public RingB? Next { get; set; } }

    private sealed class RingADto { public RingBDto? Next { get; set; } }

    private sealed class RingB { public RingA? Next { get; set; } }

    private sealed class RingBDto { public RingADto? Next { get; set; } }

    private sealed class RingEntry { public RingA? Start { get; set; } }

    private sealed class RingEntryDto { public RingADto? Start { get; set; } }

    private sealed class RingRecord { public RingBack? Back { get; set; } }

    private sealed record RingRecordDto(RingBackDto? Back);

    private sealed class RingBack { public RingRecord? Owner { get; set; } }

    private sealed class RingBackDto { public RingRecordDto? Owner { get; set; } }

    private sealed class ListHolder { public List<Leaf> Items { get; set; } = []; }

    private sealed class ListHolderDto { public List<LeafDto> Items { get; set; } = []; }

    private sealed record ListHolderRecordDto(List<LeafDto> Items);

    private sealed class DictionaryHolder { public Dictionary<string, Leaf> Items { get; set; } = []; }

    private sealed class DictionaryHolderDto { public Dictionary<string, LeafDto> Items { get; set; } = []; }

    private sealed class IncludedBody { public Leaf? Extra { get; set; } }

    private sealed class IncludingHolder { public IncludedBody? Body { get; set; } }

    private sealed class IncludingHolderDto { public LeafDto? Extra { get; set; } }

    private interface IPlace { string City { get; } }

    private sealed class Place : IPlace { public string City { get; set; } = ""; }

    private sealed class PlaceDto { public string City { get; set; } = ""; }

    private sealed class Visit { public IPlace? Place { get; set; } }

    private sealed class VisitDto { public PlaceDto? Place { get; set; } }

    private sealed class Tour { public List<IPlace> Stops { get; set; } = []; }

    private sealed class TourDto { public List<PlaceDto> Stops { get; set; } = []; }

    private struct Mark { public int Id { get; set; } }

    private sealed class MarkDto { public int Id { get; set; } }

    private sealed class MarkedList { public List<Mark> Marks { get; set; } = []; }

    private sealed class MarkedListDto { public List<MarkDto> Marks { get; set; } = []; }

    private sealed class Tag { public string Label { get; set; } = ""; }

    private sealed class TagDto { public string Label { get; set; } = ""; }

    private sealed class Crate { public Tag? Tag { get; set; } }

    private sealed class CrateDto { public TagDto? Tag { get; set; } }

    private sealed class Shelf { public List<Crate> Crates { get; set; } = []; }

    private sealed class ShelfDto { public List<CrateDto> Crates { get; set; } = []; }
}
