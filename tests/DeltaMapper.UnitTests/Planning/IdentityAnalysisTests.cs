using DeltaMapper.Planning;
using DeltaMapper.UnitTests.TestModels;
using FluentAssertions;
using Xunit;

namespace DeltaMapper.UnitTests.Planning;

public class IdentityAnalysisTests
{
    private static IdentityRegistration RegistrationOf<TSource, TDestination>(Action<MapsProfile> maps)
        => IdentityAnalysis.For(PlansFor.Maps(maps)).RegistrationFor(typeof(TSource), typeof(TDestination));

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
        var analysis = IdentityAnalysis.For(PlansFor.Maps(p =>
        {
            p.Add<RingA, RingADto>();
            p.Add<RingB, RingBDto>();
            p.Add<RingC, RingCDto>();
        }));

        analysis.RegistrationFor(source, destination).Should().Be(IdentityRegistration.Always);
    }

    [Fact]
    public void RegistrationFor_PairReachedThroughACollection_IsAlways()
        => RegistrationOf<Leaf, LeafDto>(p => { p.Add<Leaf, LeafDto>(); p.Add<ListHolder, ListHolderDto>(); })
            .Should().Be(IdentityRegistration.Always);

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
        var analysis = IdentityAnalysis.For(PlansFor.Maps(p =>
        {
            p.Add<IdentityAnimal, IdentityAnimalDto>();
            p.Add<IdentityDog, IdentityAnimalDto>();
            p.Add<Cage, CageDto>();
            p.Add<Pen, PenDto>();
            p.Add<Zoo, ZooDto>();
        }));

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
    public void RegistrationFor_RootReachedByNoMember_IsOnlyWhenTrackingAll()
        => RegistrationOf<Holder, HolderDto>(AddHolderMaps).Should().Be(IdentityRegistration.WhenTrackingAll);

    [Fact]
    public void RegistrationFor_StructSourceWhoseDestinationIsReachedThroughACollection_IsOnlyWhenTrackingAll()
        => RegistrationOf<Mark, MarkDto>(p =>
        {
            p.Add<Mark, MarkDto>();
            p.Add<MarkedList, MarkedListDto>();
        }).Should().Be(IdentityRegistration.WhenTrackingAll);

    // ── Destination types that can reach themselves ─────────────────────────

    [Theory]
    [InlineData(typeof(RingRecordDto), true)]
    [InlineData(typeof(RingBackDto), true)]
    [InlineData(typeof(LeafRecordDto), false)]
    [InlineData(typeof(HolderRecordDto), false)]
    [InlineData(typeof(LeafDto), false)]
    public void CanReachItself_ConstructorTypeOnACycleOfTwo_IsReportedAndAnyOtherTypeIsNot(Type destination, bool expected)
    {
        var analysis = IdentityAnalysis.For(PlansFor.Maps(p =>
        {
            p.Add<RingRecord, RingRecordDto>();
            p.Add<RingBack, RingBackDto>();
            p.Add<Leaf, LeafRecordDto>();
            p.Add<Leaf, LeafDto>();
            p.Add<Holder, HolderRecordDto>();
        }));

        analysis.CanReachItself(destination).Should().Be(expected);
    }

    [Fact]
    public void CanReachItself_ConstructorTypeHoldingAListOfItself_IsReported()
        => IdentityAnalysis.For(PlansFor.Maps(p => p.Add<RingList, RingListDto>()))
            .CanReachItself(typeof(RingListDto)).Should().BeTrue();

    [Fact]
    public void CanReachItself_ConstructorTypeWhoseOnlyEdgeGoesToAPairWithNoMap_IsNotReported()
        => IdentityAnalysis.For(PlansFor.Maps(p => p.Add<Holder, HolderRecordDto>()))
            .CanReachItself(typeof(HolderRecordDto)).Should().BeFalse();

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
