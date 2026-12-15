using System.Collections.Concurrent;
using DeltaMapper.Runtime;
using DeltaMapper.UnitTests.TestModels;
using FluentAssertions;
using Xunit;
using static DeltaMapper.UnitTests.ListBounds;
using static DeltaMapper.UnitTests.TestMappers;
using ListRoster = DeltaMapper.UnitTests.TestModels.IdentityRoster<System.Collections.Generic.List<DeltaMapper.UnitTests.TestModels.IdentityItem>>;
using ListRosterDto = DeltaMapper.UnitTests.TestModels.IdentityRoster<System.Collections.Generic.List<DeltaMapper.UnitTests.TestModels.IdentityItemDto>>;

namespace DeltaMapper.UnitTests;

/// <summary>Pins how a runtime Map shares, repeats and counts mapped objects, so a faster path keeps them.</summary>
[Collection(TestCollections.SharedStatics)]
public class RuntimeIdentityCharacterizationTests
{
    private const string ItemName = "alpha";
    private const string OtherItemName = "beta";
    private const string TagLabel = "x";
    private const string DogName = "rex";
    private const string FactoryPrefix = "factory:";
    private const string RuntimeMapName = "runtime";
    private const int AlternationRounds = 50;
    private const int ParallelCalls = 20_000;
    private const int FirstCallRounds = 200;
    private const int AdjacentRepeatLength = 2;
    private const int FirstMiddleIndex = 3;
    private const int SecondMiddleIndex = 7;

    private sealed class GrownRouteSource { public string Name { get; set; } = ""; }
    private sealed class GrownRouteDto { public string Name { get; set; } = ""; }
    private sealed class LateRouteSource { public string Name { get; set; } = ""; }
    private sealed class LateRouteDto { public string Name { get; set; } = ""; }
    private sealed class LowIndexSource { public string Name { get; set; } = ""; }
    private sealed class LowIndexDto { public string Name { get; set; } = ""; }
    private sealed class HighIndexSource { public string Name { get; set; } = ""; }
    private sealed class HighIndexDto { public string Name { get; set; } = ""; }
    private sealed class SlotSource<TMarker> { public string Name { get; set; } = ""; }
    private sealed class SlotDto<TMarker> { public string Name { get; set; } = ""; }

    private sealed class MapperSlot
    {
        private IMapper? _mapper;

        public IMapper Value
        {
            get => _mapper ?? throw new InvalidOperationException("The mapper is not created yet.");
            set => _mapper = value;
        }
    }

    private static void AddBundleMaps(MapsProfile profile)
    {
        profile.Add<IdentityItem, IdentityItemDto>();
        profile.Add<IdentityBundle, IdentityBundleDto>();
    }

    private static IMapper BundleMapper() => MapperFor(AddBundleMaps);

    private static IMapper CountingBundleMapper() => CountingMapper(AddBundleMaps);

    private static void AddItemMap(MapsProfile profile) => profile.Add<IdentityItem, IdentityItemDto>();

    private static void AddListRosterMaps(MapsProfile profile)
    {
        AddItemMap(profile);
        profile.Add<ListRoster, ListRosterDto>();
    }

    private static IMapper RosterMapper<TMembers, TDestination>(Action<MapsProfile> addElementMaps)
        => MapperFor(profile =>
        {
            addElementMaps(profile);
            profile.Add<IdentityRoster<TMembers>, TDestination>();
        });

    private static TDestination MapItemRoster<TMembers, TDestination>(TMembers members)
        => RosterMapper<TMembers, TDestination>(AddItemMap)
            .Map<IdentityRoster<TMembers>, TDestination>(new IdentityRoster<TMembers> { Members = members });

    private static ListRoster RosterOf(params IdentityItem[] items) => new() { Members = [.. items] };

    private static IdentityItem[] ItemsRepeating(RepeatShape shape)
    {
        var items = Enumerable.Range(0, shape.Length).Select(i => new IdentityItem { Name = ItemName + i }).ToArray();
        items[shape.Second] = items[shape.First];
        return items;
    }

    private static IdentityKennelDto MapKennelHoldingOneDog()
    {
        var mapper = MapperFor(p =>
        {
            p.Add<IdentityAnimal, IdentityAnimalDto>().ForMember(d => d.MappedBy, o => o.MapFrom(s => nameof(IdentityAnimal)));
            p.Add<IdentityDog, IdentityAnimalDto>().ForMember(d => d.MappedBy, o => o.MapFrom(s => nameof(IdentityDog)));
            p.Add<IdentityKennel, IdentityKennelDto>();
        });
        var dog = new IdentityDog { Name = DogName };

        return mapper.Map<IdentityKennel, IdentityKennelDto>(new IdentityKennel { AsAnimal = dog, AsDog = dog });
    }

