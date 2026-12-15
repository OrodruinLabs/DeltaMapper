using DeltaMapper.Configuration;
using FluentAssertions;
using Xunit;
using static DeltaMapper.UnitTests.TestMappers;
using static DeltaMapper.UnitTests.UnflattenedPartConversionTests;

namespace DeltaMapper.UnitTests;

/// <summary>Converted parts in a constructor parameter, in MemberList.Source and against an included member.</summary>
public class UnflattenedPartShapeTests
{
    public record PlacedRecord(Address Address);

    public class Body { public Address? Address { get; set; } }

    public class Envelope
    {
        public string? AddressZip { get; set; } = "123";
        public Body? Body { get; set; } = new() { Address = new Address { Zip = 5 } };
    }

    private static MapperConfiguration ConfigWith(Action<MapsProfile> maps, bool convertSimpleTypes = true, bool skipNulls = false)
        => ConfigurationFor(maps, cfg =>
        {
            if (convertSimpleTypes)
                cfg.ConvertSimpleTypes();
            if (skipNulls)
                cfg.SkipNullSourceMembers();
        });

    [Fact]
    public void A_record_parameter_built_from_parts_converts_them()
    {
        var mapper = ConfigWith(maps => maps.Add<Form, PlacedRecord>()).CreateMapper();

        mapper.Map<Form, PlacedRecord>(new Form()).Address.Should()
            .BeEquivalentTo(new Address { Zip = 123, Tier = "High", Grade = Grade.High, Rank = 5, Name = "home" });
    }

    [Fact]
    public void A_record_parameter_of_a_skipping_map_keeps_the_passed_part_and_takes_zero_without_one()
    {
        var mapper = ConfigWith(maps => maps.Add<NullableForm, PlacedRecord>(), skipNulls: true).CreateMapper();
        var source = new NullableForm { AddressGrade = Level.Low, AddressRank = 7 };

        mapper.Map(source, new PlacedRecord(new Address { Zip = 9 })).Address.Zip.Should().Be(9);
        mapper.Map<NullableForm, PlacedRecord>(source).Address.Zip.Should().Be(0);
    }

    [Fact]
    public void MemberList_Source_counts_a_converted_part_as_read()
    {
        var config = ConfigWith(maps => maps.Add<Form, Placed>(MemberList.Source));

        var act = () => config.AssertConfigurationIsValid();

        act.Should().NotThrow();
    }

    [Fact]
    public void Without_the_option_MemberList_Source_reports_the_part_that_does_not_assign()
    {
        var config = ConfigWith(maps => maps.Add<Form, Placed>(MemberList.Source), convertSimpleTypes: false);

        var act = () => config.AssertConfigurationIsValid();

        act.Should().Throw<DeltaMapperException>().WithMessage("*AddressZip*");
    }

    [Fact]
    public void A_part_that_now_converts_makes_the_member_ambiguous_with_an_included_member()
    {
        var building = () => ConfigWith(maps => maps.Add<Envelope, Placed>().IncludeMembers(s => s.Body));

        building.Should().Throw<DeltaMapperException>()
            .WithMessage("*Ambiguous source for member 'Address'*AddressZip*Body.Address*");
    }

    [Fact]
    public void Without_the_option_the_included_member_still_feeds_the_member()
    {
        var mapper = ConfigWith(maps => maps.Add<Envelope, Placed>().IncludeMembers(s => s.Body), convertSimpleTypes: false)
            .CreateMapper();

        mapper.Map<Envelope, Placed>(new Envelope()).Address!.Zip.Should().Be(5);
    }
}
