using DeltaMapper.Configuration;
using FluentAssertions;
using Xunit;
using static DeltaMapper.UnitTests.TestMappers;
using static DeltaMapper.UnitTests.UnflattenedPartConversionTests;

namespace DeltaMapper.UnitTests;

/// <summary>Strict reports the parts of an unflattened object under the value rules.</summary>
public class UnflattenedPartStrictTests
{
    public class Inner { public int X { get; set; } }

    public class InnerDto { public int X { get; set; } }

    public class Parcel
    {
        public string? Label { get; set; }
        public List<string>? Tags { get; set; }
        public InnerDto? Inner { get; set; }
    }

    public class Shipment { public Parcel? Parcel { get; set; } }

    public class FlatShipment
    {
        public string? ParcelLabel { get; set; }
        public List<int> ParcelTags { get; set; } = [];
        public Inner ParcelInner { get; set; } = new();
    }

    public class NullableZip { public int? AddressZip { get; set; } }

    public record PlacedRecord(Address? Address);

    public record DefaultedShipment(Parcel? Parcel = null);

    public class TagsOnly { public List<int> ParcelTags { get; set; } = []; }

    private static Action Strict<TSource, TDestination>(
        bool convertSimpleTypes = true, bool skipNulls = false, MemberList list = MemberList.Destination,
        Action<IMappingExpression<TSource, TDestination>>? map = null)
    {
        var config = ConfigurationFor(
            maps =>
            {
                var expression = maps.Add<TSource, TDestination>(list);
                map?.Invoke(expression);
                maps.Add<Inner, InnerDto>();
            },
            cfg =>
            {
                if (convertSimpleTypes)
                    cfg.ConvertSimpleTypes();
                if (skipNulls)
                    cfg.SkipNullSourceMembers();
            });
        return () => config.AssertConfigurationIsValid(ValidationRules.Strict);
    }

    [Fact]
    public void Strict_reports_a_part_ProjectTo_refuses()
    {
        Strict<Form, Placed>().Should().Throw<DeltaMapperException>()
            .WithMessage("*'Address.Zip'*converts 'String' to 'Int32'*ProjectTo*");
    }

    [Fact]
    public void Strict_reports_a_nullable_part_read_into_a_non_nullable_part()
    {
        Strict<NullableZip, Placed>().Should().Throw<DeltaMapperException>()
            .WithMessage("*'Address.Zip'*reads 'Int32?' into 'Int32'*");
    }

    [Fact]
    public void Strict_reports_the_parts_no_conversion_fills_a_list_and_a_nested_map()
    {
        Strict<FlatShipment, Shipment>().Should().Throw<DeltaMapperException>()
            .Which.Message.Should().Contain("'Parcel.Tags'").And.Contain("'Parcel.Inner'").And.Contain("MapFrom");
    }

    [Fact]
    public void Strict_passes_enum_to_text_enum_pairs_and_widening_parts()
    {
        Strict<Typed, Placed>().Should().NotThrow();
    }

    [Fact]
    public void Strict_reports_the_unfilled_parts_without_the_option()
    {
        Strict<Form, Placed>(convertSimpleTypes: false).Should().Throw<DeltaMapperException>()
            .WithMessage("*'Address.Zip'*'AddressZip' of type 'String'*'Int32' part*Set 'Address' with MapFrom*");
        Strict<FlatShipment, Shipment>(convertSimpleTypes: false).Should().Throw<DeltaMapperException>()
            .Which.Message.Should().Contain("'Parcel.Tags'").And.Contain("'Parcel.Inner'").And.NotContain("'Parcel.Label'");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Strict_reports_an_unfilled_part_when_no_part_fills_the_member(bool convertSimpleTypes)
    {
        Strict<TagsOnly, Shipment>(convertSimpleTypes, list: MemberList.None).Should().Throw<DeltaMapperException>()
            .WithMessage("*'Parcel.Tags'*'ParcelTags'*");
    }

    [Fact]
    public void Strict_is_silent_about_unfilled_parts_of_a_parameter_that_takes_its_declared_default()
    {
        Strict<TagsOnly, DefaultedShipment>(convertSimpleTypes: false, list: MemberList.None).Should().NotThrow();
    }

    [Fact]
    public void Strict_is_silent_about_a_null_that_a_part_of_a_skipping_property_keeps_out()
    {
        Strict<NullableZip, Placed>(skipNulls: true).Should().NotThrow();
    }

    [Fact]
    public void Strict_reports_a_null_lost_in_a_part_of_a_constructor_parameter_of_a_skipping_map()
    {
        Strict<NullableZip, PlacedRecord>(skipNulls: true).Should().Throw<DeltaMapperException>()
            .WithMessage("*'Address.Zip'*reads 'Int32?' into 'Int32'*");
    }

    [Fact]
    public void Strict_reports_a_null_lost_in_a_part_of_an_AllowNull_member_of_a_skipping_map()
    {
        Strict<NullableZip, Placed>(skipNulls: true, map: e => e.ForMember(d => d.Address, o => o.AllowNull()))
            .Should().Throw<DeltaMapperException>().WithMessage("*'Address.Zip'*reads 'Int32?' into 'Int32'*");
    }
}