    private static IdentityBundle BundleOf(IdentityItem item)
        => new() { First = item, Second = item, Items = [item, item] };

    private static int CallsDuring(Action map)
    {
        CountingMiddleware.Reset();
        map();
        return CountingMiddleware.Calls;
    }

    // ── Sharing on acyclic graphs ───────────────────────────────────────────

    [Fact]
    public void Map_OneChildReferencedByTwoMembers_GivesOneDestinationInstance()
    {
        var result = BundleMapper().Map<IdentityBundle, IdentityBundleDto>(BundleOf(new IdentityItem { Name = ItemName }));

        result.Second.Should().BeSameAs(result.First);
        result.First.Name.Should().Be(ItemName);
    }

    [Fact]
    public void Map_SameElementTwiceInListMember_GivesOneDestinationInstance()
    {
        var result = BundleMapper().Map<IdentityBundle, IdentityBundleDto>(BundleOf(new IdentityItem { Name = ItemName }));

        result.Items.Should().HaveCount(2);
        result.Items[1].Should().BeSameAs(result.Items[0]);
        result.Items[0].Should().BeSameAs(result.First, "the list and the members reach one source object");
    }

    [Fact]
    public void Map_EnumerableOfTheSameElementTwice_GivesOneDestinationInstance()
    {
        var item = new IdentityItem { Name = ItemName };

        var result = BundleMapper().Map<IdentityItem, IdentityItemDto>(new[] { item, item });

        result.Should().HaveCount(2);
        result[1].Should().BeSameAs(result[0]);
    }

    [Fact]
    public void Map_ListDestinationFromObjectWithTheSameElementTwice_GivesOneDestinationInstance()
    {
        var item = new IdentityItem { Name = ItemName };

        var result = BundleMapper().Map<List<IdentityItemDto>>(new List<IdentityItem> { item, item });

        result.Should().HaveCount(2);
        result[1].Should().BeSameAs(result[0]);
    }

    [Fact]
    public void Map_TwoDistinctEqualSources_GiveTwoInstancesInAGraph()
    {
        var mapper = MapperFor(p => { p.Add<IdentityTag, IdentityTagDto>(); p.Add<IdentityTagPair, IdentityTagPairDto>(); });
        var pair = new IdentityTagPair { Left = new IdentityTag { Label = TagLabel }, Right = new IdentityTag { Label = TagLabel } };
        pair.Left.Should().Be(pair.Right);

        var result = mapper.Map<IdentityTagPair, IdentityTagPairDto>(pair);

        result.Right.Should().NotBeSameAs(result.Left);
        result.Right.Label.Should().Be(TagLabel);
    }

    [Fact]
    public void Map_TwoDistinctEqualSources_GiveTwoInstancesInAList()
    {
        var mapper = MapperFor(p => p.Add<IdentityTag, IdentityTagDto>());
        var first = new IdentityTag { Label = TagLabel };
        var second = new IdentityTag { Label = TagLabel };
        first.Should().Be(second);

        var result = mapper.Map<IdentityTag, IdentityTagDto>(new[] { first, second });

        result[1].Should().NotBeSameAs(result[0]);
    }

    [Fact]
    public void Map_OneSourceToTwoDestinationTypes_MapsEachDestinationTypeSeparately()
    {
        var mapper = MapperFor(p =>
        {
            p.Add<IdentityItem, IdentityItemDto>();
            p.Add<IdentityItem, IdentityItemSummaryDto>();
            p.Add<IdentityTwin, IdentityTwinDto>();
        });
        var item = new IdentityItem { Name = ItemName };

        var result = mapper.Map<IdentityTwin, IdentityTwinDto>(new IdentityTwin { Full = item, Summary = item });

        result.Full.Name.Should().Be(ItemName);
        result.Summary.Name.Should().Be(ItemName);
    }

    public static TheoryData<string, MapOntoExisting<IdentityBundle, IdentityBundleDto>> ExistingDestinationOverloads => new()
    {
        { "Map<TSource, TDestination>(source, destination)", (m, s, d) => m.Map<IdentityBundle, IdentityBundleDto>(s, d) },
        { "Map<TDestination>(object, destination)", (m, s, d) => m.Map<IdentityBundleDto>((object)s, d) },
        { "Map(object, object)", (m, s, d) => (IdentityBundleDto)m.Map((object)s, (object)d) },
    };

