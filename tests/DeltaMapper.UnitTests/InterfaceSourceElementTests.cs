using DeltaMapper.Middleware;
using DeltaMapper.Runtime;
using FluentAssertions;
using Xunit;
using static DeltaMapper.UnitTests.InterfaceSourceMemberTests;

namespace DeltaMapper.UnitTests;

public class InterfaceSourceElementTests
{
    public readonly struct Gate(string city) : IPlace
    {
        public string City { get; } = city;
    }

    public class Itinerary
    {
        public List<IPlace> Stops { get; set; } = [];
    }

    public class ItineraryDto
    {
        public List<PlaceDto> Stops { get; set; } = [];
    }

    public class ItineraryArrayDto
    {
        public PlaceDto[] Stops { get; set; } = [];
    }

    public class LazyItinerary
    {
        public IEnumerable<IPlace> Stops { get; set; } = [];
    }

    public class Atlas
    {
        public Dictionary<string, IPlace> Places { get; set; } = [];
    }

    public class AtlasDto
    {
        public Dictionary<string, PlaceDto> Places { get; set; } = [];
    }

    private sealed class CountingMiddleware : IMappingMiddleware
    {
        public static List<Type> Destinations { get; } = [];

        public object Map(object source, Type destType, MapperContext ctx, Func<object> next)
        {
            Destinations.Add(destType);
            return next();
        }
    }

    public class Checkpoint
    {
        public IPlace Place { get; set; } = null!;
    }

    private static IMapper MapperWith(Action<MapsProfile> maps) => TestMappers.MapperFor(maps);

    private static void OnlyTheInterfaceMap(MapsProfile maps)
    {
        maps.Add<IPlace, PlaceDto>();
        maps.Add<Itinerary, ItineraryDto>();
    }

    private static void OnlyTheImplementationMaps(MapsProfile maps)
    {
        maps.Add<Place, PlaceDto>();
        maps.Add<Itinerary, ItineraryDto>();
        maps.Add<Itinerary, ItineraryArrayDto>();
        maps.Add<LazyItinerary, ItineraryArrayDto>();
    }

    [Fact]
    public void Map_ListOfInterfaceElementsWithOnlyTheInterfaceMap_MapsEachElementThroughIt()
    {
        var mapper = MapperWith(OnlyTheInterfaceMap);

        var result = mapper.Map<Itinerary, ItineraryDto>(new Itinerary { Stops = [new Place { City = "Lima" }, new Hotel { City = "Cusco" }] });

        result.Stops.Select(stop => stop.City).Should().Equal("Lima", "Cusco");
    }

    [Fact]
    public void Map_ListOfInterfaceElementsWithOnlyImplementationMaps_MapsEachThroughItsInstanceMap()
    {
        var mapper = MapperWith(OnlyTheImplementationMaps);
        var itinerary = new Itinerary { Stops = [new Place { City = "Lima" }, new SpecialPlace { City = "Cusco" }] };

        var result = mapper.Map<Itinerary, ItineraryDto>(itinerary);

        result.Stops.Select(stop => stop.City).Should().Equal("Lima", "Cusco");
    }

    [Fact]
    public void Map_InterfaceElementWhoseTypeHasNoMapNextToMappedOnes_ThrowsNoMappingRegistered()
    {
        var mapper = MapperWith(OnlyTheImplementationMaps);
        var itinerary = new Itinerary { Stops = [new Place { City = "Lima" }, new Villa { City = "Cusco" }] };

        var map = () => mapper.Map<Itinerary, ItineraryDto>(itinerary);

        map.Should().Throw<DeltaMapperException>().WithMessage("*No mapping registered*");
    }

    [Fact]
    public void Map_InterfaceElementsWithBothMaps_TheInterfaceMapRuns()
    {
        var mapper = MapperWith(maps =>
        {
            maps.Add<IPlace, PlaceDto>().AfterMap((_, d) => d.City += " by interface");
            maps.Add<Place, PlaceDto>().AfterMap((_, d) => d.City += " by class");
            maps.Add<Itinerary, ItineraryDto>();
        });

        var result = mapper.Map<Itinerary, ItineraryDto>(new Itinerary { Stops = [new Place { City = "Lima" }] });

        result.Stops.Single().City.Should().Be("Lima by interface");
    }

    [Fact]
    public void Map_NullInterfaceElement_StaysNull()
    {
        var mapper = MapperWith(OnlyTheImplementationMaps);

        var result = mapper.Map<Itinerary, ItineraryDto>(new Itinerary { Stops = [new Place { City = "Lima" }, null!] });

        result.Stops.Should().HaveCount(2);
        result.Stops[1].Should().BeNull();
    }

