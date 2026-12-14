using DeltaMapper.Planning;
using DeltaMapper.Runtime;
using DeltaMapper.UnitTests.TestModels;
using FluentAssertions;
using Xunit;

namespace DeltaMapper.UnitTests.Planning;

public class IdentityAnalysisTests
{
    private static IdentityRegistration RegistrationOf<TSource, TDestination>(Action<MapsProfile> maps)
        => AnalysisOf(maps).RegistrationFor(typeof(TSource), typeof(TDestination));

    private static IdentityAnalysis AnalysisOf(Action<MapsProfile> maps) => AnalysisOf(PlansFor.Maps(maps), canCallChildrenDirectly: true);

    private static IdentityAnalysis AnalysisOf(Dictionary<(Type, Type), TypeMapPlan> plans, bool canCallChildrenDirectly)
    {
        var maps = plans.ToDictionary(plan => plan.Key, _ => new CompiledMap());
        return IdentityAnalysis.For(plans, canCallChildrenDirectly ? InlinableChildren.For(maps) : InlinableChildren.None);
    }

    private static void AddHolderMaps(MapsProfile p)
    {
        p.Add<Leaf, LeafDto>();
        p.Add<Holder, HolderDto>();
    }

    // ── Pairs a repeat can reach ────────────────────────────────────────────

    [Fact]
    public void RegistrationFor_PairThatMapsItselfThroughOneMember_IsAlways()
        => RegistrationOf<SelfLink, SelfLinkDto>(p => p.Add<SelfLink, SelfLinkDto>()).Should().Be(IdentityRegistration.Always);

    [Theory]
    [InlineData(typeof(RingA), typeof(RingADto))]
    [InlineData(typeof(RingB), typeof(RingBDto))]
    [InlineData(typeof(RingC), typeof(RingCDto))]
    public void RegistrationFor_PairOnACycleOfThreePairs_IsAlways(Type source, Type destination)
    {
        var analysis = AnalysisOf(p =>
        {
            p.Add<RingA, RingADto>();
            p.Add<RingB, RingBDto>();
            p.Add<RingC, RingCDto>();
        });

        analysis.RegistrationFor(source, destination).Should().Be(IdentityRegistration.Always);
    }

    [Fact]
    public void RegistrationFor_PairReachedThroughAnEnumerableMember_IsAlways()
        => RegistrationOf<Leaf, LeafDto>(p => { p.Add<Leaf, LeafDto>(); p.Add<EnumerableHolder, EnumerableHolderDto>(); })
            .Should().Be(IdentityRegistration.Always);

    [Fact]
    public void RegistrationFor_PairReachedByAListMemberAndAnotherMember_IsAlways()
        => RegistrationOf<Leaf, LeafDto>(p => { p.Add<Leaf, LeafDto>(); p.Add<ListAndMemberHolder, ListAndMemberHolderDto>(); })
            .Should().Be(IdentityRegistration.Always);

    [Fact]
    public void RegistrationFor_TwoNestedLists_InnerElementIsAlwaysAndOuterElementOnlyWhenTrackingAll()
    {
        var analysis = AnalysisOf(p =>
        {
            p.Add<Tag, TagDto>();
            p.Add<TagCrate, TagCrateDto>();
            p.Add<TagShelf, TagShelfDto>();
        });

        analysis.RegistrationFor(typeof(Tag), typeof(TagDto)).Should().Be(IdentityRegistration.Always);
        analysis.RegistrationFor(typeof(TagCrate), typeof(TagCrateDto)).Should().Be(IdentityRegistration.WhenTrackingAll);
    }

    [Fact]
    public void RegistrationFor_PairReachedByAListMemberWithACondition_IsAlways()
        => RegistrationOf<Leaf, LeafDto>(p =>
        {
            p.Add<Leaf, LeafDto>();
            p.Add<ListHolder, ListHolderDto>().ForMember(d => d.Items, o => o.Condition(s => s.Items.Count > 0));
        }).Should().Be(IdentityRegistration.Always);

    [Fact]
    public void RegistrationFor_ListElementWhoseOwnTypeLeadsBackToTheListParent_IsAlways()
        => RegistrationOf<Kid, KidDto>(p => { p.Add<Kid, KidDto>(); p.Add<Guardian, GuardianDto>(); })
            .Should().Be(IdentityRegistration.Always);

    [Fact]
    public void RegistrationFor_ListElementOfAParentWithCustomCode_IsAlways()
        => RegistrationOf<Leaf, LeafDto>(p =>
        {
            p.Add<Leaf, LeafDto>();
            p.Add<ListHolder, ListHolderDto>().AfterMap((s, d) => { });
        }).Should().Be(IdentityRegistration.Always);

