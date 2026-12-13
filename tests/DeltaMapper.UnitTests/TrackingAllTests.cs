using DeltaMapper.Middleware;
using DeltaMapper.Runtime;
using FluentAssertions;
using Xunit;
using static DeltaMapper.UnitTests.TestMappers;

namespace DeltaMapper.UnitTests;

/// <summary>A child that one member reaches is still shared where one context serves many maps.</summary>
public class TrackingAllTests
{
    private static void AddOrderMaps(MapsProfile profile)
    {
        profile.Add<Customer, CustomerDto>();
        profile.Add<Order, OrderDto>();
    }

    private static List<Order> OrdersOfOneCustomer()
    {
        var customer = new Customer { Name = "ada" };
        return [new Order { Buyer = customer }, new Order { Buyer = customer }];
    }

    [Fact]
    public void Map_EnumerableOfOrdersWithOneCustomer_GivesOneCustomerInstance()
    {
        var mapper = MapperFor(AddOrderMaps);

        var result = mapper.Map<Order, OrderDto>(OrdersOfOneCustomer());

        result[1].Buyer.Should().BeSameAs(result[0].Buyer);
    }

    [Fact]
    public void Map_ListOfOrdersToListOfDtos_GivesOneCustomerInstance()
    {
        var mapper = MapperFor(AddOrderMaps);

        var result = mapper.Map<List<OrderDto>>(OrdersOfOneCustomer());

        result[1].Buyer.Should().BeSameAs(result[0].Buyer);
    }

    private static void AddRecordBuyerMaps(MapsProfile profile)
    {
        profile.Add<Customer, CustomerRecord>();
        profile.Add<Order, OrderWithRecordBuyer>();
    }

    [Fact]
    public void Map_EnumerableOfOrdersWithOneCustomerIntoARecord_GivesOneCustomerInstance()
    {
        var mapper = MapperFor(AddRecordBuyerMaps);

        var result = mapper.Map<Order, OrderWithRecordBuyer>(OrdersOfOneCustomer());

        result[1].Buyer.Should().BeSameAs(result[0].Buyer);
    }

    [Fact]
    public void Map_ListOfOrdersIntoARecordCustomer_GivesOneCustomerInstance()
    {
        var mapper = MapperFor(AddRecordBuyerMaps);

        var result = mapper.Map<List<OrderWithRecordBuyer>>(OrdersOfOneCustomer());

        result[1].Buyer.Should().BeSameAs(result[0].Buyer);
    }

    [Fact]
    public void Map_MiddlewareThatCallsNextTwiceOnAStructSource_ReturnsTheSameDestinationBothTimes()
    {
        var mapper = MapperConfiguration.Create(cfg =>
        {
            cfg.AddProfile(new MapsProfile(profile => profile.Add<Spot, SpotDto>()));
            cfg.Use<CallsNextTwiceMiddleware>();
        }).CreateMapper();

        mapper.Map<Spot, SpotDto>(new Spot { X = 1 });

        CallsNextTwiceMiddleware.FirstResult.Should().BeOfType<SpotDto>("this test's own map wrote it, not an earlier test");
        CallsNextTwiceMiddleware.SecondResult.Should().BeSameAs(CallsNextTwiceMiddleware.FirstResult);
    }

    [Fact]
    public void Map_MiddlewareThatCallsNextTwice_ReturnsTheSameDestinationBothTimes()
    {
        var mapper = MapperConfiguration.Create(cfg =>
        {
            cfg.AddProfile(new MapsProfile(AddOrderMaps));
            cfg.Use<CallsNextTwiceMiddleware>();
        }).CreateMapper();

        mapper.Map<Customer, CustomerDto>(new Customer { Name = "ada" });

        CallsNextTwiceMiddleware.FirstResult.Should().BeOfType<CustomerDto>("this test's own map wrote it, not an earlier test");
        CallsNextTwiceMiddleware.SecondResult.Should().BeSameAs(CallsNextTwiceMiddleware.FirstResult);
    }

    private sealed class CallsNextTwiceMiddleware : IMappingMiddleware
    {
        internal static object? FirstResult;
        internal static object? SecondResult;

        public object Map(object source, Type destType, MapperContext ctx, Func<object> next)
        {
            FirstResult = next();
            SecondResult = next();
            return SecondResult;
        }
    }

    private sealed class Customer { public string Name { get; set; } = ""; }

    private sealed class CustomerDto { public string Name { get; set; } = ""; }

    private sealed record CustomerRecord(string Name);

    private sealed class Order { public Customer? Buyer { get; set; } }

    private sealed class OrderWithRecordBuyer { public CustomerRecord? Buyer { get; set; } }

    private struct Spot { public int X { get; set; } }

    private sealed class SpotDto { public int X { get; set; } }

    private sealed class OrderDto { public CustomerDto? Buyer { get; set; } }
}
