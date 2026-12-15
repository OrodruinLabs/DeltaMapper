using DeltaMapper.Configuration;
using FluentAssertions;
using Xunit;
using static DeltaMapper.UnitTests.TestMappers;

namespace DeltaMapper.UnitTests;

/// <summary>Null skipping through an unflattened member, an included member and Strict validation.</summary>
public class SkipNullSourceMembersShapesTests
{
    public class FlatForm
    {
        public string? AddressCity { get; set; }
        public string? AddressStreet { get; set; }
    }

    public class Address
    {
        public string? City { get; set; }
        public string? Street { get; set; }
    }

    public class FlatCard { public Address? Address { get; set; } = new() { City = "old city", Street = "old street" }; }

    private static IMapper SkippingMapper(Action<MapsProfile> maps)
        => ConfigurationFor(maps, cfg => cfg.SkipNullSourceMembers()).CreateMapper();

    [Fact]
    public void Map_UnflattenedMemberWithEveryPartNull_KeepsTheObject()
    {
        var existing = new FlatCard();
        var oldAddress = existing.Address;

        var result = SkippingMapper(p => p.Add<FlatForm, FlatCard>()).Map(new FlatForm(), existing);

        result.Address.Should().BeSameAs(oldAddress);
    }

    [Fact]
    public void Map_UnflattenedMemberWithOnePartNull_KeepsTheOldObjectsValueOfThatPart()
    {
        var existing = new FlatCard();
        var oldAddress = existing.Address;

        var result = SkippingMapper(p => p.Add<FlatForm, FlatCard>()).Map(new FlatForm { AddressCity = "Rome" }, existing);

        result.Address!.City.Should().Be("Rome");
        result.Address.Street.Should().Be("old street", "a null part is a null source member, so it keeps its value");
        oldAddress!.City.Should().Be("old city", "the old object is copied from, never written into");
    }

    [Fact]
    public void Map_UnflattenedMemberWithOnePartNullAndNoOldObject_LeavesThatPartUnset()
    {
        var existing = new FlatCard { Address = null };

        var result = SkippingMapper(p => p.Add<FlatForm, FlatCard>()).Map(new FlatForm { AddressCity = "Rome" }, existing);

        result.Address!.City.Should().Be("Rome");
        result.Address.Street.Should().BeNull();
    }

    [Fact]
    public void Map_UnflattenedMemberToANewDestination_KeepsTheInitializersValueOfThatPart()
    {
        var result = SkippingMapper(p => p.Add<FlatForm, FlatCard>()).Map<FlatForm, FlatCard>(new FlatForm { AddressCity = "Rome" });

        result.Address!.Street.Should().Be("old street");
    }

    public record FlatRecord { public Address? Address { get; init; } }

    [Fact]
    public void Map_UnflattenedInitMemberWithOnePartNull_KeepsThePassedObjectsValueOfThatPart()
    {
        var passed = new FlatRecord { Address = new Address { City = "old city", Street = "old street" } };

        var result = SkippingMapper(p => p.Add<FlatForm, FlatRecord>()).Map(new FlatForm { AddressCity = "Rome" }, passed);

        result.Address.Should().BeEquivalentTo(new Address { City = "Rome", Street = "old street" });
        passed.Address!.City.Should().Be("old city", "the passed object is copied from, never written into");
    }

    public record FlatPositional(Address? Address);

    [Fact]
    public void Map_UnflattenedParameterWithOnePartNull_KeepsThePassedObjectsValueOfThatPart()
    {
        var oldAddress = new Address { City = "old city", Street = "old street" };

        var result = SkippingMapper(p => p.Add<FlatForm, FlatPositional>())
            .Map(new FlatForm { AddressCity = "Rome" }, new FlatPositional(oldAddress));

        result.Address.Should().BeEquivalentTo(new Address { City = "Rome", Street = "old street" });
        oldAddress.City.Should().Be("old city", "the passed object is copied from, never written into");
    }

    [Fact]
    public void Map_UnflattenedParameterWithOnePartNullAndNoOldObject_LeavesThatPartUnset()
    {
        var result = SkippingMapper(p => p.Add<FlatForm, FlatPositional>())
            .Map(new FlatForm { AddressCity = "Rome" }, new FlatPositional((Address?)null));

        result.Address.Should().BeEquivalentTo(new Address { City = "Rome" });
    }

    [Fact]
    public void Map_UnflattenedParameterWithNoInstancePassed_BuildsTheObjectFromTheSetParts()
    {
        var result = SkippingMapper(p => p.Add<FlatForm, FlatPositional>()).Map<FlatForm, FlatPositional>(new FlatForm { AddressCity = "Rome" });

        result.Address.Should().BeEquivalentTo(new Address { City = "Rome" });
    }