    [Fact]
    public void RegistrationFor_ListElementWithNoMapOfItsOwn_IsAlways()
        => RegistrationOf<Leaf, LeafDto>(p => p.Add<ListHolder, ListHolderDto>()).Should().Be(IdentityRegistration.Always);

    [Fact]
    public void RegistrationFor_ListElementWhoseParentCannotCallItsChildrenDirectly_IsAlways()
    {
        var plans = PlansFor.Maps(p => { p.Add<Leaf, LeafDto>(); p.Add<ListHolder, ListHolderDto>(); });

        AnalysisOf(plans, canCallChildrenDirectly: false).RegistrationFor(typeof(Leaf), typeof(LeafDto))
            .Should().Be(IdentityRegistration.Always, "a list copy that falls back to the resolver has no check of its own");
    }

    [Fact]
    public void RegistrationFor_ListCopiedFromAnInterfaceTypedMember_IsAlways()
        => RegistrationOf<Leaf, LeafDto>(p => { p.Add<Leaf, LeafDto>(); p.Add<ReadOnlyListHolder, ReadOnlyListHolderDto>(); })
            .Should().Be(IdentityRegistration.Always);

    [Fact]
    public void RegistrationFor_ListCopiedIntoAnInterfaceTypedMember_IsAlways()
        => RegistrationOf<Leaf, LeafDto>(p => { p.Add<Leaf, LeafDto>(); p.Add<EnumerableDestinationHolder, EnumerableDestinationHolderDto>(); })
            .Should().Be(IdentityRegistration.Always);

    [Fact]
    public void RegistrationFor_ClassElementMappedToAStructElement_IsAlways()
        => RegistrationOf<Leaf, LeafStruct>(p => { p.Add<Leaf, LeafStruct>(); p.Add<StructDestinationHolder, StructDestinationHolderDto>(); })
            .Should().Be(IdentityRegistration.Always);

    [Fact]
    public void RegistrationFor_ListElementOfAConstructorParameter_IsAlways()
        => RegistrationOf<Leaf, LeafDto>(p => { p.Add<Leaf, LeafDto>(); p.Add<ListHolder, ListHolderRecordDto>(); })
            .Should().Be(IdentityRegistration.Always, "a constructor parameter maps its list through a resolver, with no check of its own");

    [Fact]
    public void RepeatsOnlyInItsList_ListOfElementsAssignableAsTheyAre_IsFalse()
        => AnalysisOf(p => { p.Add<Leaf, Leaf>(); p.Add<ListHolder, SameElementListHolder>(); })
            .RepeatsOnlyInItsList(typeof(Leaf)).Should().BeFalse("the list copies its elements and calls no map");

    [Fact]
    public void RepeatsOnlyInItsList_StructElementsOfAList_IsFalse()
        => AnalysisOf(p => { p.Add<Mark, MarkDto>(); p.Add<MarkedList, MarkedListDto>(); })
            .RepeatsOnlyInItsList(typeof(MarkDto)).Should().BeFalse();

    [Fact]
    public void RegistrationFor_PairReachedByAListOfItself_IsAlways()
        => RegistrationOf<SelfList, SelfListDto>(p => p.Add<SelfList, SelfListDto>()).Should().Be(IdentityRegistration.Always);

    [Fact]
    public void RegistrationFor_PairReachedByTwoMembers_IsAlways()
        => RegistrationOf<Leaf, LeafDto>(p => { p.Add<Leaf, LeafDto>(); p.Add<TwoMemberHolder, TwoMemberHolderDto>(); })
            .Should().Be(IdentityRegistration.Always);

    [Fact]
    public void RegistrationFor_PairReachedByAPlainMemberAndAnIncludedMember_IsAlways()
        => RegistrationOf<Leaf, LeafDto>(p =>
        {
            p.Add<Leaf, LeafDto>();
            p.Add<IncludingHolder, IncludingHolderDto>().IncludeMembers(s => s.Body);
        }).Should().Be(IdentityRegistration.Always);

    [Fact]
    public void RegistrationFor_DestinationReachedFromTwoSourcePairs_IsAlways()
    {
        var analysis = AnalysisOf(p =>
        {
            p.Add<IdentityAnimal, IdentityAnimalDto>();
            p.Add<IdentityDog, IdentityAnimalDto>();
            p.Add<Cage, CageDto>();
            p.Add<Pen, PenDto>();
            p.Add<Zoo, ZooDto>();
        });

        analysis.RegistrationFor(typeof(IdentityAnimal), typeof(IdentityAnimalDto)).Should().Be(IdentityRegistration.Always);
        analysis.RegistrationFor(typeof(Cage), typeof(CageDto)).Should().Be(IdentityRegistration.WhenTrackingAll);
    }

