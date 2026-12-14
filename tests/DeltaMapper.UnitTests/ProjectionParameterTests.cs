using System.Collections.Concurrent;
using System.Linq.Expressions;
using DeltaMapper.Configuration;
using FluentAssertions;
using Xunit;

namespace DeltaMapper.UnitTests;

/// <summary>A value fixed per query is declared by name in a map and supplied with the projection call.</summary>
public class ProjectionParameterTests
{
    public class Customer { public int Id { get; set; } public DateTime LastSeen { get; set; } }
    public class Order
    {
        public int Id { get; set; }
        public DateTime DueAt { get; set; }
        public string? Note { get; set; }
        public Customer Customer { get; set; } = new();
    }
    public class Shop { public List<Customer> Customers { get; set; } = []; }

    public class CustomerDto { public int Id { get; set; } public bool IsActive { get; set; } }
    public class OrderDto { public int Id { get; set; } public bool IsOverdue { get; set; } public CustomerDto Customer { get; set; } = new(); }
    public class PlainDto { public int Id { get; set; } }
    public class OrderWithCustomerDto { public int Id { get; set; } public CustomerDto Customer { get; set; } = new(); }
    public class ShopDto { public List<CustomerDto> Customers { get; set; } = []; }
    public class NoteDto { public bool IsSame { get; set; } }
    public class TwiceDto { public bool BothLate { get; set; } }
    public class LimitClashDto { public int Number { get; set; } public CustomerDto Customer { get; set; } = new(); }
    public class NamedByVariableDto { public bool Flag { get; set; } }
    public class ClashDto { public bool Flag { get; set; } public int Number { get; set; } }
    public class NoteCountDto { public int Count { get; set; } }

    private static readonly DateTime Noon = new(2026, 6, 1, 12, 0, 0);

    private static Dictionary<string, object?> Now(DateTime value) => new() { ["now"] = value };

    private sealed class OrderProfile : Profile
    {
        public OrderProfile()
        {
            CreateMap<Order, OrderDto>()
                .ForMember(d => d.IsOverdue, o => o.MapFrom(s => s.DueAt < ProjectionParameter.Of<DateTime>("now")));
            CreateMap<Customer, CustomerDto>()
                .ForMember(d => d.IsActive, o => o.MapFrom(s => s.LastSeen > ProjectionParameter.Of<DateTime>("now")));
            CreateMap<Order, PlainDto>();
        }
    }

    private sealed class NestedOnlyProfile : Profile
    {
        public NestedOnlyProfile()
        {
            CreateMap<Order, OrderWithCustomerDto>();
            CreateMap<Shop, ShopDto>();
            CreateMap<Customer, CustomerDto>()
                .ForMember(d => d.IsActive, o => o.MapFrom(s => s.LastSeen > ProjectionParameter.Of<DateTime>("now")));
        }
    }

    private sealed class NoteAndRepeatProfile : Profile
    {
        public NoteAndRepeatProfile()
        {
            CreateMap<Order, NoteDto>()
                .ForMember(d => d.IsSame, o => o.MapFrom(s => s.Note == ProjectionParameter.Of<string>("note")));
            CreateMap<Order, TwiceDto>()
                .ForMember(d => d.BothLate, o => o.MapFrom(s =>
                    s.DueAt < ProjectionParameter.Of<DateTime>("now") && s.Customer.LastSeen < ProjectionParameter.Of<DateTime>("now")));
        }
    }

    private sealed class NestedClashProfile : Profile
    {
        public NestedClashProfile()
        {
            CreateMap<Order, LimitClashDto>()
                .ForMember(d => d.Number, o => o.MapFrom(s => s.Id + ProjectionParameter.Of<int>("now")));
            CreateMap<Customer, CustomerDto>()
                .ForMember(d => d.IsActive, o => o.MapFrom(s => s.LastSeen > ProjectionParameter.Of<DateTime>("now")));
        }
    }

    private sealed class VariableNameProfile : Profile
    {
        public VariableNameProfile()
        {
            var name = "now";
            CreateMap<Order, NamedByVariableDto>()
                .ForMember(d => d.Flag, o => o.MapFrom(s => s.DueAt < ProjectionParameter.Of<DateTime>(name)));
        }
    }

