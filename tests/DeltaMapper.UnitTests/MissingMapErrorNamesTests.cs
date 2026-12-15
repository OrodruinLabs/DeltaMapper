using FluentAssertions;
using Xunit;
using static DeltaMapper.UnitTests.TestMappers;

namespace DeltaMapper.UnitTests;

/// <summary>The missing-map errors name closed generic, nested generic and nullable types as C# writes them.</summary>
public class MissingMapErrorNamesTests
{
    public class Order { public int Id { get; set; } }

    public class OrderDto { public int Id { get; set; } }

    public class Page<T> { public List<T> Items { get; set; } = []; }

    public class Outer<TOuter>
    {
        public class Inner<TInner> { public TInner? Value { get; set; } }
    }

    public struct Pt { public int X { get; set; } }

    public struct PtDto { public int X { get; set; } }

    public static TheoryData<Type, Type, string, string> Pairs => new()
    {
        { typeof(Page<Order>), typeof(Page<OrderDto>), "Page<Order>", "Page<OrderDto>" },
        { typeof(Outer<int>.Inner<string>), typeof(Outer<long>.Inner<Order>), "Outer<Int32>.Inner<String>", "Outer<Int64>.Inner<Order>" },
        { typeof(Pt?), typeof(PtDto), "Pt?", "PtDto" }
    };

    private static IMapper MapperWithOneUnrelatedMap() => MapperFor(maps => maps.Add<Order, OrderDto>());

    [Theory]
    [MemberData(nameof(Pairs))]
    public void Map_names_the_pair_as_C_sharp_writes_it(Type source, Type destination, string sourceName, string destinationName)
    {
        var mapper = MapperWithOneUnrelatedMap();

        var act = () => mapper.Map(Activator.CreateInstance(Nullable.GetUnderlyingType(source) ?? source)!, source, destination);

        act.Should().Throw<DeltaMapperException>().Which.Message.Should().Be(
            $"No mapping registered from '{sourceName}' to '{destinationName}'. " +
            $"Register a mapping in a Profile using CreateMap<{sourceName}, {destinationName}>().");
    }

    [Theory]
    [MemberData(nameof(Pairs))]
    public void ProjectTo_names_the_pair_as_C_sharp_writes_it(Type source, Type destination, string sourceName, string destinationName)
    {
        var mapper = MapperWithOneUnrelatedMap();
        var queryable = Array.CreateInstance(source, 0).AsQueryable();

        var act = () => mapper.ProjectTo(queryable, destination);

        act.Should().Throw<DeltaMapperException>().Which.Message.Should().Be(
            $"No mapping configuration found for {sourceName} → {destinationName}. " +
            $"Register a map with CreateMap<{sourceName}, {destinationName}>() in a Profile.");
    }
}
