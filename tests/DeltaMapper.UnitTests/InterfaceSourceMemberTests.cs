using System.Linq.Expressions;
using DeltaMapper.Middleware;
using DeltaMapper.Runtime;
using FluentAssertions;
using Xunit;

namespace DeltaMapper.UnitTests;

public class InterfaceSourceMemberTests
{
    public interface IPlace
    {
        string City { get; }
    }

    public class Place : IPlace
    {
        public string City { get; set; } = "";
    }

    public class PlaceDto
    {
        public string City { get; set; } = "";
    }

    public class Visit
    {
        public IPlace Place { get; set; } = null!;
    }

    public class VisitDto
    {
        public PlaceDto Place { get; set; } = null!;
    }

    public class Hotel : IPlace
    {
        public string City { get; set; } = "";
        public int Stars { get; set; }
    }

    public class Villa : IPlace
    {
        public string City { get; set; } = "";
    }

    public class SpecialPlace : Place;

    public class Lot
    {
        public string City { get; set; } = "";
    }

    public class Annex : Lot, IPlace;

    public class Tour
    {
        public List<Visit> Visits { get; set; } = [];
    }

    public class TourDto
    {
        public List<VisitDto> Visits { get; set; } = [];
    }

    public interface INode
    {
        string Name { get; }
        INode? Next { get; }
    }

    public class Node : INode
    {
        public string Name { get; set; } = "";
        public INode? Next { get; set; }
    }

    public class NodeDto
    {
        public string Name { get; set; } = "";
        public NodeDto? Next { get; set; }
    }

    public class Wrapper
    {
        public IPlace Held { get; set; } = null!;
    }

    public class WrapperDto
    {
        public PlaceDto Place { get; set; } = null!;
    }

    public class PeopleSource
    {
        public IReadOnlyList<Place> People { get; set; } = [];
    }

    public class PeopleSet
    {
        public HashSet<PlaceDto> People { get; set; } = [];
    }

    public record VisitRecord(PlaceDto Place);

    public class VisitSameType
    {
        public IPlace Place { get; set; } = null!;
    }

    private sealed class ConcreteMapProfile : Profile
    {
        public ConcreteMapProfile()
        {
            CreateMap<Place, PlaceDto>();
            CreateMap<Visit, VisitDto>();
        }
    }

    private sealed class InterfaceMapProfile : Profile
    {
        public InterfaceMapProfile()
        {
            CreateMap<IPlace, PlaceDto>();
            CreateMap<Visit, VisitDto>();
        }
    }

    private sealed class SameTypeProfile : Profile
    {
        public SameTypeProfile() => CreateMap<Visit, VisitSameType>();
    }

    private sealed class TwoImplementationsProfile : Profile
    {
        public TwoImplementationsProfile()
        {
            CreateMap<Place, PlaceDto>();
            CreateMap<Hotel, PlaceDto>().ForMember(d => d.City, o => o.MapFrom(h => h.City + " Hotel"));
            CreateMap<Visit, VisitDto>();
        }
    }

    private sealed class NoPlaceMapProfile : Profile
    {
        public NoPlaceMapProfile() => CreateMap<Visit, VisitDto>();
    }

    private sealed class RecordProfile : Profile
    {
        public RecordProfile()
        {
            CreateMap<Place, PlaceDto>();
            CreateMap<Visit, VisitRecord>();
        }
    }

    [Fact]
    public void Map_InterfaceTypedSourceMember_MapsConcreteInstanceThroughRegisteredMap()
    {
        var mapper = MapperConfiguration.Create(cfg => cfg.AddProfile<ConcreteMapProfile>()).CreateMapper();

        var result = mapper.Map<Visit, VisitDto>(new Visit { Place = new Place { City = "Lima" } });

        result.Place.Should().NotBeNull();
        result.Place.City.Should().Be("Lima");
    }

    [Fact]
    public void Map_InterfaceTypedSourceMember_MapsConcreteInstanceThroughInterfaceMap()
    {
        var mapper = MapperConfiguration.Create(cfg => cfg.AddProfile<InterfaceMapProfile>()).CreateMapper();

        var result = mapper.Map<Visit, VisitDto>(new Visit { Place = new Place { City = "Lima" } });

        result.Place.Should().NotBeNull();
        result.Place.City.Should().Be("Lima");
    }

