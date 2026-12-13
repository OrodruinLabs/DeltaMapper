using FluentAssertions;
using Xunit;
using static DeltaMapper.UnitTests.StructDestinationTests;
using static DeltaMapper.UnitTests.TestMappers;

namespace DeltaMapper.UnitTests;

/// <summary>BeforeMap and AfterMap receive a struct destination by value, so their writes stay in the copy.</summary>
public class StructDestinationCallbackTests
{
    /// <summary>Built through its constructor: X is a parameter, Y is init-only, Note is settable.</summary>
    public struct LabelledPoint
    {
        public LabelledPoint(int x) => X = x;

        public int X { get; }
        public int Y { get; init; }
        public string? Note { get; set; }
    }

    /// <summary>The destination each callback received, as it was before the callback wrote to it.</summary>
    private sealed class HookLog<TDst>
    {
        public List<TDst> BeforeMapSaw { get; } = [];
        public List<TDst> AfterMapSaw { get; } = [];
    }

    [Fact]
    public void Map_CallbacksWritingToAStructDestination_SeeTheStructAndDoNotChangeTheResult()
    {
        var log = new HookLog<MoneyStruct>();
        var mapper = MapperFor(p => p.Add<MoneyView, MoneyStruct>()
            .BeforeMap((_, dst) => { log.BeforeMapSaw.Add(dst); dst.Note = "before"; })
            .AfterMap((_, dst) => { log.AfterMapSaw.Add(dst); dst.Currency = "after"; }));

        var result = mapper.Map<MoneyView, MoneyStruct>(new MoneyView { Amount = 5, Currency = "EUR" });

        log.BeforeMapSaw.Should().ContainSingle("BeforeMap runs once").Which.Should().Be(default(MoneyStruct));
        log.AfterMapSaw.Should().ContainSingle("AfterMap runs once")
            .Which.Should().BeEquivalentTo(new { Amount = 5, Currency = "EUR", Note = (string?)null });
        result.Note.Should().BeNull();
        result.Currency.Should().Be("EUR");
    }

    [Fact]
    public void Map_IntoAnExistingStruct_CallbacksSeeTheStructAndDoNotChangeTheResult()
    {
        var log = new HookLog<MoneyStruct>();
        var mapper = MapperFor(p => p.Add<MoneyView, MoneyStruct>()
            .BeforeMap((_, dst) => { log.BeforeMapSaw.Add(dst); dst.Note = "before"; })
            .AfterMap((_, dst) => { log.AfterMapSaw.Add(dst); dst.Currency = "after"; }));
        var existing = new MoneyStruct { Amount = 1, Currency = "USD", Note = "kept" };

        var result = mapper.Map(new MoneyView { Amount = 5, Currency = "EUR" }, existing);

        log.BeforeMapSaw.Should().ContainSingle("BeforeMap runs once")
            .Which.Should().BeEquivalentTo(new { Amount = 1, Currency = "USD", Note = "kept" });
        log.AfterMapSaw.Should().ContainSingle("AfterMap runs once")
            .Which.Should().BeEquivalentTo(new { Amount = 5, Currency = "EUR", Note = "kept" });
        result.Note.Should().Be("kept");
        result.Currency.Should().Be("EUR");
    }

    [Fact]
    public void Map_CallbacksWritingToAConstructorBuiltStructDestination_SeeTheStructAndDoNotChangeTheResult()
    {
        var log = new HookLog<LabelledPoint>();
        var mapper = MapperFor(p => p.Add<PointView, LabelledPoint>()
            .BeforeMap((_, dst) => { log.BeforeMapSaw.Add(dst); dst.Note = "before"; })
            .AfterMap((_, dst) => { log.AfterMapSaw.Add(dst); dst.Note = "after"; }));

        var result = mapper.Map<PointView, LabelledPoint>(new PointView { X = 3, Y = 4 });

        log.BeforeMapSaw.Should().ContainSingle("BeforeMap runs once")
            .Which.Should().BeEquivalentTo(new { X = 3, Y = 0, Note = (string?)null });
        log.AfterMapSaw.Should().ContainSingle("AfterMap runs once")
            .Which.Should().BeEquivalentTo(new { X = 3, Y = 4, Note = (string?)null });
        result.Should().BeEquivalentTo(new { X = 3, Y = 4, Note = (string?)null });
    }
}
