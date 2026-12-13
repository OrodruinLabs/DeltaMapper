using DeltaMapper.Configuration;
using FluentAssertions;
using Xunit;

namespace DeltaMapper.UnitTests;

/// <summary>Map writes into a value-type destination and returns the filled value.</summary>
public class StructDestinationTests
{
    public class MoneyView { public int Amount { get; set; } public string Currency { get; set; } = ""; }
    public class Cart { public int Id { get; set; } public MoneyView Total { get; set; } = new(); }

    public struct MoneyStruct
    {
        public int Amount { get; set; }
        public string Currency { get; set; }
        public string Note { get; set; }
    }

    public class CartDto { public int Id { get; set; } public MoneyStruct Total { get; set; } }

    public record struct PointRecord(int X, int Y);
    public class PointView { public int X { get; set; } public int Y { get; set; } }

    public readonly record struct ReadonlyPoint(int X, int Y);

    public struct InitOnlyPoint { public int X { get; init; } public int Y { get; init; } }

    private sealed class MapsProfile : Profile
    {
        public MapsProfile(Action<MapsProfile> configure) => configure(this);
        public void Add<TSrc, TDst>() => CreateMap<TSrc, TDst>();
    }

    private static IMapper MapperFor(Action<MapsProfile> maps)
        => MapperConfiguration.Create(cfg => cfg.AddProfile(new MapsProfile(maps))).CreateMapper();

    [Fact]
    public void Map_ClassIntoStructMember_FillsTheMember()
    {
        var mapper = MapperFor(p => { p.Add<MoneyView, MoneyStruct>(); p.Add<Cart, CartDto>(); });

        var result = mapper.Map<Cart, CartDto>(new Cart { Id = 1, Total = new MoneyView { Amount = 5, Currency = "EUR" } });

        result.Total.Amount.Should().Be(5);
        result.Total.Currency.Should().Be("EUR");
    }

    [Fact]
    public void Map_ClassIntoStruct_FillsTheStruct()
    {
        var mapper = MapperFor(p => p.Add<MoneyView, MoneyStruct>());

        var result = mapper.Map<MoneyView, MoneyStruct>(new MoneyView { Amount = 5, Currency = "EUR" });

        result.Amount.Should().Be(5);
        result.Currency.Should().Be("EUR");
    }

    [Fact]
    public void Map_IntoAnExistingStruct_FillsMappedMembersAndKeepsAnUnmappedOne()
    {
        var mapper = MapperFor(p => p.Add<MoneyView, MoneyStruct>());
        var existing = new MoneyStruct { Amount = 1, Currency = "USD", Note = "kept" };

        var result = mapper.Map(new MoneyView { Amount = 5, Currency = "EUR" }, existing);

        result.Amount.Should().Be(5);
        result.Currency.Should().Be("EUR");
        result.Note.Should().Be("kept");
    }

    [Fact]
    public void Map_ClassIntoPositionalRecordStruct_FillsTheStruct()
    {
        var mapper = MapperFor(p => p.Add<PointView, PointRecord>());

        var result = mapper.Map<PointView, PointRecord>(new PointView { X = 3, Y = 4 });

        result.Should().Be(new PointRecord(3, 4));
    }

    [Fact]
    public void Patch_Struct_ReportsTheChangedMember()
    {
        var mapper = MapperFor(p => p.Add<MoneyView, MoneyStruct>());
        var existing = new MoneyStruct { Amount = 1, Currency = "EUR" };

        var diff = mapper.Patch(new MoneyView { Amount = 5, Currency = "EUR" }, existing);

        diff.Result.Amount.Should().Be(5);
        diff.Changes.Should().ContainSingle(c => c.PropertyName == "Amount" && (int?)c.From == 1 && (int?)c.To == 5);
    }

    [Fact]
    public void Map_ClassIntoReadonlyRecordStruct_FillsTheStruct()
    {
        var mapper = MapperFor(p => p.Add<PointView, ReadonlyPoint>());

        var result = mapper.Map<PointView, ReadonlyPoint>(new PointView { X = 3, Y = 4 });

        result.Should().Be(new ReadonlyPoint(3, 4));
    }

    [Fact]
    public void Map_InitOnlyStructWithoutAConstructor_FillsTheStruct()
    {
        var mapper = MapperFor(p => p.Add<PointView, InitOnlyPoint>());

        var result = mapper.Map<PointView, InitOnlyPoint>(new PointView { X = 3, Y = 4 });

        result.X.Should().Be(3);
        result.Y.Should().Be(4);
    }
}