    [Fact]
    public void Map_SameInterfaceTypeOnBothSides_CopiesTheReference()
    {
        var mapper = MapperConfiguration.Create(cfg => cfg.AddProfile<SameTypeProfile>()).CreateMapper();
        var place = new Place { City = "Lima" };

        var result = mapper.Map<Visit, VisitSameType>(new Visit { Place = place });

        result.Place.Should().BeSameAs(place);
    }

    [Fact]
    public void Map_InterfaceTypedSourceMember_UsesTheMapOfTheInstancesOwnType()
    {
        var mapper = MapperConfiguration.Create(cfg => cfg.AddProfile<TwoImplementationsProfile>()).CreateMapper();

        var fromPlace = mapper.Map<Visit, VisitDto>(new Visit { Place = new Place { City = "Lima" } });
        var fromHotel = mapper.Map<Visit, VisitDto>(new Visit { Place = new Hotel { City = "Lima" } });

        fromPlace.Place.City.Should().Be("Lima");
        fromHotel.Place.City.Should().Be("Lima Hotel");
    }

    [Fact]
    public void Map_NullInterfaceTypedSourceMember_LeavesTheDestinationMemberNull()
    {
        var mapper = MapperConfiguration.Create(cfg => cfg.AddProfile<ConcreteMapProfile>()).CreateMapper();

        var result = mapper.Map<Visit, VisitDto>(new Visit { Place = null! });

        result.Place.Should().BeNull();
    }

    [Fact]
    public void Map_InterfaceTypedSourceMemberWithNoMapForIt_LeavesTheDestinationMemberUnset()
    {
        var mapper = MapperConfiguration.Create(cfg => cfg.AddProfile<NoPlaceMapProfile>()).CreateMapper();

        var result = mapper.Map<Visit, VisitDto>(new Visit { Place = new Place { City = "Lima" } });

        result.Place.Should().BeNull();
    }

    [Fact]
    public void Map_InterfaceTypedSourceMember_FeedsAConstructorParameter()
    {
        var mapper = MapperConfiguration.Create(cfg => cfg.AddProfile<RecordProfile>()).CreateMapper();

        var result = mapper.Map<Visit, VisitRecord>(new Visit { Place = new Place { City = "Lima" } });

        result.Place.City.Should().Be("Lima");
    }

    private sealed class BothMapsProfile : Profile
    {
        public BothMapsProfile()
        {
            CreateMap<IPlace, PlaceDto>().AfterMap((_, d) => d.City += " by interface");
            CreateMap<Place, PlaceDto>().AfterMap((_, d) => d.City += " by class");
            CreateMap<Visit, VisitDto>();
        }
    }

    private sealed class MappedAndUnmappedImplementationProfile : Profile
    {
        public MappedAndUnmappedImplementationProfile()
        {
            CreateMap<Place, PlaceDto>();
            CreateMap<Visit, VisitDto>();
            CreateMap<Tour, TourDto>();
        }
    }

    private sealed class MappedBaseProfile : Profile
    {
        public MappedBaseProfile()
        {
            CreateMap<Place, PlaceDto>();
            CreateMap<Lot, PlaceDto>();
            CreateMap<Visit, VisitDto>();
        }
    }

    private sealed class ReverseOfDtoProfile : Profile
    {
        public ReverseOfDtoProfile()
        {
            CreateMap<PlaceDto, Place>().ReverseMap();
            CreateMap<Visit, VisitDto>();
        }
    }

    private sealed class ReplacedReverseProfile : Profile
    {
        public ReplacedReverseProfile()
        {
            CreateMap<PlaceDto, Place>().ReverseMap();
            CreateMap<PlaceDto, Place>();
            CreateMap<Visit, VisitDto>();
        }
    }

    private sealed class NodeProfile : Profile
    {
        public NodeProfile() => CreateMap<Node, NodeDto>();
    }

