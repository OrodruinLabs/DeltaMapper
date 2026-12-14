using DeltaMapper.Runtime;
using FluentAssertions;
using Xunit;

namespace DeltaMapper.UnitTests;

/// <summary>MissingNestedMaps reports members Map would fail on, and only those.</summary>
[Collection(TestCollections.SharedStatics)]
public class StrictMissingNestedMapsTests : IDisposable
{
    public class Customer { public string Name { get; set; } = ""; }
    public class CustomerDto { public string Name { get; set; } = ""; }
    public class Line { public int Quantity { get; set; } }
    public class LineDto { public int Quantity { get; set; } }

    public class Order
    {
        public int Id { get; set; }
        public Customer Customer { get; set; } = new();
        public List<Line> Lines { get; set; } = [];
        public List<string> Notes { get; set; } = [];
    }

    public class OrderDto
    {
        public int Id { get; set; }
        public CustomerDto Customer { get; set; } = new();
        public List<LineDto> Lines { get; set; } = [];
        public List<string> Notes { get; set; } = [];
    }

    public interface IShape { double Area { get; } }
    public class Circle : IShape { public double Area { get; set; } }
    public class ShapeDto { public double Area { get; set; } }
    public class Canvas { public IShape Shape { get; set; } = new Circle(); public List<IShape> Shapes { get; set; } = []; }
    public class CanvasDto { public ShapeDto Shape { get; set; } = new(); public List<ShapeDto> Shapes { get; set; } = []; }

    public class Ledger { public Dictionary<string, Line> Entries { get; set; } = []; }
    public class LedgerDto { public Dictionary<string, LineDto> Entries { get; set; } = []; }

    public record OrderRecord(int Id, CustomerDto Customer);

    public class Key { public string Code { get; set; } = ""; }
    public class KeyDto { public string Code { get; set; } = ""; }
    public class Registry { public Dictionary<Key, int> Entries { get; set; } = []; }
    public class RegistryDto { public Dictionary<KeyDto, int> Entries { get; set; } = []; }

    public class Numbers { public List<int> Items { get; set; } = []; }
    public class LongNumbers { public List<long> Items { get; set; } = []; }

    public class Moments { public List<DateTime> Items { get; set; } = []; }
    public class OffsetMoments { public List<DateTimeOffset> Items { get; set; } = []; }

    public class Boxed<T> { public T? Item { get; set; } }
    public class Crate { public Boxed<Line> Contents { get; set; } = new(); }
    public class CrateDto { public Boxed<LineDto> Contents { get; set; } = new(); }

    public StrictMissingNestedMapsTests() => GeneratedMapRegistry.Clear();

    public void Dispose() => GeneratedMapRegistry.Clear();

    private static void AssertRule(MapperConfiguration config) => config.AssertConfigurationIsValid(ValidationRules.MissingNestedMaps);

    private static MapperConfiguration OrderMapOnly() => TestMappers.ConfigurationFor(maps => maps.Add<Order, OrderDto>());

    [Fact]
    public void MissingNestedMaps_NestedClassMemberWithNoMap_NamesTheMemberAndBothTypes()
    {
        var config = TestMappers.ConfigurationFor(maps => maps.Add<Order, OrderDto>().ForMember(d => d.Lines, o => o.Ignore()));

        var act = () => AssertRule(config);

        act.Should().Throw<DeltaMapperException>()
            .WithMessage("*'Customer'*'OrderDto'*'Customer'*'CustomerDto'*");
    }

    [Fact]
    public void MissingNestedMaps_RuleNotRequested_PlainAssertPassesAndMapThrows()
    {
        var config = OrderMapOnly();

        var plain = () => config.AssertConfigurationIsValid();
        var map = () => config.CreateMapper().Map<Order, OrderDto>(new Order { Lines = [new Line()] });

        plain.Should().NotThrow();
        map.Should().Throw<DeltaMapperException>();
    }

    [Fact]
    public void MissingNestedMaps_CollectionElementWithNoMap_NamesTheElementTypes()
    {
        var config = TestMappers.ConfigurationFor(maps =>
        {
            maps.Add<Order, OrderDto>();
            maps.Add<Customer, CustomerDto>();
        });

        var act = () => AssertRule(config);

        act.Should().Throw<DeltaMapperException>()
            .WithMessage("*1 error*'Lines'*'Line'*'LineDto'*");
    }

    [Fact]
    public void MissingNestedMaps_DictionaryValueWithNoMap_IsReported()
    {
        var config = TestMappers.ConfigurationFor(maps => maps.Add<Ledger, LedgerDto>());

        var act = () => AssertRule(config);

        act.Should().Throw<DeltaMapperException>().WithMessage("*'Entries'*'Line'*'LineDto'*");
    }

