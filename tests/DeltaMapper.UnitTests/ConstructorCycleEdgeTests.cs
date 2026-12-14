using FluentAssertions;
using Xunit;
using static DeltaMapper.UnitTests.TestMappers;

namespace DeltaMapper.UnitTests;

/// <summary>Pins that a constructor cycle reaches the guard, whichever kind of member closes it.</summary>
public class ConstructorCycleEdgeTests
{
    // ── An interface member mapped by the instance it holds ──────────────────

    public interface ILinked;

    public class Head : ILinked { public ILinked? Next { get; set; } }

    public class Tail : ILinked { public Head? Back { get; set; } }

    public record HeadRecord(TailDto? Next);

    public class TailDto { public HeadRecord? Back { get; set; } }

    [Fact]
    public void Map_ConstructorCycleClosedThroughAnInterfaceMemberMappedByInstance_ThrowsDeltaMapperException()
    {
        var mapper = MapperFor(p =>
        {
            p.Add<Head, HeadRecord>();
            p.Add<Tail, TailDto>();
        });
        var head = new Head();
        head.Next = new Tail { Back = head };

        var act = () => mapper.Map<Head, HeadRecord>(head);

        act.Should().Throw<DeltaMapperException>().WithMessage("*HeadRecord*constructor*");
    }

    // ── A member read by MapFrom ──────────────────────────────────────────────

    public class Forwarding { public Relay? Target { get; set; } }

    public class Relay { public Forwarding? Back { get; set; } }

    public record ForwardingRecord(RelayDto? Following);

    public class RelayDto { public ForwardingRecord? Back { get; set; } }

    [Fact]
    public void Map_ConstructorCycleClosedThroughAMapFromMember_ThrowsDeltaMapperException()
    {
        var mapper = MapperFor(p =>
        {
            p.Add<Forwarding, ForwardingRecord>().ForMember(d => d.Following, o => o.MapFrom(s => s.Target));
            p.Add<Relay, RelayDto>();
        });
        var forwarding = new Forwarding();
        forwarding.Target = new Relay { Back = forwarding };

        var act = () => mapper.Map<Forwarding, ForwardingRecord>(forwarding);

        act.Should().Throw<DeltaMapperException>().WithMessage("*ForwardingRecord*constructor*");
    }

    // ── A dictionary value ─────────────────────────────────────────────────────

    public class Registry { public Dictionary<string, Registry> Entries { get; set; } = []; }

    public record RegistryRecord(Dictionary<string, RegistryRecord> Entries);

    [Fact]
    public void Map_ConstructorCycleClosedThroughADictionaryValue_ThrowsDeltaMapperException()
    {
        var mapper = MapperFor(p => p.Add<Registry, RegistryRecord>());
        var registry = new Registry();
        registry.Entries["self"] = registry;

        var act = () => mapper.Map<Registry, RegistryRecord>(registry);

        act.Should().Throw<DeltaMapperException>().WithMessage("*RegistryRecord*constructor*");
    }

    // ── A list of nullable structs ─────────────────────────────────────────────

    public struct Slot { public Basket? Owner { get; set; } }

    public class Basket { public List<Slot> Slots { get; set; } = []; }

    public record struct SlotRecord(BasketRecord? Owner);

    public record BasketRecord(List<SlotRecord?> Slots);

    [Fact]
    public void Map_ConstructorCycleClosedThroughAListOfNullableStructs_ThrowsDeltaMapperException()
    {
        var mapper = MapperFor(p =>
        {
            p.Add<Basket, BasketRecord>();
            p.Add<Slot, SlotRecord>();
        });
        var basket = new Basket();
        basket.Slots.Add(new Slot { Owner = basket });

        var act = () => mapper.Map<Basket, BasketRecord>(basket);

        act.Should().Throw<DeltaMapperException>().WithMessage("*BasketRecord*constructor*");
    }
}