    private sealed class ClashingTypesProfile : Profile
    {
        public ClashingTypesProfile()
            => CreateMap<Order, ClashDto>()
                .ForMember(d => d.Flag, o => o.MapFrom(s => s.DueAt < ProjectionParameter.Of<DateTime>("limit")))
                .ForMember(d => d.Number, o => o.MapFrom(s => s.Id + ProjectionParameter.Of<int>("limit")));
    }

    private sealed class UnconvertibleProfile : Profile
    {
        public UnconvertibleProfile()
        {
            CreateMap<Order, NoteCountDto>().ForMember(d => d.Count, o => o.MapFrom(s => s.Note));
            CreateMap<Order, PlainDto>();
        }
    }

    private static MapperConfiguration Config() => MapperConfiguration.Create(cfg => cfg.AddProfile<OrderProfile>());

    private static IQueryable<Order> Orders() => new[]
    {
        new Order { Id = 1, DueAt = Noon.AddHours(-1), Customer = new Customer { Id = 1, LastSeen = Noon.AddDays(1) } },
        new Order { Id = 2, DueAt = Noon.AddHours(1), Customer = new Customer { Id = 2, LastSeen = Noon.AddDays(-1) } },
    }.AsQueryable();

    [Fact]
    public void ProjectTo_SubstitutesTheSuppliedValue()
    {
        var overdue = Config().CreateMapper().ProjectTo<Order, OrderDto>(Orders(), Now(Noon)).Select(d => d.IsOverdue).ToList();

        overdue.Should().Equal(true, false);
    }

    [Fact]
    public void ProjectTo_NestedMapDeclaresTheParameter_IsSubstituted()
    {
        var active = Config().CreateMapper().ProjectTo<Order, OrderDto>(Orders(), Now(Noon)).Select(d => d.Customer.IsActive).ToList();

        active.Should().Equal(true, false);
    }

    [Fact]
    public void GetProjection_EachCallCarriesItsOwnValue()
    {
        var config = Config();

        var early = config.GetProjection<Order, OrderDto>(Now(Noon.AddYears(-1))).Compile();
        var late = config.GetProjection<Order, OrderDto>(Now(Noon.AddYears(1))).Compile();

        Orders().Select(o => early(o).IsOverdue).Should().Equal(false, false);
        Orders().Select(o => late(o).IsOverdue).Should().Equal(true, true);
    }

    [Fact]
    public void GetProjection_ConcurrentCalls_ShareNoValues()
    {
        var config = Config();
        var order = new Order { DueAt = Noon };
        var wrong = new ConcurrentBag<int>();

        Parallel.For(0, 2000, i =>
        {
            var overdue = i % 2 == 0;
            var now = overdue ? Noon.AddHours(1) : Noon.AddHours(-1);
            var result = config.GetProjection<Order, OrderDto>(Now(now)).Compile()(order);
            if (result.IsOverdue != overdue)
                wrong.Add(i);
        });

        wrong.Should().BeEmpty();
    }

    [Fact]
    public void GetProjection_MissingParameter_ThrowsNamingIt()
    {
        var config = Config();

        var withoutValues = () => config.GetProjection<Order, OrderDto>();
        var withOtherValues = () => config.GetProjection<Order, OrderDto>(new Dictionary<string, object?> { ["later"] = Noon });
        var nonGeneric = () => config.GetProjection(typeof(Order), typeof(OrderDto), new Dictionary<string, object?>());

        withoutValues.Should().Throw<DeltaMapperException>().WithMessage("*'now'*");
        withOtherValues.Should().Throw<DeltaMapperException>().WithMessage("*'now'*");
        nonGeneric.Should().Throw<DeltaMapperException>().WithMessage("*'now'*");
    }

    [Fact]
    public void ProjectTo_MissingParameter_ThrowsNamingIt()
    {
        var mapper = Config().CreateMapper();

        var typed = () => mapper.ProjectTo<Order, OrderDto>(Orders(), new Dictionary<string, object?>());
        var inferred = () => mapper.ProjectTo<OrderDto>((IQueryable)Orders(), new Dictionary<string, object?>());
        var byType = () => mapper.ProjectTo(Orders(), typeof(OrderDto), new Dictionary<string, object?>());
        var withoutValues = () => mapper.ProjectTo<Order, OrderDto>(Orders());

        typed.Should().Throw<DeltaMapperException>().WithMessage("*'now'*");
        inferred.Should().Throw<DeltaMapperException>().WithMessage("*'now'*");
        byType.Should().Throw<DeltaMapperException>().WithMessage("*'now'*");
        withoutValues.Should().Throw<DeltaMapperException>().WithMessage("*'now'*");
    }