    [Fact]
    public void MissingNestedMaps_ConstructorParameterWithNoMap_IsReported()
    {
        var config = TestMappers.ConfigurationFor(maps => maps.Add<Order, OrderRecord>());

        var act = () => AssertRule(config);

        act.Should().Throw<DeltaMapperException>().WithMessage("*'Customer'*'CustomerDto'*");
    }

    [Fact]
    public void MissingNestedMaps_MapFromReturningTheNestedSourceWithNoMap_IsReported()
    {
        var config = TestMappers.ConfigurationFor(maps => maps.Add<Order, OrderRecord>()
            .ForMember(d => d.Customer, o => o.MapFrom(s => s.Customer)));

        var act = () => AssertRule(config);

        act.Should().Throw<DeltaMapperException>().WithMessage("*'Customer'*'CustomerDto'*");
    }

    [Fact]
    public void MissingNestedMaps_EveryNestedPairMapped_Passes()
    {
        var config = TestMappers.ConfigurationFor(maps =>
        {
            maps.Add<Order, OrderDto>();
            maps.Add<Customer, CustomerDto>();
            maps.Add<Line, LineDto>();
        });

        var act = () => AssertRule(config);

        act.Should().NotThrow();
    }

    [Fact]
    public void MissingNestedMaps_NestedPairOnlyGenerated_IsNotReportedAndMapRuns()
    {
        GeneratedMapRegistry.Register<Customer, CustomerDto>((source, destination) => destination.Name = source.Name);
        GeneratedMapRegistry.Register<Line, LineDto>((source, destination) => destination.Quantity = source.Quantity);
        var config = OrderMapOnly();

        var act = () => AssertRule(config);
        var mapped = config.CreateMapper().Map<Order, OrderDto>(
            new Order { Customer = new Customer { Name = "Ada" }, Lines = [new Line { Quantity = 2 }] });

        act.Should().NotThrow();
        mapped.Customer.Name.Should().Be("Ada");
        mapped.Lines.Single().Quantity.Should().Be(2);
    }

    [Fact]
    public void MissingNestedMaps_MapFromReturningTheDestinationType_IsNotReportedAndMapRuns()
    {
        var config = TestMappers.ConfigurationFor(maps => maps.Add<Order, OrderDto>()
            .ForMember(d => d.Customer, o => o.MapFrom(s => new CustomerDto { Name = s.Customer.Name }))
            .ForMember(d => d.Lines, o => o.Ignore()));

        var act = () => AssertRule(config);
        var mapped = config.CreateMapper().Map<Order, OrderDto>(new Order { Customer = new Customer { Name = "Ada" } });

        act.Should().NotThrow();
        mapped.Customer.Name.Should().Be("Ada");
    }

    [Fact]
    public void MissingNestedMaps_IgnoredMember_IsNotReported()
    {
        var config = TestMappers.ConfigurationFor(maps => maps.Add<Order, OrderDto>()
            .ForMember(d => d.Customer, o => o.Ignore())
            .ForMember(d => d.Lines, o => o.Ignore()));

        var act = () => AssertRule(config);

        act.Should().NotThrow();
    }

    [Fact]
    public void MissingNestedMaps_TypeConverterCoversTheMemberPair_IsNotReportedAndMapRuns()
    {
        var config = TestMappers.ConfigurationFor(
            maps => maps.Add<Order, OrderDto>().ForMember(d => d.Lines, o => o.Ignore()),
            builder => builder.CreateTypeConverter<Customer, CustomerDto>(c => new CustomerDto { Name = c.Name }));

        var act = () => AssertRule(config);
        var mapped = config.CreateMapper().Map<Order, OrderDto>(new Order { Customer = new Customer { Name = "Grace" } });

        act.Should().NotThrow();
        mapped.Customer.Name.Should().Be("Grace");
    }

    [Fact]
    public void MissingNestedMaps_InterfaceMembersMappedByInstance_AreNotReportedAndMapRuns()
    {
        var config = TestMappers.ConfigurationFor(maps =>
        {
            maps.Add<Canvas, CanvasDto>();
            maps.Add<Circle, ShapeDto>();
        });

        var act = () => AssertRule(config);
        var mapped = config.CreateMapper().Map<Canvas, CanvasDto>(
            new Canvas { Shape = new Circle { Area = 3 }, Shapes = [new Circle { Area = 4 }] });

        act.Should().NotThrow();
        mapped.Shape.Area.Should().Be(3);
        mapped.Shapes.Single().Area.Should().Be(4);
    }

    [Fact]
    public void MissingNestedMaps_InterfaceMembersWithAMapOfTheInterface_AreNotReported()
    {
        var config = TestMappers.ConfigurationFor(maps =>
        {
            maps.Add<Canvas, CanvasDto>();
            maps.Add<IShape, ShapeDto>();
        });

        var act = () => AssertRule(config);

        act.Should().NotThrow();
    }

