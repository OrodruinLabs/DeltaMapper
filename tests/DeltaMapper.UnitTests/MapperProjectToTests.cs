using DeltaMapper.Configuration;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace DeltaMapper.UnitTests;

/// <summary>IMapper.ProjectTo applies the cached projection of MapperConfiguration.GetProjection to a query.</summary>
public class MapperProjectToTests
{
    public class Order { public int Id { get; set; } public string Note { get; set; } = ""; }
    public record OrderRec(int Id, string Note);

    private sealed class OrderProfile : Profile
    {
        public OrderProfile() => CreateMap<Order, OrderRec>();
    }

    private static IMapper Mapper() => MapperConfiguration.Create(cfg => cfg.AddProfile<OrderProfile>()).CreateMapper();

    private static IQueryable<Order> Orders() => new[] { new Order { Id = 1, Note = "a" }, new Order { Id = 2, Note = "b" } }.AsQueryable();

    [Fact]
    public void ProjectTo_Generic_Projects()
    {
        var result = Mapper().ProjectTo<Order, OrderRec>(Orders()).ToList();

        result.Should().Equal(new OrderRec(1, "a"), new OrderRec(2, "b"));
    }

    [Fact]
    public void ProjectTo_InfersSourceFromElementType()
    {
        IQueryable untyped = Orders();

        var result = Mapper().ProjectTo<OrderRec>(untyped).ToList();

        result.Should().Equal(new OrderRec(1, "a"), new OrderRec(2, "b"));
    }

    [Fact]
    public void ProjectTo_NonGeneric_ElementTypeIsDestination()
    {
        var result = Mapper().ProjectTo(Orders(), typeof(OrderRec));

        result.ElementType.Should().Be(typeof(OrderRec));
        result.Cast<OrderRec>().Should().Equal(new OrderRec(1, "a"), new OrderRec(2, "b"));
    }

    [Fact]
    public void ProjectTo_NullArguments_Throw()
    {
        var mapper = Mapper();

        ((Action)(() => mapper.ProjectTo<Order, OrderRec>(null!))).Should().Throw<ArgumentNullException>();
        ((Action)(() => mapper.ProjectTo<OrderRec>(null!))).Should().Throw<ArgumentNullException>();
        ((Action)(() => mapper.ProjectTo(null!, typeof(OrderRec)))).Should().Throw<ArgumentNullException>();
        ((Action)(() => mapper.ProjectTo(Orders(), null!))).Should().Throw<ArgumentNullException>();
    }

    /// <summary>An IMapper written against 1.2.0: it implements only the members that existed then.</summary>
    private sealed class LegacyMapper : IMapper
    {
        public TDestination Map<TDestination>(object source) => throw new NotImplementedException();
        public TDestination Map<TSource, TDestination>(TSource source) => throw new NotImplementedException();
        public TDestination Map<TSource, TDestination>(TSource source, TDestination destination) => throw new NotImplementedException();
        public List<TDestination> Map<TSource, TDestination>(IEnumerable<TSource> source) => throw new NotImplementedException();
        public object Map(object source, Type sourceType, Type destinationType) => throw new NotImplementedException();
        public object Map(object source, object destination) => throw new NotImplementedException();
        public TDestination Map<TDestination>(object source, TDestination destination) => throw new NotImplementedException();
        public MappingDiff<TDestination> Patch<TSource, TDestination>(TSource source, TDestination destination) => throw new NotImplementedException();
    }

    [Fact]
    public void ProjectTo_OnImplementationWithoutSupport_ThrowsNotSupported()
    {
        IMapper legacy = new LegacyMapper();

        ((Action)(() => legacy.ProjectTo<Order, OrderRec>(Orders()))).Should().Throw<NotSupportedException>();
        ((Action)(() => legacy.ProjectTo<OrderRec>(Orders()))).Should().Throw<NotSupportedException>();
        ((Action)(() => legacy.ProjectTo(Orders(), typeof(OrderRec)))).Should().Throw<NotSupportedException>();
    }

    [Fact]
    public void MapWithParametersAndPatch_OnImplementationWithoutSupport_ThrowsNotSupported()
    {
        IMapper legacy = new LegacyMapper();
        var parameters = new Dictionary<string, object?>();

        ((Action)(() => legacy.MapWithParameters<Order, OrderRec>(new Order(), parameters))).Should().Throw<NotSupportedException>();
        ((Action)(() => legacy.MapWithParameters<OrderRec>((object)new Order(), parameters))).Should().Throw<NotSupportedException>();
        ((Action)(() => legacy.MapWithParameters(new Order(), new OrderRec(0, ""), parameters))).Should().Throw<NotSupportedException>();
        ((Action)(() => legacy.Patch(new Order(), new OrderRec(0, ""), parameters))).Should().Throw<NotSupportedException>();
    }

    [Fact]
    public void GetProjection_ThroughIMapper_ReturnsTheCachedProjection()
    {
        var config = MapperConfiguration.Create(cfg => cfg.AddProfile<OrderProfile>());
        IMapper mapper = config.CreateMapper();

        var generic = mapper.GetProjection<Order, OrderRec>();
        var nonGeneric = mapper.GetProjection(typeof(Order), typeof(OrderRec));

        generic.Should().BeSameAs(config.GetProjection<Order, OrderRec>());
        nonGeneric.Should().BeSameAs(generic);
        Orders().Select(generic).ToList().Should().Equal(new OrderRec(1, "a"), new OrderRec(2, "b"));
    }

    [Fact]
    public void GetProjection_OnImplementationWithoutSupport_ThrowsNotSupported()
    {
        IMapper legacy = new LegacyMapper();

        ((Action)(() => legacy.GetProjection<Order, OrderRec>())).Should().Throw<NotSupportedException>();
        ((Action)(() => legacy.GetProjection(typeof(Order), typeof(OrderRec)))).Should().Throw<NotSupportedException>();
    }

    [Fact]
    public void ProjectTo_ThroughDependencyInjection_Works()
    {
        var services = new ServiceCollection();
        services.AddDeltaMapper(cfg => cfg.AddProfile<OrderProfile>());
        using var provider = services.BuildServiceProvider();

        var result = provider.GetRequiredService<IMapper>().ProjectTo<Order, OrderRec>(Orders()).ToList();

        result.Should().HaveCount(2);
    }
}