    [Fact]
    public void Map_UnflattenedParameterWithEveryPartNull_KeepsThePassedObject()
    {
        var oldAddress = new Address { City = "old city", Street = "old street" };

        var result = SkippingMapper(p => p.Add<FlatForm, FlatPositional>()).Map(new FlatForm(), new FlatPositional(oldAddress));

        result.Address.Should().BeSameAs(oldAddress);
    }

    [Fact]
    public void Map_UnflattenedInitMemberWithEveryPartNull_KeepsThePassedObject()
    {
        var passed = new FlatRecord { Address = new Address { City = "old city", Street = "old street" } };

        var result = SkippingMapper(p => p.Add<FlatForm, FlatRecord>()).Map(new FlatForm(), passed);

        result.Address.Should().BeSameAs(passed.Address);
    }

    [Fact]
    public void Map_AllowNullUnflattenedMember_WritesTheNullPart()
    {
        var mapper = SkippingMapper(p => p.Add<FlatForm, FlatCard>().ForMember(d => d.Address, o => o.AllowNull()));

        var result = mapper.Map(new FlatForm { AddressCity = "Rome" }, new FlatCard());

        result.Address.Should().BeEquivalentTo(new Address { City = "Rome" }, "a part that accepts null is written as null");
    }

    public class FlatSettable
    {
        public FlatSettable(Address? address) => Address = address;

        public Address? Address { get; set; }
    }

    [Fact]
    public void Map_UnflattenedParameterFilledInPlace_KeepsTheOldObjectsValueOfThatPart()
    {
        var mapper = ConfigurationFor(
            p => p.Add<FlatForm, FlatSettable>(), cfg => cfg.SkipNullSourceMembers().FillExistingDestinationsInPlace()).CreateMapper();
        var passed = new FlatSettable(new Address { City = "old city", Street = "old street" });

        var result = mapper.Map(new FlatForm { AddressCity = "Rome" }, passed);

        result.Should().BeSameAs(passed);
        result.Address.Should().BeEquivalentTo(new Address { City = "Rome", Street = "old street" });
    }

    [Fact]
    public void Patch_UnflattenedMemberWithOnePartNull_ReportsOnlyThePartThatChanged()
    {
        var diff = SkippingMapper(p => p.Add<FlatForm, FlatCard>()).Patch(new FlatForm { AddressCity = "Rome" }, new FlatCard());

        diff.Changes.Select(change => change.PropertyName).Should().Equal("Address.City");
    }

    public class Body { public string? Title { get; set; } }
    public class Envelope { public Body? Body { get; set; } }
    public class Letter { public string? Title { get; set; } = "old title"; }

    [Fact]
    public void Map_IncludedMemberThatIsNull_KeepsTheMember()
    {
        var mapper = SkippingMapper(p => p.Add<Envelope, Letter>().IncludeMembers(s => s.Body));

        var result = mapper.Map(new Envelope(), new Letter());

        result.Title.Should().Be("old title");
    }

    [Fact]
    public void Map_IncludedMemberWithANullProperty_KeepsTheMember()
    {
        var mapper = SkippingMapper(p => p.Add<Envelope, Letter>().IncludeMembers(s => s.Body));

        var result = mapper.Map(new Envelope { Body = new Body() }, new Letter());

        result.Title.Should().Be("old title");
    }

    public class Reading { public int? Count { get; set; } }
    public class Tally { public int Count { get; set; } }
    public record PositionalTally(int Count);

    private static MapperConfiguration ConfigWith<TDestination>(bool skips)
        => ConfigurationFor(
            maps => maps.Add<Reading, TDestination>(MemberList.None),
            skips ? cfg => cfg.SkipNullSourceMembers() : null);

    [Fact]
    public void Strict_NullableToNonNullable_IsQuietForAPropertyThatSkipsNulls()
    {
        var config = ConfigWith<Tally>(skips: true);

        var act = () => config.AssertConfigurationIsValid(ValidationRules.NullableToNonNullable);

        act.Should().NotThrow("a null is skipped, so no value is lost");
    }

    [Fact]
    public void Strict_NullableToNonNullable_StillReportsAConstructorParameter()
    {
        var config = ConfigWith<PositionalTally>(skips: true);

        var act = () => config.AssertConfigurationIsValid(ValidationRules.NullableToNonNullable);

        act.Should().Throw<DeltaMapperException>().WithMessage("*'Count'*'PositionalTally'*");
    }

    [Fact]
    public void Strict_NullableToNonNullable_ReportsAPropertyWhenTheMapDoesNotSkip()
    {
        var config = ConfigWith<Tally>(skips: false);

        var act = () => config.AssertConfigurationIsValid(ValidationRules.NullableToNonNullable);

        act.Should().Throw<DeltaMapperException>().WithMessage("*'Count'*");
    }
}
