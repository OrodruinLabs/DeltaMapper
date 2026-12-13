using DeltaMapper.Runtime;
using FluentAssertions;
using Xunit;
using static DeltaMapper.UnitTests.TestMappers;

namespace DeltaMapper.UnitTests;

/// <summary>Collection and struct members keep their results when a map is one compiled expression.</summary>
public class CompiledMemberMappingTests
{
    private const int Amount = 5;

    private class Money { public int Amount { get; set; } }

    private struct MoneyStruct { public int Amount { get; set; } }

    private class Purse { public Money First { get; set; } = new(); public Money Second { get; set; } = new(); }

    private class PurseStruct { public MoneyStruct First { get; set; } public MoneyStruct Second { get; set; } }

    private class MoneyList { public List<Money> Items { get; set; } = []; }

    private class MoneyArray { public Money[] Items { get; set; } = []; }

    private class MoneyStructList { public List<MoneyStruct> Items { get; set; } = []; }

    private class MoneyStructArray { public MoneyStruct[] Items { get; set; } = []; }

    private class MoneyDtoList { public List<MoneyDto>? Items { get; set; } }

    private class MoneyDtoArray { public MoneyDto[]? Items { get; set; } }

    private class MoneyDto { public int Amount { get; set; } }

    private class Sequences { public List<int> Numbers { get; set; } = []; public Money[] Coins { get; set; } = []; }

    private class SequencesDto { public int[]? Numbers { get; set; } public List<MoneyDto>? Coins { get; set; } }

    [Fact]
    public void Map_OneSourceIntoTwoStructMembers_FillsBoth()
    {
        var mapper = MapperFor(p => { p.Add<Money, MoneyStruct>(); p.Add<Purse, PurseStruct>(); });
        var money = new Money { Amount = Amount };

        var result = mapper.Map<Purse, PurseStruct>(new Purse { First = money, Second = money });

        result.First.Amount.Should().Be(Amount);
        result.Second.Amount.Should().Be(Amount, "the repeated source is served the filled struct, not a stale one");
    }

    [Fact]
    public void Map_ListOfStructElements_FillsEachElement()
    {
        var mapper = MapperFor(p => { p.Add<Money, MoneyStruct>(); p.Add<MoneyList, MoneyStructList>(); });
        var money = new Money { Amount = Amount };

        var result = mapper.Map<MoneyList, MoneyStructList>(new MoneyList { Items = [money, money] });

        result.Items.Select(i => i.Amount).Should().Equal(Amount, Amount);
    }

    [Fact]
    public void Map_ArrayOfStructElements_FillsEachElement()
    {
        var mapper = MapperFor(p => { p.Add<Money, MoneyStruct>(); p.Add<MoneyArray, MoneyStructArray>(); });

        var result = mapper.Map<MoneyArray, MoneyStructArray>(new MoneyArray { Items = [new Money { Amount = Amount }] });

        result.Items.Select(i => i.Amount).Should().Equal(Amount);
    }

    [Fact]
    public void Map_ListWithANullElement_KeepsTheNullInPlace()
    {
        var mapper = MapperFor(p => { p.Add<Money, MoneyDto>(); p.Add<MoneyList, MoneyDtoList>(); });

        var result = mapper.Map<MoneyList, MoneyDtoList>(new MoneyList { Items = [new Money { Amount = Amount }, null!] });

        result.Items.Should().HaveCount(2);
        result.Items![0].Amount.Should().Be(Amount);
        result.Items[1].Should().BeNull();
    }

    [Fact]
    public void Map_ArrayWithANullElement_KeepsTheNullInPlace()
    {
        var mapper = MapperFor(p => { p.Add<Money, MoneyDto>(); p.Add<MoneyArray, MoneyDtoArray>(); });

        var result = mapper.Map<MoneyArray, MoneyDtoArray>(new MoneyArray { Items = [null!, new Money { Amount = Amount }] });

        result.Items.Should().HaveCount(2);
        result.Items![0].Should().BeNull();
        result.Items[1].Amount.Should().Be(Amount);
    }

    [Fact]
    public void Map_NullCollection_StaysNull()
    {
        var mapper = MapperFor(p => { p.Add<Money, MoneyDto>(); p.Add<MoneyList, MoneyDtoList>(); });

        var result = mapper.Map<MoneyList, MoneyDtoList>(new MoneyList { Items = null! });

        result.Items.Should().BeNull();
    }

    [Fact]
    public void Execute_ForAProxySource_LeavesCollectionMembersUnassigned()
    {
        var config = ConfigurationFor(p => { p.Add<Money, MoneyDto>(); p.Add<Sequences, SequencesDto>(); });
        var proxyContext = new MapperContext(config) { IsProxyMapping = true };
        var source = new Sequences { Numbers = [1, 2], Coins = [new Money { Amount = Amount }] };

        var result = (SequencesDto)config.Execute(source, typeof(Sequences), typeof(SequencesDto), proxyContext);

        result.Numbers.Should().BeNull("a proxy's collection navigations are skipped");
        result.Coins.Should().BeNull("a proxy's collection navigations are skipped");
    }

    [Fact]
    public void Map_ListChangedWhileItIsCopied_ThrowsCollectionModified()
    {
        List<Money> items = [new Money { Amount = Amount }, new Money { Amount = Amount }];
        var mapper = MapperFor(p =>
        {
            p.Add<Money, MoneyDto>().AfterMap((_, _) => items.Add(new Money()));
            p.Add<MoneyList, MoneyDtoList>();
        });

        var act = () => mapper.Map<MoneyList, MoneyDtoList>(new MoneyList { Items = items });

        act.Should().Throw<InvalidOperationException>().WithMessage("*modified*");
    }
}
