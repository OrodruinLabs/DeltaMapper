using FluentAssertions;
using Xunit;
using static DeltaMapper.UnitTests.TestMappers;

namespace DeltaMapper.UnitTests;

/// <summary>A map that does not skip null source members keeps its 1.5.0 result and its allocations.</summary>
public class NullSourceMembersWithoutSettingTests
{
    // Measured at 128 B per call on net10.0 before the setting existed.
    private const long MeasuredResolverPathBytes = 128;
    private const long AllocationAllowanceBytes = 16;

    public enum Level { Low, High }

    public class Form
    {
        public string? Name { get; set; }
        public int? Age { get; set; }
        public List<string>? Tags { get; set; }
        public Level? Level { get; set; }
    }

    public class Record
    {
        public string? Name { get; set; } = "old";
        public int Age { get; set; } = 30;
        public List<string>? Tags { get; set; } = ["old"];
    }

    public class LevelRecord { public Level Level { get; set; } }

    [Fact]
    public void Map_OntoAnExistingDestination_WritesEachNullSourceValue()
    {
        var mapper = MapperFor(p => p.Add<Form, Record>());
        var existing = new Record();

        var result = mapper.Map(new Form(), existing);

        result.Name.Should().BeNull();
        result.Age.Should().Be(0, "a null int? into int gives default, as on 1.5.0");
        result.Tags.Should().BeNull();
    }

    [Fact]
    public void Map_ToANewDestination_GivesNullAndDefaultOverTheInitializers()
    {
        var mapper = MapperFor(p => p.Add<Form, Record>());

        var result = mapper.Map<Form, Record>(new Form());

        result.Name.Should().BeNull();
        result.Age.Should().Be(0);
    }

    [Fact]
    public void Map_NullEnumIntoANonNullableEnum_Throws()
    {
        var mapper = MapperFor(p => p.Add<Form, LevelRecord>());

        var act = () => mapper.Map<Form, LevelRecord>(new Form());

        act.Should().Throw<DeltaMapperException>().WithMessage("*null enum*'Level'*");
    }

    [Fact]
    public void Map_ResolverPathMembers_AllocateWhatTheyDidBeforeTheSettingExisted()
    {
        var mapper = MapperFor(p => p.Add<Form, Record>());
        var form = new Form { Name = "a", Age = 3, Tags = null };

        var bytes = AllocationMeter.BytesPerCall(() => mapper.Map<Form, Record>(form));

        bytes.Should().BeLessThanOrEqualTo(
            MeasuredResolverPathBytes + AllocationAllowanceBytes, "a map without the setting compiles to the same members");
    }
}