    [Fact]
    public void Map_InterfaceElementsIntoAnArrayMember_MapsEachThroughItsInstanceMap()
    {
        var mapper = MapperWith(OnlyTheImplementationMaps);

        var result = mapper.Map<Itinerary, ItineraryArrayDto>(new Itinerary { Stops = [new Place { City = "Lima" }] });

        result.Stops.Select(stop => stop.City).Should().Equal("Lima");
    }

    [Fact]
    public void Map_LazyInterfaceElementsIntoAnArrayMember_MapsEachThroughItsInstanceMap()
    {
        var mapper = MapperWith(OnlyTheImplementationMaps);
        var source = new LazyItinerary { Stops = new[] { new Place { City = "Lima" } }.Select(place => (IPlace)place) };

        var result = mapper.Map<LazyItinerary, ItineraryArrayDto>(source);

        result.Stops.Select(stop => stop.City).Should().Equal("Lima");
    }

    [Fact]
    public void Map_InterfaceElementsIntoAnExistingDestination_ReplacesTheListWithMappedElements()
    {
        var mapper = MapperWith(OnlyTheImplementationMaps);
        var destination = new ItineraryDto { Stops = [new PlaceDto { City = "old" }] };

        mapper.Map(new Itinerary { Stops = [new Place { City = "Lima" }] }, destination);

        destination.Stops.Select(stop => stop.City).Should().Equal("Lima");
    }

    [Fact]
    public void Map_RootListOfInterfaceElementsWithOnlyImplementationMaps_MapsEachThroughItsInstanceMap()
    {
        var mapper = MapperWith(maps => maps.Add<Place, PlaceDto>());
        List<IPlace> places = [new Place { City = "Lima" }, new SpecialPlace { City = "Cusco" }];

        var result = mapper.Map<List<PlaceDto>>(places);

        result.Select(place => place.City).Should().Equal("Lima", "Cusco");
    }

    [Fact]
    public void Map_RootListOfInterfaceElementsIntoAnArray_MapsEachThroughItsInstanceMap()
    {
        var mapper = MapperWith(maps => maps.Add<Place, PlaceDto>());
        List<IPlace> places = [new Place { City = "Lima" }];

        var result = mapper.Map<PlaceDto[]>(places);

        result.Select(place => place.City).Should().Equal("Lima");
    }

    [Fact]
    public void Map_RootListOfInterfaceElementsWithNoImplementationMap_ThrowsNoMappingRegistered()
    {
        var mapper = MapperWith(maps => maps.Add<Lot, PlaceDto>());
        List<IPlace> places = [new Place { City = "Lima" }];

        var map = () => mapper.Map<List<PlaceDto>>(places);

        map.Should().Throw<DeltaMapperException>().WithMessage("*No mapping registered*");
    }

    [Fact]
    public void Map_MapFromReturningAnInterfaceHeldAsAStruct_MapsThroughTheStructMap()
    {
        var mapper = MapperWith(maps =>
        {
            maps.Add<Gate, PlaceDto>();
            maps.Add<Checkpoint, WrapperDto>().ForMember(d => d.Place, o => o.MapFrom(c => c.Place));
        });

        var result = mapper.Map<Checkpoint, WrapperDto>(new Checkpoint { Place = new Gate("Lima") });

        result.Place.City.Should().Be("Lima");
    }

    [Fact]
    public void Map_InterfaceMemberHeldAsAStruct_MapsThroughTheStructMap()
    {
        var mapper = MapperWith(maps =>
        {
            maps.Add<Gate, PlaceDto>();
            maps.Add<Visit, VisitDto>();
        });

        var result = mapper.Map<Visit, VisitDto>(new Visit { Place = new Gate("Lima") });

        result.Place.City.Should().Be("Lima");
    }

    [Fact]
    public void AssertConfigurationIsValid_InterfaceMemberWhoseOnlyImplementationMapIsAStruct_CountsItAsMapped()
    {
        var configuration = TestMappers.ConfigurationFor(maps =>
        {
            maps.Add<Gate, PlaceDto>();
            maps.Add<Visit, VisitDto>();
        });

        var validate = configuration.AssertConfigurationIsValid;

        validate.Should().NotThrow();
    }