    private sealed class MapFromProfile : Profile
    {
        public MapFromProfile()
        {
            CreateMap<Place, PlaceDto>();
            CreateMap<Wrapper, WrapperDto>().ForMember(d => d.Place, o => o.MapFrom(w => w.Held));
        }
    }

    private sealed class MapFromInterfaceMapProfile : Profile
    {
        public MapFromInterfaceMapProfile()
        {
            CreateMap<IPlace, PlaceDto>();
            CreateMap<Wrapper, WrapperDto>().ForMember(d => d.Place, o => o.MapFrom(w => w.Held));
        }
    }

    private sealed class UnbuildableCollectionProfile : Profile
    {
        public UnbuildableCollectionProfile()
        {
            CreateMap<Place, PlaceDto>();
            CreateMap<List<Place>, HashSet<PlaceDto>>();
            CreateMap<PeopleSource, PeopleSet>();
        }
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

    private static IMapper MapperWith<TProfile>() where TProfile : Profile, new()
        => MapperConfiguration.Create(cfg => cfg.AddProfile<TProfile>()).CreateMapper();

    [Fact]
    public void Map_InterfaceMapAndInstanceClassMapBothRegistered_TheInterfaceMapRuns()
    {
        var result = MapperWith<BothMapsProfile>().Map<Visit, VisitDto>(new Visit { Place = new Place { City = "Lima" } });

        result.Place.City.Should().Be("Lima by interface");
    }

    [Fact]
    public void Map_InstanceOfAnImplementationWithNoMap_LeavesTheMemberUnsetAndDoesNotThrow()
    {
        var mapper = MapperWith<MappedAndUnmappedImplementationProfile>();

        var result = mapper.Map<Visit, VisitDto>(new Visit { Place = new Villa { City = "Lima" } });

        result.Place.Should().BeNull();
    }

    [Fact]
    public void Map_ListOfVisitsHoldingMixedImplementations_MapsTheMappedOnesAndLeavesTheRestUnset()
    {
        var mapper = MapperWith<MappedAndUnmappedImplementationProfile>();
        var tour = new Tour
        {
            Visits = [new Visit { Place = new Place { City = "Lima" } }, new Visit { Place = new Villa { City = "Cusco" } }],
        };

        var result = mapper.Map<Tour, TourDto>(tour);

        result.Visits.Select(v => v.Place?.City).Should().Equal("Lima", null);
    }

    [Fact]
    public void Map_InstanceOfASubclassOfAMappedClass_MapsThroughTheNearestMappedBase()
    {
        var mapper = MapperWith<MappedAndUnmappedImplementationProfile>();

        var result = mapper.Map<Visit, VisitDto>(new Visit { Place = new SpecialPlace { City = "Lima" } });

        result.Place.City.Should().Be("Lima");
    }

    [Fact]
    public void Map_InstanceWhoseMappedBaseDoesNotImplementTheInterface_LeavesTheMemberUnset()
    {
        var result = MapperWith<MappedBaseProfile>().Map<Visit, VisitDto>(new Visit { Place = new Annex { City = "Lima" } });

        result.Place.Should().BeNull();
    }

    [Fact]
    public void Map_TypeConverterForTheInterface_WinsOverAMapForAnImplementation()
    {
        var mapper = MapperConfiguration.Create(cfg =>
        {
            cfg.AddProfile<ConcreteMapProfile>();
            cfg.CreateTypeConverter<IPlace, PlaceDto>(_ => new PlaceDto { City = "converted" });
        }).CreateMapper();

        var result = mapper.Map<Visit, VisitDto>(new Visit { Place = new Place { City = "Lima" } });

        result.Place.City.Should().Be("converted");
    }

    [Fact]
    public void Map_ImplementationMapRegisteredByReverseMap_CountsAsAMap()
    {
        var result = MapperWith<ReverseOfDtoProfile>().Map<Visit, VisitDto>(new Visit { Place = new Place { City = "Lima" } });

        result.Place.City.Should().Be("Lima");
    }