    [Theory]
    [MemberData(nameof(ExistingDestinationOverloads))]
    public void Map_OntoExistingDestination_GivesOneInstanceForOneSourceChild(string overload, MapOntoExisting<IdentityBundle, IdentityBundleDto> map)
    {
        var existing = new IdentityBundleDto();

        var result = map(BundleMapper(), BundleOf(new IdentityItem { Name = ItemName }), existing);

        result.Should().BeSameAs(existing, overload);
        result.Second.Should().BeSameAs(result.First);
        result.Items[0].Should().BeSameAs(result.First);
    }

    [Fact]
    public void Map_EnumerableOfBundlesSharingAChild_GivesOneDestinationInstanceAcrossElements()
    {
        var item = new IdentityItem { Name = ItemName };
        var bundles = new[] { BundleOf(item), BundleOf(item) };

        var result = BundleMapper().Map<IdentityBundle, IdentityBundleDto>(bundles);

        result[1].Should().NotBeSameAs(result[0]);
        result[1].First.Should().BeSameAs(result[0].First);
        result[1].Items[0].Should().BeSameAs(result[0].First);
    }

    // ── A list or array member as the only edge into the element map ────────

    public sealed record RepeatShape(string Name, int Length, int First, int Second)
    {
        public static RepeatShape AdjacentPair => new("adjacent pair", AdjacentRepeatLength, 0, 1);

        public static RepeatShape FirstAndLast(int length) => new("first and last", length, 0, length - 1);

        public static RepeatShape TwoMiddlePositions(int length) => new("two middle positions", length, FirstMiddleIndex, SecondMiddleIndex);
    }

    public delegate IReadOnlyList<IdentityItemDto> MapMembers(IdentityItem[] members);

    private static IReadOnlyList<IdentityItemDto> MapListMember(IdentityItem[] members)
        => MapItemRoster<List<IdentityItem>, ListRosterDto>([.. members]).Members;

    private static IReadOnlyList<IdentityItemDto> MapArrayMember(IdentityItem[] members)
        => MapItemRoster<IdentityItem[], IdentityRoster<IdentityItemDto[]>>(members).Members;

    private static IReadOnlyList<IdentityItemDto> MapListMemberIntoArray(IdentityItem[] members)
        => MapItemRoster<List<IdentityItem>, IdentityRoster<IdentityItemDto[]>>([.. members]).Members;

    private static IReadOnlyList<IdentityItemDto> MapReadOnlyListMember(IdentityItem[] members)
        => MapItemRoster<IReadOnlyList<IdentityItem>, IdentityRoster<IReadOnlyList<IdentityItemDto>>>([.. members]).Members;

    private static IReadOnlyList<IdentityItemDto> MapListConstructorArgument(IdentityItem[] members)
        => MapItemRoster<List<IdentityItem>, IdentityConstructedRoster<List<IdentityItemDto>>>([.. members]).Members;

    private static IReadOnlyList<IdentityItemDto> MapListFromMapFrom(IdentityItem[] members)
    {
        var mapper = MapperFor(p =>
        {
            AddItemMap(p);
            p.Add<ListRoster, ListRosterDto>().ForMember(d => d.Members, o => o.MapFrom(s => s.Members));
        });

        return mapper.Map<ListRoster, ListRosterDto>(RosterOf(members)).Members;
    }

    private static readonly RepeatShape[] ShapesBelowAndAboveTheInListBound =
    [
        RepeatShape.AdjacentPair,
        RepeatShape.FirstAndLast(BelowInListBoundLength),
        RepeatShape.FirstAndLast(AboveInListBoundLength),
        RepeatShape.TwoMiddlePositions(BelowInListBoundLength),
        RepeatShape.TwoMiddlePositions(AboveInListBoundLength),
        RepeatShape.FirstAndLast(RepeatedElementScan.LongestListScannedForRepeats),
        RepeatShape.FirstAndLast(RepeatedElementScan.LongestListScannedForRepeats + 1),
    ];

    public static TheoryData<string, MapMembers, RepeatShape> OnlyEdgeIsOneCollectionMember()
    {
        var data = new TheoryData<string, MapMembers, RepeatShape>();
        foreach (var shape in ShapesBelowAndAboveTheInListBound)
        {
            data.Add("List<T>", MapListMember, shape);
            data.Add("T[]", MapArrayMember, shape);
        }

        return data;
    }

    public static TheoryData<string, MapMembers> CollectionMembersOutsideTheExactListPair => new()
    {
        { "List<T> into T[]", MapListMemberIntoArray },
        { "IReadOnlyList<T> member", MapReadOnlyListMember },
        { "list passed as a constructor argument", MapListConstructorArgument },
        { "list produced by MapFrom", MapListFromMapFrom },
    };