    [Fact]
    public void ProjectTo_InferredAndByTypeOverloads_Substitute()
    {
        var mapper = Config().CreateMapper();

        var inferred = mapper.ProjectTo<OrderDto>((IQueryable)Orders(), Now(Noon)).ToList().Select(d => d.IsOverdue);
        var byType = mapper.ProjectTo(Orders(), typeof(OrderDto), Now(Noon)).Cast<OrderDto>().ToList().Select(d => d.IsOverdue);

        inferred.Should().Equal(true, false);
        byType.Should().Equal(true, false);
    }

    [Fact]
    public void GetProjection_WrongType_ThrowsNamingTheParameterAndTypes()
    {
        var config = Config();

        var wrongType = () => config.GetProjection<Order, OrderDto>(new Dictionary<string, object?> { ["now"] = "noon" });
        var nullForValueType = () => config.GetProjection<Order, OrderDto>(new Dictionary<string, object?> { ["now"] = null });

        wrongType.Should().Throw<DeltaMapperException>().WithMessage("*'now'*DateTime*String*");
        nullForValueType.Should().Throw<DeltaMapperException>().WithMessage("*'now'*DateTime*");
    }

    [Fact]
    public void GetProjection_ValuesNoMapDeclares_AreIgnored()
    {
        var values = new Dictionary<string, object?> { ["now"] = Noon, ["tenant"] = 7 };

        var projection = Config().GetProjection<Order, OrderDto>(values);

        projection.Compile()(Orders().First()).IsOverdue.Should().BeTrue();
    }

    [Fact]
    public void GetProjection_MapWithoutParameters_ReturnsTheCachedExpressionWhateverIsSupplied()
    {
        var config = Config();

        var plain = config.GetProjection<Order, PlainDto>();

        config.GetProjection<Order, PlainDto>().Should().BeSameAs(plain);
        config.GetProjection<Order, PlainDto>(Now(Noon)).Should().BeSameAs(plain);
        config.GetProjection(typeof(Order), typeof(PlainDto), new Dictionary<string, object?>()).Should().BeSameAs(plain);
    }

    [Fact]
    public void Map_MapDeclaringAParameter_ThrowsNotSupported()
    {
        var mapper = Config().CreateMapper();

        var map = () => mapper.Map<Order, OrderDto>(Orders().First());

        map.Should().Throw<NotSupportedException>().WithMessage("*now*");
    }

    [Fact]
    public void NameThatIsNotConstant_IsRefusedByGetProjectionAndGetTypeMaps()
    {
        var config = MapperConfiguration.Create(cfg => cfg.AddProfile<VariableNameProfile>());

        var project = () => config.GetProjection<Order, NamedByVariableDto>(Now(Noon));
        var list = () => config.GetTypeMaps();

        project.Should().Throw<DeltaMapperException>().WithMessage("*constant*");
        list.Should().Throw<DeltaMapperException>().WithMessage("*constant*");
    }

    [Fact]
    public void SameNameWithTwoTypesInOneMap_IsRefusedByGetProjectionAndGetTypeMaps()
    {
        var config = MapperConfiguration.Create(cfg => cfg.AddProfile<ClashingTypesProfile>());

        var project = () => config.GetProjection<Order, ClashDto>(new Dictionary<string, object?> { ["limit"] = Noon });
        var list = () => config.GetTypeMaps();

        project.Should().Throw<DeltaMapperException>().WithMessage("*'limit' is used as*");
        list.Should().Throw<DeltaMapperException>().WithMessage("*'limit' is used as*");
    }

    [Fact]
    public void SameNameWithTwoTypesAcrossNestedMaps_IsRefusedByGetProjectionAndGetTypeMaps()
    {
        var config = MapperConfiguration.Create(cfg => cfg.AddProfile<NestedClashProfile>());

        var project = () => config.GetProjection<Order, LimitClashDto>(Now(Noon));
        var list = () => config.GetTypeMaps();

        project.Should().Throw<DeltaMapperException>().WithMessage("*'now' is used as*");
        list.Should().Throw<DeltaMapperException>().WithMessage("*'now' is used as*");
    }