    [Fact]
    public void Map_ImplementationMapWhoseReverseMapWasReplaced_DoesNotCount()
    {
        var result = MapperWith<ReplacedReverseProfile>().Map<Visit, VisitDto>(new Visit { Place = new Place { City = "Lima" } });

        result.Place.Should().BeNull();
    }

    [Fact]
    public void GetProjection_InterfaceTypedSourceMember_StaysACastAsOnMapOnly1_3_1()
    {
        var configuration = MapperConfiguration.Create(cfg => cfg.AddProfile<InterfaceMapProfile>());

        var projection = configuration.GetProjection<Visit, VisitDto>();

        var place = ((MemberInitExpression)projection.Body).Bindings.OfType<MemberAssignment>()
            .Single(binding => binding.Member.Name == nameof(VisitDto.Place));
        place.Expression.NodeType.Should().Be(ExpressionType.Convert);
    }

    [Fact]
    public void GetProjection_MapFromReturningAnInterface_StaysACastAsOn1_3_1()
    {
        var configuration = MapperConfiguration.Create(cfg => cfg.AddProfile<MapFromInterfaceMapProfile>());

        var projection = configuration.GetProjection<Wrapper, WrapperDto>();

        var place = ((MemberInitExpression)projection.Body).Bindings.OfType<MemberAssignment>()
            .Single(binding => binding.Member.Name == nameof(WrapperDto.Place));
        place.Expression.NodeType.Should().Be(ExpressionType.Convert);
    }

    [Fact]
    public void AssertConfigurationIsValid_InterfaceTypedSourceMemberWithAMap_CountsTheMemberAsMapped()
    {
        var configuration = MapperConfiguration.Create(cfg => cfg.AddProfile<ConcreteMapProfile>());

        var validate = configuration.AssertConfigurationIsValid;

        validate.Should().NotThrow();
    }

    [Fact]
    public void Map_CycleThroughAnInterfaceMember_KeepsObjectIdentity()
    {
        var first = new Node { Name = "first" };
        var second = new Node { Name = "second", Next = first };
        first.Next = second;

        var result = MapperWith<NodeProfile>().Map<Node, NodeDto>(first);

        result.Next!.Next.Should().BeSameAs(result);
    }

    [Fact]
    public void Map_InterfaceTypedSourceMemberWithMiddleware_RunsTheMiddlewareForTheNestedMap()
    {
        CountingMiddleware.Destinations.Clear();
        var mapper = MapperConfiguration.Create(cfg =>
        {
            cfg.AddProfile<ConcreteMapProfile>();
            cfg.Use<CountingMiddleware>();
        }).CreateMapper();

        mapper.Map<Visit, VisitDto>(new Visit { Place = new Place { City = "Lima" } });

        CountingMiddleware.Destinations.Should().Equal(typeof(VisitDto), typeof(PlaceDto));
    }

    [Fact]
    public void Map_UnbuildableCollectionMemberOfAnInterfaceType_FailsAsBefore()
    {
        var mapper = MapperWith<UnbuildableCollectionProfile>();

        var map = () => mapper.Map<PeopleSource, PeopleSet>(new PeopleSource { People = [new Place { City = "Lima" }] });

        map.Should().Throw<DeltaMapperException>().WithMessage("*No mapping registered*");
    }

    [Fact]
    public void Map_MapFromReturningAnInterface_FollowsTheSameRule()
    {
        var mapper = MapperWith<MapFromProfile>();

        var fromPlace = mapper.Map<Wrapper, WrapperDto>(new Wrapper { Held = new Place { City = "Lima" } });
        var fromVilla = mapper.Map<Wrapper, WrapperDto>(new Wrapper { Held = new Villa { City = "Cusco" } });

        fromPlace.Place.City.Should().Be("Lima");
        fromVilla.Place.Should().BeNull();
    }

    [Fact]
    public void Map_NullInterfaceValueIntoAnExistingDestination_SetsTheMemberToNull()
    {
        var mapper = MapperWith<ConcreteMapProfile>();
        var destination = new VisitDto { Place = new PlaceDto { City = "old" } };

        mapper.Map(new Visit { Place = null! }, destination);

        destination.Place.Should().BeNull();
    }
}