    [Theory]
    [MemberData(nameof(OnlyEdgeIsOneCollectionMember))]
    public void Map_SameElementRepeatedInTheOnlyCollectionMember_GivesOneDestinationInstance(
        string memberType, MapMembers map, RepeatShape shape)
    {
        var result = map(ItemsRepeating(shape));

        result.Should().HaveCount(shape.Length, memberType);
        result[shape.Second].Should().BeSameAs(result[shape.First], $"{memberType}, {shape.Name}");
        result.Distinct().Should().HaveCount(shape.Length - 1, "only the repeated element is shared");
    }

    [Theory]
    [MemberData(nameof(CollectionMembersOutsideTheExactListPair))]
    public void Map_SameElementRepeatedInACollectionOutsideTheExactListPair_GivesOneDestinationInstance(
        string memberType, MapMembers map)
    {
        var shape = RepeatShape.TwoMiddlePositions(AboveInListBoundLength);

        var result = map(ItemsRepeating(shape));

        result.Should().HaveCount(shape.Length, memberType);
        result[shape.Second].Should().BeSameAs(result[shape.First], memberType);
        result.Distinct().Should().HaveCount(shape.Length - 1, "only the repeated element is shared");
    }

    [Fact]
    public void Map_SameElementRepeatedWhenItsTypeLiesOnACycle_GivesOneDestinationInstance()
    {
        var node = new IdentityNode();
        var members = new List<IdentityNode> { node, new(), node };
        var mapper = RosterMapper<List<IdentityNode>, IdentityRoster<List<IdentityNodeDto>>>(p => p.Add<IdentityNode, IdentityNodeDto>());

        var result = mapper.Map<IdentityRoster<List<IdentityNode>>, IdentityRoster<List<IdentityNodeDto>>>(
            new IdentityRoster<List<IdentityNode>> { Members = members }).Members;

        result[2].Should().BeSameAs(result[0]);
        result[1].Should().NotBeSameAs(result[0]);
    }

    [Fact]
    public void Map_TwoDistinctEqualRecordsInTheOnlyCollectionMember_GiveTwoInstances()
    {
        var mapper = RosterMapper<List<IdentityTag>, IdentityRoster<List<IdentityTagDto>>>(p => p.Add<IdentityTag, IdentityTagDto>());
        var first = new IdentityTag { Label = TagLabel };
        var second = new IdentityTag { Label = TagLabel };
        first.Should().Be(second);

        var result = mapper.Map<IdentityRoster<List<IdentityTag>>, IdentityRoster<List<IdentityTagDto>>>(
            new IdentityRoster<List<IdentityTag>> { Members = [first, second] });

        result.Members.Should().HaveCount(2);
        result.Members[1].Should().NotBeSameAs(result.Members[0]);
    }

    [Fact]
    public void Map_TwoRostersInAListSharingAnElement_GiveOneDestinationInstanceAcrossRosters()
    {
        var mapper = MapperFor(p =>
        {
            AddListRosterMaps(p);
            p.Add<IdentityRosterGroup, IdentityRosterGroupDto>();
        });
        var shared = new IdentityItem { Name = ItemName };
        var group = new IdentityRosterGroup { Rosters = [RosterOf(shared), RosterOf(new IdentityItem { Name = OtherItemName }, shared)] };

        var result = mapper.Map<IdentityRosterGroup, IdentityRosterGroupDto>(group);

        result.Rosters[1].Should().NotBeSameAs(result.Rosters[0]);
        result.Rosters[1].Members[1].Should().BeSameAs(result.Rosters[0].Members[0]);
        result.Rosters[1].Members[0].Should().NotBeSameAs(result.Rosters[0].Members[0]);
    }

    [Fact]
    public void Map_EnumerableOfRostersSharingAnElement_GivesOneDestinationInstanceAcrossRosters()
    {
        var shared = new IdentityItem { Name = ItemName };

        var result = MapperFor(AddListRosterMaps).Map<ListRoster, ListRosterDto>(new[] { RosterOf(shared), RosterOf(shared) });

        result[1].Should().NotBeSameAs(result[0]);
        result[1].Members[0].Should().BeSameAs(result[0].Members[0]);
    }

    public static TheoryData<string, MapOntoExisting<ListRoster, ListRosterDto>> RosterExistingDestinationOverloads => new()
    {
        { "Map<TSource, TDestination>(source, destination)", (m, s, d) => m.Map<ListRoster, ListRosterDto>(s, d) },
        { "Map<TDestination>(object, destination)", (m, s, d) => m.Map<ListRosterDto>((object)s, d) },
        { "Map(object, object)", (m, s, d) => (ListRosterDto)m.Map((object)s, (object)d) },
    };