    [Fact]
    public void RegistrationFor_StructDestinationHoldingAListOfItself_IsAlways()
        => RegistrationOf<IdentityNode, IdentityStructNode>(p => p.Add<IdentityNode, IdentityStructNode>())
            .Should().Be(IdentityRegistration.Always);

    [Fact]
    public void RegistrationFor_PairReachedOnceBelowAParentThatMayRepeat_IsAlways()
        => RegistrationOf<Tag, TagDto>(p =>
        {
            p.Add<Tag, TagDto>();
            p.Add<Crate, CrateDto>();
            p.Add<Shelf, ShelfDto>();
        }).Should().Be(IdentityRegistration.Always);

    [Fact]
    public void RegistrationFor_PairReachedByAMemberTheMapFromOverrides_IsAlways()
        => RegistrationOf<Leaf, LeafDto>(p =>
        {
            p.Add<Leaf, LeafDto>();
            p.Add<Holder, HolderDto>().ForMember(d => d.Only, o => o.MapFrom(s => s.Only));
        }).Should().Be(IdentityRegistration.Always);

    [Fact]
    public void RegistrationFor_PairReachedFromAMapWithAHook_IsAlways()
        => RegistrationOf<Leaf, LeafDto>(p =>
        {
            p.Add<Leaf, LeafDto>();
            p.Add<Holder, HolderDto>().AfterMap((s, d) => { });
        }).Should().Be(IdentityRegistration.Always);

    [Fact]
    public void RegistrationFor_PairReachedFromAConstructorMap_IsAlways()
        => RegistrationOf<Leaf, LeafDto>(p =>
        {
            p.Add<Leaf, LeafDto>();
            p.Add<Holder, HolderRecordDto>();
        }).Should().Be(IdentityRegistration.Always);

    [Fact]
    public void RegistrationFor_PairReachedThroughAPairWithNoMap_IsAlways()
        => RegistrationOf<Leaf, LeafDto>(p => p.Add<Holder, HolderDto>()).Should().Be(IdentityRegistration.Always);

    // ── Pairs a repeat cannot reach ─────────────────────────────────────────

    [Fact]
    public void RegistrationFor_LeafReachedByOneMember_IsOnlyWhenTrackingAll()
        => RegistrationOf<Leaf, LeafDto>(AddHolderMaps).Should().Be(IdentityRegistration.WhenTrackingAll);

    [Fact]
    public void RegistrationFor_PairReachedByOnlyOneListMember_IsOnlyWhenTrackingAll()
        => RegistrationOf<Leaf, LeafDto>(p => { p.Add<Leaf, LeafDto>(); p.Add<ListHolder, ListHolderDto>(); })
            .Should().Be(IdentityRegistration.WhenTrackingAll);

    [Fact]
    public void RegistrationFor_PairReachedByOnlyOneArrayMember_IsOnlyWhenTrackingAll()
        => RegistrationOf<Leaf, LeafDto>(p => { p.Add<Leaf, LeafDto>(); p.Add<ArrayHolder, ArrayHolderDto>(); })
            .Should().Be(IdentityRegistration.WhenTrackingAll);

    [Fact]
    public void RegistrationFor_RootReachedByNoMember_IsOnlyWhenTrackingAll()
        => RegistrationOf<Holder, HolderDto>(AddHolderMaps).Should().Be(IdentityRegistration.WhenTrackingAll);

    [Fact]
    public void RegistrationFor_StructSourceWhoseDestinationIsReachedThroughACollection_IsOnlyWhenTrackingAll()
        => RegistrationOf<Mark, MarkDto>(p =>
        {
            p.Add<Mark, MarkDto>();
            p.Add<MarkedList, MarkedListDto>();
        }).Should().Be(IdentityRegistration.WhenTrackingAll);

    // ── The identity a plan's map needs ─────────────────────────────────────

    [Fact]
    public void IdentityOf_ConstructorTypeOnACycle_GuardsConstruction()
    {
        var plans = PlansFor.Maps(p =>
        {
            p.Add<RingRecord, RingRecordDto>();
            p.Add<RingBack, RingBackDto>();
        });

        var identity = AnalysisOf(plans, canCallChildrenDirectly: true).IdentityOf(plans[(typeof(RingRecord), typeof(RingRecordDto))]);

        identity.GuardsConstruction.Should().BeTrue("a constructor reads its arguments before the destination exists, so a cycle must be marked");
    }