    [Fact]
    public void Map_InterfaceElementsHeldAsStructsWithOnlyTheStructMap_MapsEachThroughIt()
    {
        var mapper = MapperWith(maps =>
        {
            maps.Add<Gate, PlaceDto>();
            maps.Add<Itinerary, ItineraryDto>();
        });

        var result = mapper.Map<Itinerary, ItineraryDto>(new Itinerary { Stops = [new Gate("Lima"), new Gate("Cusco")] });

        result.Stops.Select(stop => stop.City).Should().Equal("Lima", "Cusco");
    }

    [Fact]
    public void Map_RootListOfInterfaceElementsHeldAsStructs_MapsEachThroughTheStructMap()
    {
        var mapper = MapperWith(maps => maps.Add<Gate, PlaceDto>());
        List<IPlace> places = [new Gate("Lima")];

        var result = mapper.Map<List<PlaceDto>>(places);

        result.Select(place => place.City).Should().Equal("Lima");
    }

    [Fact]
    public void Map_TypedListOfInterfaceElementsWithOnlyImplementationMaps_MapsEachThroughItsInstanceMap()
    {
        var mapper = MapperWith(maps =>
        {
            maps.Add<Place, PlaceDto>();
            maps.Add<Hotel, PlaceDto>().ForMember(d => d.City, o => o.MapFrom(h => h.City + " Hotel"));
        });
        IPlace[] places = [new Place { City = "Lima" }, new Hotel { City = "Cusco" }, new Place { City = "Ica" }];

        var first = mapper.Map<IPlace, PlaceDto>(places);
        var second = mapper.Map<IPlace, PlaceDto>(places);

        first.Select(place => place.City).Should().Equal("Lima", "Cusco Hotel", "Ica");
        second.Select(place => place.City).Should().Equal(first.Select(place => place.City));
    }

    [Fact]
    public void Map_TypedListOfInterfaceElementsWithBothMaps_TheInterfaceMapRuns()
    {
        var mapper = MapperWith(maps =>
        {
            maps.Add<IPlace, PlaceDto>().AfterMap((_, d) => d.City += " by interface");
            maps.Add<Place, PlaceDto>().AfterMap((_, d) => d.City += " by class");
        });

        var result = mapper.Map<IPlace, PlaceDto>([new Place { City = "Lima" }]);

        result.Single().City.Should().Be("Lima by interface");
    }

    [Fact]
    public void Map_TypedListWithAnInterfaceElementWhoseTypeHasNoMap_ThrowsNoMappingRegistered()
    {
        var mapper = MapperWith(maps => maps.Add<Place, PlaceDto>());

        var map = () => mapper.Map<IPlace, PlaceDto>([new Place { City = "Lima" }, new Villa { City = "Cusco" }]);

        map.Should().Throw<DeltaMapperException>().WithMessage("*No mapping registered*");
    }

    [Fact]
    public void Map_TypedListOfInterfaceElementsWithMiddleware_RunsTheMiddlewareOncePerElement()
    {
        CountingMiddleware.Destinations.Clear();
        var configuration = TestMappers.ConfigurationFor(
            maps => maps.Add<Place, PlaceDto>(), cfg => cfg.Use<CountingMiddleware>());

        configuration.CreateMapper().Map<IPlace, PlaceDto>([new Place { City = "Lima" }, new Place { City = "Cusco" }]);

        CountingMiddleware.Destinations.Should().Equal(typeof(PlaceDto), typeof(PlaceDto));
    }

    [Fact]
    public void Map_DictionaryOfInterfaceValuesWithOnlyImplementationMaps_MapsEachValueThroughItsInstanceMap()
    {
        var mapper = MapperWith(maps =>
        {
            maps.Add<Place, PlaceDto>();
            maps.Add<Atlas, AtlasDto>();
        });
        var atlas = new Atlas { Places = new Dictionary<string, IPlace> { ["home"] = new Place { City = "Lima" } } };

        var result = mapper.Map<Atlas, AtlasDto>(atlas);

        result.Places["home"].City.Should().Be("Lima");
    }

    [Fact]
    public void Map_DictionaryValueWhoseTypeHasNoMap_ThrowsNoMappingRegistered()
    {
        var mapper = MapperWith(maps =>
        {
            maps.Add<Place, PlaceDto>();
            maps.Add<Atlas, AtlasDto>();
        });
        var atlas = new Atlas { Places = new Dictionary<string, IPlace> { ["home"] = new Place { City = "Lima" }, ["villa"] = new Villa { City = "Cusco" } } };

        var map = () => mapper.Map<Atlas, AtlasDto>(atlas);

        map.Should().Throw<DeltaMapperException>().WithMessage("*No mapping registered*");
    }
}