    [Theory]
    [MemberData(nameof(RosterExistingDestinationOverloads))]
    public void Map_RosterOntoExistingDestination_GivesOneInstanceForTheRepeatedElement(
        string overload, MapOntoExisting<ListRoster, ListRosterDto> map)
    {
        var existing = new ListRosterDto { Members = [] };
        var shared = new IdentityItem { Name = ItemName };

        var result = map(MapperFor(AddListRosterMaps), RosterOf(shared, shared), existing);

        result.Should().BeSameAs(existing, overload);
        result.Members.Should().HaveCount(2);
        result.Members[1].Should().BeSameAs(result.Members[0]);
    }

    [Fact]
    public void Map_RosterWithMiddleware_RunsOncePerMapAndStillGivesOneInstanceForTheRepeatedElement()
    {
        var mapper = CountingMapper(AddListRosterMaps);
        var shared = new IdentityItem { Name = ItemName };
        var roster = RosterOf(shared, shared);
        const int topLevelMap = 1;

        var calls = CallsDuring(() => mapper.Map<ListRoster, ListRosterDto>(roster));
        var result = mapper.Map<ListRoster, ListRosterDto>(roster);

        calls.Should().Be(topLevelMap + roster.Members.Count, "a repeated source still passes through the pipeline");
        result.Members[1].Should().BeSameAs(result.Members[0]);
    }

    // ── Source objects that contain themselves ──────────────────────────────

    [Fact]
    public void Map_SourceThatContainsItselfIntoStruct_StopsAndTheElementIsACopyWithoutChildren()
    {
        var mapper = MapperFor(p => p.Add<IdentityNode, IdentityStructNode>());
        var node = new IdentityNode();
        node.Children.Add(node);

        var result = mapper.Map<IdentityNode, IdentityStructNode>(node);

        result.Children.Should().ContainSingle().Which.Children.Should().BeNull(
            "the list got a copy of the box made before the box's own Children was assigned");
    }

    [Fact]
    public void Map_OneObjectThroughBaseAndDerivedMembers_GivesOneDestinationInstance()
    {
        var result = MapKennelHoldingOneDog();

        result.AsDog.Should().BeSameAs(result.AsAnimal);
        result.AsAnimal.Name.Should().Be(DogName);
    }

    [Fact]
    public void Map_OneObjectThroughBaseAndDerivedMembers_BuildsTheInstanceWithTheMapOfTheFirstMemberReached()
    {
        var result = MapKennelHoldingOneDog();

        result.AsAnimal.MappedBy.Should().Be(nameof(IdentityAnimal), "the member declared first is mapped first");
    }

    // ── Which map serves a pair ─────────────────────────────────────────────