    // ── Destination types that can reach themselves ─────────────────────────

    [Theory]
    [InlineData(typeof(RingRecordDto), true)]
    [InlineData(typeof(RingBackDto), true)]
    [InlineData(typeof(LeafRecordDto), false)]
    [InlineData(typeof(HolderRecordDto), false)]
    [InlineData(typeof(LeafDto), false)]
    public void CanReachItself_ConstructorTypeOnACycleOfTwo_IsReportedAndAnyOtherTypeIsNot(Type destination, bool expected)
    {
        var analysis = AnalysisOf(p =>
        {
            p.Add<RingRecord, RingRecordDto>();
            p.Add<RingBack, RingBackDto>();
            p.Add<Leaf, LeafRecordDto>();
            p.Add<Leaf, LeafDto>();
            p.Add<Holder, HolderRecordDto>();
        });

        analysis.CanReachItself(destination).Should().Be(expected);
    }

    [Fact]
    public void CanReachItself_ConstructorTypeHoldingAListOfItself_IsReported()
        => AnalysisOf(p => p.Add<RingList, RingListDto>())
            .CanReachItself(typeof(RingListDto)).Should().BeTrue();

    [Fact]
    public void CanReachItself_ConstructorTypeWhoseOnlyEdgeGoesToAPairWithNoMap_IsNotReported()
        => AnalysisOf(p => p.Add<Holder, HolderRecordDto>())
            .CanReachItself(typeof(HolderRecordDto)).Should().BeFalse();

    [Fact]
    public void CanReachItself_TypeHoldingADictionaryOfItself_IsReported()
        => AnalysisOf(p => p.Add<DictionaryNode, DictionaryNodeDto>())
            .CanReachItself(typeof(DictionaryNodeDto)).Should().BeTrue();

    [Fact]
    public void CanReachItself_TypeWhoseMapFromMemberClosesTheCycle_IsReported()
        => AnalysisOf(p => p.Add<ChainLink, ChainLinkDto>().ForMember(d => d.Next, o => o.MapFrom(s => s.Following)))
            .CanReachItself(typeof(ChainLinkDto)).Should().BeTrue();

    [Theory]
    [InlineData(typeof(LoopEntryDto), false)]
    [InlineData(typeof(LoopXDto), true)]
    [InlineData(typeof(LoopYDto), true)]
    [InlineData(typeof(LoopExitDto), false)]
    public void CanReachItself_TypesLeadingIntoOrOutOfACycle_AreNotReportedUnlessOnIt(Type destination, bool expected)
    {
        var analysis = AnalysisOf(p =>
        {
            p.Add<LoopEntry, LoopEntryDto>();
            p.Add<LoopX, LoopXDto>();
            p.Add<LoopY, LoopYDto>();
            p.Add<LoopExit, LoopExitDto>();
        });

        analysis.CanReachItself(destination).Should().Be(expected);
    }

    // ── Models ──────────────────────────────────────────────────────────────

    private sealed class Leaf { public string Name { get; set; } = ""; }

    private sealed class LeafDto { public string Name { get; set; } = ""; }

    private sealed class Holder { public Leaf? Only { get; set; } }

    private sealed class HolderDto { public LeafDto? Only { get; set; } }

    private sealed record HolderRecordDto(LeafDto? Only);

    private sealed class RingRecord { public RingBack? Back { get; set; } }

    private sealed record RingRecordDto(RingBackDto? Back);

    private sealed class RingBack { public RingRecord? Owner { get; set; } }

    private sealed class RingBackDto { public RingRecordDto? Owner { get; set; } }

    private sealed class RingList { public List<RingList> Items { get; set; } = []; }

    private sealed record RingListDto(List<RingListDto> Items);

    private sealed record LeafRecordDto(string Name);

    private sealed class LoopEntry { public LoopX? Loop { get; set; } }

    private sealed class LoopEntryDto { public LoopXDto? Loop { get; set; } }

    private sealed class LoopX { public LoopY? Y { get; set; } public LoopExit? Exit { get; set; } }

    private sealed class LoopXDto { public LoopYDto? Y { get; set; } public LoopExitDto? Exit { get; set; } }

    private sealed class LoopY { public LoopX? X { get; set; } }

    private sealed class LoopYDto { public LoopXDto? X { get; set; } }

    private sealed class LoopExit { public string Name { get; set; } = ""; }

    private sealed class LoopExitDto { public string Name { get; set; } = ""; }

