using DeltaMapper.Configuration;
using FluentAssertions;
using Xunit;
using static DeltaMapper.UnitTests.TestMappers;

namespace DeltaMapper.UnitTests;

/// <summary>A struct member whose pair has its own map runs that map, in Map and in ProjectTo.</summary>
public class StructMemberMapTests
{
    public struct Money { public int Amount { get; set; } }

    public class MoneyDto { public int Amount { get; set; } }

    public struct MoneyView { public int Amount { get; set; } }

    public class Sale { public Money Price { get; set; } }

    public class SaleDto { public MoneyDto? Price { get; set; } }

    public class SaleView { public MoneyView Price { get; set; } }

    public record SaleRecord(MoneyDto? Price);

    public class Receipt { public MoneyDto? Paid { get; set; } }

    private static readonly MapperConfiguration Config = ConfigurationFor(p =>
    {
        p.Add<Money, MoneyDto>();
        p.Add<Money, MoneyView>();
        p.Add<Sale, SaleDto>();
        p.Add<Sale, SaleView>();
        p.Add<Sale, SaleRecord>();
        p.Add<Sale, Receipt>().ForMember(d => d.Paid, o => o.MapFrom(s => s.Price));
    });

    private static void MapAndProjectToGive<TDestination>(int amount, Func<TDestination, int?> read)
    {
        var sale = new Sale { Price = new Money { Amount = amount } };

        read(Config.CreateMapper().Map<Sale, TDestination>(sale)).Should().Be(amount);
        read(new[] { sale }.AsQueryable().Select(Config.GetProjection<Sale, TDestination>()).Single()).Should().Be(amount);
    }

    [Theory]
    [InlineData(7)]
    [InlineData(0)]
    public void A_property_a_record_parameter_and_a_MapFrom_run_the_registered_map(int amount)
    {
        MapAndProjectToGive<SaleDto>(amount, d => d.Price?.Amount);
        MapAndProjectToGive<SaleView>(amount, d => d.Price.Amount);
        MapAndProjectToGive<SaleRecord>(amount, d => d.Price?.Amount);
        MapAndProjectToGive<Receipt>(amount, d => d.Paid?.Amount);
    }

    [Fact]
    public void Patch_writes_the_mapped_struct_and_reports_the_change()
    {
        var diff = Config.CreateMapper().Patch(
            new Sale { Price = new Money { Amount = 7 } }, new SaleDto { Price = new MoneyDto { Amount = 1 } });

        diff.Result.Price!.Amount.Should().Be(7);
        diff.HasChanges.Should().BeTrue();
    }

    [Fact]
    public void A_type_converter_for_the_pair_still_ranks_above_its_map()
    {
        var config = ConfigurationFor(
            p => { p.Add<Money, MoneyDto>(); p.Add<Sale, SaleDto>(); },
            cfg => cfg.CreateTypeConverter<Money, MoneyDto>(m => new MoneyDto { Amount = -m.Amount }));

        config.CreateMapper().Map<SaleDto>(new Sale { Price = new Money { Amount = 7 } }).Price!.Amount.Should().Be(-7);
    }

    [Fact]
    public void Strict_reports_the_member_only_when_the_pair_has_no_map()
    {
        var withMap = () => ConfigurationFor(p => { p.Add<Money, MoneyDto>(); p.Add<Sale, SaleDto>(); })
            .AssertConfigurationIsValid(ValidationRules.Strict);
        var withoutMap = () => ConfigurationFor(p => p.Add<Sale, SaleDto>()).AssertConfigurationIsValid(ValidationRules.Strict);

        withMap.Should().NotThrow();
        withoutMap.Should().Throw<DeltaMapperException>().WithMessage("*Price*Money*MoneyDto*");
    }
}