    [Fact]
    public void Map_ChildPairServedOnlyByGeneratedRegistry_MapsInsideRuntimeParentAndShares()
    {
        GeneratedMapRegistry.Register<IdentityGeneratedChild, IdentityGeneratedChildDto>((s, d) => d.Name = s.Name);
        var mapper = MapperFor(p => p.Add<IdentityGeneratedParent, IdentityGeneratedParentDto>());
        var child = new IdentityGeneratedChild { Name = ItemName };

        var result = mapper.Map<IdentityGeneratedParent, IdentityGeneratedParentDto>(
            new IdentityGeneratedParent { Child = child, Children = [child, child] });

        result.Child.Name.Should().Be(ItemName);
        result.Children.Should().HaveCount(2).And.OnlyContain(c => ReferenceEquals(c, result.Child));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Map_ChildPairDeclaredTwice_UsesTheLastDeclarationInsideTheParent(bool parentDeclaredFirst)
    {
        var mapper = MapperFor(p =>
        {
            if (parentDeclaredFirst) p.Add<IdentityBundle, IdentityBundleDto>();
            p.Add<IdentityItem, IdentityItemDto>();
            p.Add<IdentityItem, IdentityItemDto>().ForMember(d => d.Name, o => o.MapFrom(s => s.Name.ToUpperInvariant()));
            if (!parentDeclaredFirst) p.Add<IdentityBundle, IdentityBundleDto>();
        });

        var result = mapper.Map<IdentityBundle, IdentityBundleDto>(BundleOf(new IdentityItem { Name = ItemName }));

        var expected = ItemName.ToUpperInvariant();
        result.First.Name.Should().Be(expected);
        result.Items.Should().OnlyContain(i => i.Name == expected);
    }

    [Fact]
    public void Map_GeneratedFactoryRegisteredAfterCreateMapperBeforeFirstCall_IsUsed()
    {
        var mapper = MapperFor(p => p.Add<IdentityItem, IdentityItemDto>());
        RegisterFactoryRoute();

        var result = mapper.Map<IdentityFactorySource, IdentityFactoryDto>(new IdentityFactorySource { Name = ItemName });

        result.Name.Should().Be(FactoryPrefix + ItemName);
    }

    // ── Dispatch routes ─────────────────────────────────────────────────────

    private static IMapper MapperWithRuntimeMap<TSource, TDestination>(Action<TSource, TDestination> afterMap)
        where TSource : class where TDestination : class
        => MapperFor(p => p.Add<TSource, TDestination>().AfterMap(afterMap));

    private static IMapper MapperWithoutRuntimeMap() => MapperFor(AddItemMap);

    private static IMapper MapperWithMiddlewareAndRuntimeMap<TSource, TDestination>(Action<TSource, TDestination> afterMap)
        where TSource : class where TDestination : class
        => ConfigurationFor(p => p.Add<TSource, TDestination>().AfterMap(afterMap), cfg => cfg.Use<CountingMiddleware>()).CreateMapper();

    private static void RegisterFactoryRoute()
        => GeneratedMapRegistry.RegisterFactory<IdentityFactorySource, IdentityFactoryDto>(
            s => new IdentityFactoryDto { Name = FactoryPrefix + s.Name });

    private static string NameFrom(IMapper mapper, IdentityFactorySource source)
        => mapper.Map<IdentityFactorySource, IdentityFactoryDto>(source).Name;

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Map_TwoMappersAlternatingOnOnePair_EachKeepsItsOwnRoute(bool runtimeMapperCallsFirst)
    {
        RegisterFactoryRoute();
        var withRuntimeMap = MapperWithRuntimeMap<IdentityFactorySource, IdentityFactoryDto>((_, d) => d.Name = RuntimeMapName);
        var factoryOnly = MapperWithoutRuntimeMap();
        var source = new IdentityFactorySource { Name = ItemName };
        var runtime = (Mapper: withRuntimeMap, Expected: RuntimeMapName);
        var factory = (Mapper: factoryOnly, Expected: FactoryPrefix + ItemName);
        var (first, second) = runtimeMapperCallsFirst ? (runtime, factory) : (factory, runtime);

        for (var round = 0; round < AlternationRounds; round++)
        {
            NameFrom(first.Mapper, source).Should().Be(first.Expected);
            NameFrom(first.Mapper, source).Should().Be(first.Expected, "the repeat call is the slot hit");
            NameFrom(second.Mapper, source).Should().Be(second.Expected);
            NameFrom(second.Mapper, source).Should().Be(second.Expected, "the repeat call is the slot hit");
        }
    }

    [Fact]
    public void Map_FactoryPair_LeavesTheMappersTokenInTheSlotForItsRepeatCall()
    {
        RegisterFactoryRoute();
        FactorySlot<IdentityFactorySource, IdentityFactoryDto>.Route = null;
        var first = MapperWithoutRuntimeMap();
        var second = MapperWithoutRuntimeMap();
        var source = new IdentityFactorySource { Name = ItemName };

        NameFrom(first, source);
        var firstOwner = FactorySlot<IdentityFactorySource, IdentityFactoryDto>.Route?.Owner;
        NameFrom(second, source);
        var secondOwner = FactorySlot<IdentityFactorySource, IdentityFactoryDto>.Route?.Owner;
        NameFrom(first, source);
        var ownerAfterFirstMapsAgain = FactorySlot<IdentityFactorySource, IdentityFactoryDto>.Route?.Owner;

        firstOwner.Should().NotBeNull("the first call of a factory pair fills the slot");
        secondOwner.Should().NotBeNull().And.NotBeSameAs(firstOwner, "a second configuration takes the slot over");
        ownerAfterFirstMapsAgain.Should().BeSameAs(firstOwner, "a mapper's own route finds its token again");
    }

    [Fact]
    public void Map_TwoMappersOfOneConfigurationOnAFactoryPair_ShareTheSlotsToken()
    {
        RegisterFactoryRoute();
        FactorySlot<IdentityFactorySource, IdentityFactoryDto>.Route = null;
        var config = ConfigurationFor(AddItemMap);
        var first = config.CreateMapper(new FixedServiceProvider());
        var second = config.CreateMapper(new FixedServiceProvider());
        var source = new IdentityFactorySource { Name = ItemName };

        NameFrom(first, source);
        var firstOwner = FactorySlot<IdentityFactorySource, IdentityFactoryDto>.Route?.Owner;
        NameFrom(second, source);
        var secondOwner = FactorySlot<IdentityFactorySource, IdentityFactoryDto>.Route?.Owner;

        firstOwner.Should().NotBeNull();
        secondOwner.Should().BeSameAs(firstOwner, "a mapper per scope finds the route its sibling left, so the slot is not rewritten");
    }

    [Fact]
    public void Map_MiddlewareMapperAlternatingWithAPlainMapperOnOnePair_EachKeepsItsOwnRoute()
    {
        RegisterFactoryRoute();
        var withMiddleware = MapperWithMiddlewareAndRuntimeMap<IdentityFactorySource, IdentityFactoryDto>((_, d) => d.Name = RuntimeMapName);
        var plain = MapperWithoutRuntimeMap();
        var source = new IdentityFactorySource { Name = ItemName };

        for (var round = 0; round < AlternationRounds; round++)
        {
            NameFrom(withMiddleware, source).Should().Be(RuntimeMapName);
            NameFrom(plain, source).Should().Be(FactoryPrefix + ItemName);
        }
    }

    [Fact]
    public void Map_TwoMappersOnOnePairFromParallelThreads_EachKeepsItsOwnRoute()
    {
        RegisterFactoryRoute();
        var withRuntimeMap = MapperWithRuntimeMap<IdentityFactorySource, IdentityFactoryDto>((_, d) => d.Name = RuntimeMapName);
        var factoryOnly = MapperWithoutRuntimeMap();
        var source = new IdentityFactorySource { Name = ItemName };
        var wrongResults = new ConcurrentBag<string>();

        Parallel.For(0, ParallelCalls, call =>
        {
            var useRuntimeMap = call % 2 == 0;
            var name = NameFrom(useRuntimeMap ? withRuntimeMap : factoryOnly, source);
            var expected = useRuntimeMap ? RuntimeMapName : FactoryPrefix + ItemName;
            if (name != expected) wrongResults.Add(name);
        });

        wrongResults.Should().BeEmpty();
    }

    [Fact]
    public void Map_FactoryRegisteredAfterACallThatFoundNoRoute_IsUsedOnTheNextCall()
    {
        var mapper = MapperWithoutRuntimeMap();
        var source = new LateRouteSource { Name = ItemName };
        var firstCall = () => mapper.Map<LateRouteSource, LateRouteDto>(source);
        firstCall.Should().Throw<DeltaMapperException>();

        GeneratedMapRegistry.RegisterFactory<LateRouteSource, LateRouteDto>(s => new LateRouteDto { Name = FactoryPrefix + s.Name });

        mapper.Map<LateRouteSource, LateRouteDto>(source).Name.Should().Be(FactoryPrefix + ItemName);
    }

    [Fact]
    public void Map_PairFirstMetByAnotherMapperAfterThisOneStarted_MapsOnThisMapperToo()
    {
        var earlyMapper = MapperFor(p =>
        {
            AddItemMap(p);
            p.Add<GrownRouteSource, GrownRouteDto>();
        });
        earlyMapper.Map<IdentityItem, IdentityItemDto>(new IdentityItem { Name = ItemName });
        // The pair's index is first assigned here, past the early mapper's array, so its first call must grow it.
        var laterMapper = MapperFor(p => p.Add<GrownRouteSource, GrownRouteDto>());
        laterMapper.Map<GrownRouteSource, GrownRouteDto>(new GrownRouteSource { Name = OtherItemName });

        var result = earlyMapper.Map<GrownRouteSource, GrownRouteDto>(new GrownRouteSource { Name = ItemName });

        result.Name.Should().Be(ItemName);
    }

    [Fact]
    public void Map_PairWhoseIndexIsInsideTheArrayButNotYetUsed_MapsOnThisMapper()
    {
        PairIndex<LowIndexSource, LowIndexDto>.Value.Should().BeLessThan(PairIndex<HighIndexSource, HighIndexDto>.Value);
        var mapper = MapperFor(p =>
        {
            p.Add<LowIndexSource, LowIndexDto>();
            p.Add<HighIndexSource, HighIndexDto>();
        });
        mapper.Map<HighIndexSource, HighIndexDto>(new HighIndexSource { Name = OtherItemName });

        var result = mapper.Map<LowIndexSource, LowIndexDto>(new LowIndexSource { Name = ItemName });

        result.Name.Should().Be(ItemName);
    }

    [Fact]
    public void Map_DistinctPairsFirstCalledFromParallelThreadsOnOneMapper_EachGetsItsOwnResult()
    {
        var firstCalls = new Func<IMapper, bool>[]
        {
            FirstCallOf<int>(), FirstCallOf<long>(), FirstCallOf<byte>(), FirstCallOf<bool>(),
            FirstCallOf<string>(), FirstCallOf<object>(), FirstCallOf<Uri>(), FirstCallOf<Version>(),
        };
        var wrongResults = new ConcurrentBag<int>();

        for (var round = 0; round < FirstCallRounds; round++)
        {
            var mapper = MapperFor(AddSlotMaps);
            Parallel.For(0, firstCalls.Length, new ParallelOptions { MaxDegreeOfParallelism = firstCalls.Length }, pair =>
            {
                if (!firstCalls[pair](mapper)) wrongResults.Add(pair);
            });
        }

        wrongResults.Should().BeEmpty();
    }

    private static void AddSlotMaps(MapsProfile p)
    {
        p.Add<SlotSource<int>, SlotDto<int>>();
        p.Add<SlotSource<long>, SlotDto<long>>();
        p.Add<SlotSource<byte>, SlotDto<byte>>();
        p.Add<SlotSource<bool>, SlotDto<bool>>();
        p.Add<SlotSource<string>, SlotDto<string>>();
        p.Add<SlotSource<object>, SlotDto<object>>();
        p.Add<SlotSource<Uri>, SlotDto<Uri>>();
        p.Add<SlotSource<Version>, SlotDto<Version>>();
    }

    private static Func<IMapper, bool> FirstCallOf<TMarker>()
        => mapper =>
        {
            var result = mapper.Map<SlotSource<TMarker>, SlotDto<TMarker>>(new SlotSource<TMarker> { Name = ItemName });
            return result.GetType() == typeof(SlotDto<TMarker>) && result.Name == ItemName;
        };

    // ── Middleware and hooks ────────────────────────────────────────────────

    [Fact]
    public void Map_WithMiddleware_RunsOncePerMapIncludingNestedAndRepeatedElements()
    {
        var mapper = CountingBundleMapper();
        var bundle = BundleOf(new IdentityItem { Name = ItemName });
        const int topLevelMap = 1;
        const int nestedMembers = 2;
        var listElements = bundle.Items.Count;

        var calls = CallsDuring(() => mapper.Map<IdentityBundle, IdentityBundleDto>(bundle));

        calls.Should().Be(topLevelMap + nestedMembers + listElements, "a repeated source still passes through the pipeline");
    }

    [Fact]
    public void Map_WithMiddleware_StillGivesOneDestinationInstanceForOneSourceChild()
    {
        var result = CountingBundleMapper().Map<IdentityBundle, IdentityBundleDto>(BundleOf(new IdentityItem { Name = ItemName }));

        result.Second.Should().BeSameAs(result.First);
        result.Items[0].Should().BeSameAs(result.First);
        result.Items[1].Should().BeSameAs(result.First);
    }

    [Fact]
    public void Map_CollectionOverloadsWithMiddleware_RunOncePerElement()
    {
        var mapper = CountingBundleMapper();
        var item = new IdentityItem { Name = ItemName };
        var elements = new List<IdentityItem> { item, item, new() { Name = OtherItemName } };

        var enumerableCalls = CallsDuring(() => mapper.Map<IdentityItem, IdentityItemDto>(elements));
        var objectCalls = CallsDuring(() => mapper.Map<List<IdentityItemDto>>(elements));

        enumerableCalls.Should().Be(elements.Count);
        objectCalls.Should().Be(elements.Count);
    }

    [Fact]
    public void Map_HooksThatCallMapOnTheSameMapper_GetIndependentCorrectResults()
    {
        var slot = new MapperSlot();
        List<IdentityItemDto> hookResults = [];
        var mapper = MapperFor(p =>
        {
            p.Add<IdentityItem, IdentityItemDto>();
            p.Add<IdentityBundle, IdentityBundleDto>()
                .BeforeMap((s, d) => hookResults.Add(slot.Value.Map<IdentityItem, IdentityItemDto>(s.First)))
                .AfterMap((s, d) => hookResults.Add(slot.Value.Map<IdentityItem, IdentityItemDto>(s.First)));
        });
        slot.Value = mapper;

        var result = mapper.Map<IdentityBundle, IdentityBundleDto>(BundleOf(new IdentityItem { Name = ItemName }));

        hookResults.Should().HaveCount(2).And.OnlyContain(r => r.Name == ItemName);
        hookResults.Should().NotContain(r => ReferenceEquals(r, result.First), "each hook call has its own mapping state");
        hookResults[1].Should().NotBeSameAs(hookResults[0]);
    }
}