    [Fact]
    public void MissingNestedMaps_InterfaceElementMappedOnlyByAGeneratedInterfacePair_IsNotReported()
    {
        GeneratedMapRegistry.Register<IShape, ShapeDto>((source, destination) => destination.Area = source.Area);
        var config = TestMappers.ConfigurationFor(maps => maps.Add<Canvas, CanvasDto>().ForMember(d => d.Shape, o => o.Ignore()));

        var act = () => AssertRule(config);
        var mapped = config.CreateMapper().Map<Canvas, CanvasDto>(new Canvas { Shapes = [new Circle { Area = 5 }] });

        act.Should().NotThrow();
        mapped.Shapes.Single().Area.Should().Be(5);
    }

    [Fact]
    public void MissingNestedMaps_CollectionOfCopiedElements_IsNotReported()
    {
        var config = TestMappers.ConfigurationFor(maps => maps.Add<Order, OrderDto>()
            .ForMember(d => d.Customer, o => o.Ignore())
            .ForMember(d => d.Lines, o => o.Ignore()));

        var act = () => AssertRule(config);

        act.Should().NotThrow();
    }

    [Fact]
    public void MissingNestedMaps_GeneratedPairRegisteredAfterBuild_IsReadAtAssertTime()
    {
        var config = TestMappers.ConfigurationFor(maps => maps.Add<Order, OrderDto>().ForMember(d => d.Lines, o => o.Ignore()));
        var before = () => AssertRule(config);
        before.Should().Throw<DeltaMapperException>().WithMessage("*'Customer'*'CustomerDto'*");

        GeneratedMapRegistry.Register<Customer, CustomerDto>((source, destination) => destination.Name = source.Name);
        var after = () => AssertRule(config);
        var mapped = config.CreateMapper().Map<Order, OrderDto>(new Order { Customer = new Customer { Name = "Ada" } });

        after.Should().NotThrow();
        mapped.Customer.Name.Should().Be("Ada");

        GeneratedMapRegistry.Clear();
        var cleared = () => AssertRule(config);
        cleared.Should().Throw<DeltaMapperException>().WithMessage("*'Customer'*'CustomerDto'*");
    }

    [Fact]
    public void MissingNestedMaps_DictionaryKeyWithNoMap_IsReportedForTheKeyPair()
    {
        var config = TestMappers.ConfigurationFor(maps => maps.Add<Registry, RegistryDto>());

        var act = () => AssertRule(config);

        act.Should().Throw<DeltaMapperException>().WithMessage("*1 error*'Entries'*'Key'*'KeyDto'*CreateMap<Key, KeyDto>()*");
    }

    [Fact]
    public void MissingNestedMaps_ReverseMapConvention_ReportsThePairOfTheReverseDirection()
    {
        var config = TestMappers.ConfigurationFor(maps =>
        {
            maps.Add<Order, OrderDto>().ReverseMap();
            maps.Add<Customer, CustomerDto>();
            maps.Add<Line, LineDto>();
        });

        var act = () => AssertRule(config);

        act.Should().Throw<DeltaMapperException>()
            .WithMessage("*'Customer'*destination type 'Order'*'CustomerDto'*'Customer'*");
    }

    [Fact]
    public void MissingNestedMaps_ElementsOfDifferentPrimitives_SaysSoWithoutSuggestingACreateMap()
    {
        var config = TestMappers.ConfigurationFor(maps => maps.Add<Numbers, LongNumbers>());

        var act = () => AssertRule(config);

        var message = act.Should().Throw<DeltaMapperException>().Which.Message;
        message.Should().Contain("'Int32' to 'Int64'").And.Contain("no map or element conversion")
            .And.NotContain("CreateMap");
    }

    [Fact]
    public void MissingNestedMaps_ElementsOfDifferentStructs_SaysSoWithoutSuggestingACreateMap()
    {
        var config = TestMappers.ConfigurationFor(maps => maps.Add<Moments, OffsetMoments>());

        var act = () => AssertRule(config);

        var message = act.Should().Throw<DeltaMapperException>().Which.Message;
        message.Should().Contain("'DateTime' to 'DateTimeOffset'").And.Contain("no map or element conversion")
            .And.NotContain("CreateMap");
    }

    [Fact]
    public void MissingNestedMaps_GenericNestedType_IsPrintedAsCSharp()
    {
        var config = TestMappers.ConfigurationFor(maps => maps.Add<Crate, CrateDto>());

        var act = () => AssertRule(config);

        act.Should().Throw<DeltaMapperException>()
            .WithMessage("*maps 'Boxed<Line>' to 'Boxed<LineDto>'*CreateMap<Boxed<Line>, Boxed<LineDto>>()*");
    }
}