    private sealed class DictionaryNode { public Dictionary<string, DictionaryNode> Children { get; set; } = []; }

    private sealed class DictionaryNodeDto { public Dictionary<string, DictionaryNodeDto> Children { get; set; } = []; }

    private sealed class ChainLink { public ChainLink? Following { get; set; } }

    private sealed class ChainLinkDto { public ChainLinkDto? Next { get; set; } }

    private sealed class SelfLink { public SelfLink? Next { get; set; } }

    private sealed class SelfLinkDto { public SelfLinkDto? Next { get; set; } }

    private sealed class RingA { public RingB? Next { get; set; } }

    private sealed class RingADto { public RingBDto? Next { get; set; } }

    private sealed class RingB { public RingC? Next { get; set; } }

    private sealed class RingBDto { public RingCDto? Next { get; set; } }

    private sealed class RingC { public RingA? Next { get; set; } }

    private sealed class RingCDto { public RingADto? Next { get; set; } }

    private sealed class ListHolder { public List<Leaf> Items { get; set; } = []; }

    private sealed class ListHolderDto { public List<LeafDto> Items { get; set; } = []; }

    private sealed class SameElementListHolder { public List<Leaf> Items { get; set; } = []; }

    private sealed record ListHolderRecordDto(List<LeafDto> Items);

    private sealed class EnumerableHolder { public IEnumerable<Leaf> Items { get; set; } = []; }

    private sealed class EnumerableHolderDto { public List<LeafDto> Items { get; set; } = []; }

    private sealed class ArrayHolder { public Leaf[] Items { get; set; } = []; }

    private sealed class ArrayHolderDto { public LeafDto[] Items { get; set; } = []; }

    private sealed class ListAndMemberHolder { public List<Leaf> Items { get; set; } = []; public Leaf? Only { get; set; } }

    private sealed class ListAndMemberHolderDto { public List<LeafDto> Items { get; set; } = []; public LeafDto? Only { get; set; } }

    private sealed class SelfList { public List<SelfList> Items { get; set; } = []; }

    private sealed class SelfListDto { public List<SelfListDto> Items { get; set; } = []; }

    private sealed class TagCrate { public List<Tag> Tags { get; set; } = []; }

    private sealed class TagCrateDto { public List<TagDto> Tags { get; set; } = []; }

    private sealed class TagShelf { public List<TagCrate> Crates { get; set; } = []; }

    private sealed class TagShelfDto { public List<TagCrateDto> Crates { get; set; } = []; }

    private sealed class Guardian { public List<Kid> Kids { get; set; } = []; }

    private sealed class GuardianDto { public List<KidDto> Kids { get; set; } = []; }

    private sealed class Kid { public Guardian? Guardian { get; set; } }

    private sealed class KidDto { public GuardianDto? Guardian { get; set; } }

    private sealed class ReadOnlyListHolder { public IReadOnlyList<Leaf> Items { get; set; } = []; }

    private sealed class ReadOnlyListHolderDto { public List<LeafDto> Items { get; set; } = []; }

    private sealed class EnumerableDestinationHolder { public List<Leaf> Items { get; set; } = []; }

    private sealed class EnumerableDestinationHolderDto { public IEnumerable<LeafDto> Items { get; set; } = []; }

    private struct LeafStruct { public string Name { get; set; } }

    private sealed class StructDestinationHolder { public List<Leaf> Items { get; set; } = []; }

    private sealed class StructDestinationHolderDto { public List<LeafStruct> Items { get; set; } = []; }

    private sealed class TwoMemberHolder { public Leaf? First { get; set; } public Leaf? Second { get; set; } }

    private sealed class TwoMemberHolderDto { public LeafDto? First { get; set; } public LeafDto? Second { get; set; } }

    private sealed class IncludedBody { public Leaf? Extra { get; set; } }

    private sealed class IncludingHolder { public Leaf? Plain { get; set; } public IncludedBody? Body { get; set; } }

    private sealed class IncludingHolderDto { public LeafDto? Plain { get; set; } public LeafDto? Extra { get; set; } }

    private sealed class Cage { public IdentityAnimal? Occupant { get; set; } }

    private sealed class CageDto { public IdentityAnimalDto? Occupant { get; set; } }

    private sealed class Pen { public IdentityDog? Occupant { get; set; } }

    private sealed class PenDto { public IdentityAnimalDto? Occupant { get; set; } }

    private sealed class Zoo { public Cage? Cage { get; set; } public Pen? Pen { get; set; } }

    private sealed class ZooDto { public CageDto? Cage { get; set; } public PenDto? Pen { get; set; } }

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