    [Fact]
    public void GetTypeMaps_ListsTheParametersEachMapDeclares()
    {
        var maps = Config().GetTypeMaps();

        maps.Single(m => m.DestinationType == typeof(OrderDto)).ProjectionParameters
            .Should().Equal(new Dictionary<string, Type> { ["now"] = typeof(DateTime) });
        maps.Single(m => m.DestinationType == typeof(PlainDto)).ProjectionParameters.Should().BeEmpty();
    }

    [Fact]
    public void GetTypeMaps_MapThatCannotBeProjectedForAnotherReason_ListsWithNoParameters()
    {
        var config = MapperConfiguration.Create(cfg => cfg.AddProfile<UnconvertibleProfile>());

        var project = () => config.GetProjection<Order, NoteCountDto>();
        var maps = config.GetTypeMaps();

        project.Should().Throw<InvalidOperationException>();
        maps.Should().HaveCount(2);
        maps.Single(m => m.DestinationType == typeof(NoteCountDto)).ProjectionParameters.Should().BeEmpty();
    }

    [Fact]
    public void GetTypeMaps_ParameterOnlyANestedMapDeclares_IsListedOnTheOuterMap()
    {
        var config = MapperConfiguration.Create(cfg => cfg.AddProfile<NestedOnlyProfile>());

        var maps = config.GetTypeMaps();

        var expected = new Dictionary<string, Type> { ["now"] = typeof(DateTime) };
        maps.Single(m => m.DestinationType == typeof(OrderWithCustomerDto)).ProjectionParameters.Should().Equal(expected);
        maps.Single(m => m.DestinationType == typeof(ShopDto)).ProjectionParameters.Should().Equal(expected);

        var withoutValues = () => config.GetProjection<Order, OrderWithCustomerDto>();
        withoutValues.Should().Throw<DeltaMapperException>().WithMessage("*'now'*");
    }

    [Fact]
    public void ProjectTo_ParameterInACollectionElementMap_IsSubstituted()
    {
        var shop = new[] { new Shop { Customers = [new Customer { LastSeen = Noon.AddDays(1) }, new Customer { LastSeen = Noon.AddDays(-1) }] } };

        var shopDto = MapperConfiguration.Create(cfg => cfg.AddProfile<NestedOnlyProfile>()).CreateMapper()
            .ProjectTo<Shop, ShopDto>(shop.AsQueryable(), Now(Noon)).Single();

        shopDto.Customers.Select(c => c.IsActive).Should().Equal(true, false);
    }

    [Fact]
    public void ProjectTo_NullForAReferenceParameter_ReachesTheQuery()
    {
        var mapper = MapperConfiguration.Create(cfg => cfg.AddProfile<NoteAndRepeatProfile>()).CreateMapper();
        var orders = new[] { new Order { Note = null }, new Order { Note = "late" } }.AsQueryable();

        var same = mapper.ProjectTo<Order, NoteDto>(orders, new Dictionary<string, object?> { ["note"] = null }).Select(d => d.IsSame);

        same.Should().Equal(true, false);
    }

    [Fact]
    public void ProjectTo_SameNameReadTwiceInOneMap_BothReadsAreSubstituted()
    {
        var mapper = MapperConfiguration.Create(cfg => cfg.AddProfile<NoteAndRepeatProfile>()).CreateMapper();
        var orders = new[]
        {
            new Order { DueAt = Noon.AddHours(-1), Customer = new Customer { LastSeen = Noon.AddHours(-1) } },
            new Order { DueAt = Noon.AddHours(-1), Customer = new Customer { LastSeen = Noon.AddHours(1) } },
        }.AsQueryable();

        var bothLate = mapper.ProjectTo<Order, TwiceDto>(orders, Now(Noon)).Select(d => d.BothLate);

        bothLate.Should().Equal(true, false);
    }

    [Fact]
    public void ProjectedExpression_ReadsTheValueThroughAMember_NotAConstant()
    {
        var projection = Config().GetProjection<Order, OrderDto>(Now(Noon));

        var finder = new ConstantOfDateTimeFinder();
        finder.Visit(projection);

        finder.Found.Should().BeFalse("a query provider inlines a constant into the SQL, but sends a member read as a parameter");
    }

    private sealed class ConstantOfDateTimeFinder : ExpressionVisitor
    {
        public bool Found { get; private set; }

        protected override Expression VisitConstant(ConstantExpression node)
        {
            Found |= node.Value is DateTime;
            return base.VisitConstant(node);
        }
    }
}
