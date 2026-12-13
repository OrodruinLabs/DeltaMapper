using DeltaMapper.Middleware;
using DeltaMapper.Runtime;
using DeltaMapper.UnitTests.TestModels;
using FluentAssertions;
using Xunit;

namespace DeltaMapper.UnitTests;

/// <summary>Pins how a runtime Map shares, repeats and counts mapped objects, so a faster path keeps them.</summary>
[Collection("GeneratedMapRegistry")]
public class RuntimeIdentityCharacterizationTests
{
    private const string ItemName = "alpha";
    private const string OtherItemName = "beta";
    private const string TagLabel = "x";
    private const string DogName = "rex";
    private const string FactoryPrefix = "factory:";

    private sealed class MapsProfile : Profile
    {
        public MapsProfile(Action<MapsProfile> configure) => configure(this);
        public IMappingExpression<TSrc, TDst> Add<TSrc, TDst>() => CreateMap<TSrc, TDst>();
    }

    private sealed class MapperSlot
    {
        private IMapper? _mapper;

        public IMapper Value
        {
            get => _mapper ?? throw new InvalidOperationException("The mapper is not created yet.");
            set => _mapper = value;
        }
    }

    private sealed class CountingMiddleware : IMappingMiddleware
    {
        public static int Calls;

        public object Map(object source, Type destType, MapperContext ctx, Func<object> next)
        {
            Interlocked.Increment(ref Calls);
            return next();
        }
    }

    private static void AddBundleMaps(MapsProfile profile)
    {
        profile.Add<IdentityItem, IdentityItemDto>();
        profile.Add<IdentityBundle, IdentityBundleDto>();
    }

    private static IMapper MapperFor(Action<MapsProfile> maps)
        => MapperConfiguration.Create(cfg => cfg.AddProfile(new MapsProfile(maps))).CreateMapper();

    private static IMapper BundleMapper() => MapperFor(AddBundleMaps);

    private static IMapper CountingBundleMapper()
        => MapperConfiguration.Create(cfg =>
        {
            cfg.AddProfile(new MapsProfile(AddBundleMaps));
            cfg.Use<CountingMiddleware>();
        }).CreateMapper();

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
        CountingMiddleware.Calls = 0;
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

    public delegate IdentityBundleDto MapOntoExisting(IMapper mapper, IdentityBundle source, IdentityBundleDto destination);

    public static TheoryData<string, MapOntoExisting> ExistingDestinationOverloads => new()
    {
        { "Map<TSource, TDestination>(source, destination)", (m, s, d) => m.Map<IdentityBundle, IdentityBundleDto>(s, d) },
        { "Map<TDestination>(object, destination)", (m, s, d) => m.Map<IdentityBundleDto>((object)s, d) },
        { "Map(object, object)", (m, s, d) => (IdentityBundleDto)m.Map((object)s, (object)d) },
    };

    [Theory]
    [MemberData(nameof(ExistingDestinationOverloads))]
    public void Map_OntoExistingDestination_GivesOneInstanceForOneSourceChild(string overload, MapOntoExisting map)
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
        GeneratedMapRegistry.RegisterFactory<IdentityFactorySource, IdentityFactoryDto>(
            s => new IdentityFactoryDto { Name = FactoryPrefix + s.Name });

        var result = mapper.Map<IdentityFactorySource, IdentityFactoryDto>(new IdentityFactorySource { Name = ItemName });

        result.Name.Should().Be(FactoryPrefix + ItemName);
    }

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
