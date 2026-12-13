using DeltaMapper.Configuration;
using FluentAssertions;
using Xunit;
using static DeltaMapper.UnitTests.TestMappers;

namespace DeltaMapper.UnitTests;

/// <summary>An included nullable struct member feeds the destination from the struct's properties.</summary>
public class IncludeNullableStructMemberTests
{
    public struct Name
    {
        public string? First { get; set; }
        public int Count { get; set; }
    }

    public class Holder { public Name? Body { get; set; } }
    public class Settable { public string? First { get; set; } public int Count { get; set; } = 7; }
    public record Positional(string? First = "dflt", int Count = 3);
    public class FirstOnly { public string? First { get; set; } }
    public class WrapperNamed { public string? First { get; set; } public bool HasValue { get; set; } public Name? Value { get; set; } }

    public class Detail { public int Level { get; set; } }
    public struct Tagged { public string? Label { get; set; } public Detail? Detail { get; set; } }
    public class TaggedHolder { public Tagged? Body { get; set; } }
    public class Flat { public string? Label { get; set; } public int DetailLevel { get; set; } = 9; }

    public struct Core { public int Level { get; set; } }
    public struct Shell { public string? Label { get; set; } public Core? Core { get; set; } }
    public class ShellHolder { public Shell? Body { get; set; } }
    public class FlatShell { public string? Label { get; set; } public int CoreLevel { get; set; } = 9; }

    public class OwnFirstHolder { public string? First { get; set; } public Name? Body { get; set; } }

    [Fact]
    public void A_present_value_fills_the_destination_from_the_structs_properties()
    {
        var mapper = MapperFor(p => p.Add<Holder, Settable>().IncludeMembers(s => s.Body));

        var result = mapper.Map<Holder, Settable>(new Holder { Body = new Name { First = "Ann", Count = 2 } });

        result.First.Should().Be("Ann");
        result.Count.Should().Be(2);
    }

    [Fact]
    public void A_null_value_leaves_the_defaults_as_a_null_included_class_does()
    {
        var mapper = MapperFor(p =>
        {
            p.Add<Holder, Settable>().IncludeMembers(s => s.Body);
            p.Add<Holder, Positional>().IncludeMembers(s => s.Body);
        });

        var settable = mapper.Map<Holder, Settable>(new Holder { Body = null });
        var positional = mapper.Map<Holder, Positional>(new Holder { Body = null });

        settable.First.Should().BeNull();
        settable.Count.Should().Be(7);
        positional.Should().Be(new Positional("dflt", 3));
    }

    [Fact]
    public void ProjectTo_gives_the_structs_values_for_a_present_value()
    {
        var config = ConfigurationFor(p => p.Add<Holder, Positional>().IncludeMembers(s => s.Body));
        var holder = new Holder { Body = new Name { First = "Bo", Count = 5 } };

        var projected = config.GetProjection<Holder, Positional>().Compile()(holder);

        projected.Should().Be(new Positional("Bo", 5));
        projected.Should().Be(config.CreateMapper().Map<Holder, Positional>(holder));
    }

    [Fact]
    public void ProjectTo_of_a_null_value_throws_as_for_a_null_included_class()
    {
        var config = ConfigurationFor(p => p.Add<Holder, Positional>().IncludeMembers(s => s.Body));
        var projection = config.GetProjection<Holder, Positional>().Compile();

        var projecting = () => projection(new Holder { Body = null });

        projecting.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void Source_validation_counts_the_structs_properties_and_not_HasValue_or_Value()
    {
        var config = ConfigurationFor(p => p.Add<Holder, Positional>(MemberList.Source).IncludeMembers(s => s.Body));

        config.AssertConfigurationIsValid();
    }

    [Fact]
    public void Source_validation_reports_a_struct_property_no_member_consumes()
    {
        var config = ConfigurationFor(p => p.Add<Holder, FirstOnly>(MemberList.Source).IncludeMembers(s => s.Body));

        config.Invoking(c => c.AssertConfigurationIsValid()).Should().Throw<DeltaMapperException>()
            .Where(e => e.Message.Contains("'Body.Count'") && !e.Message.Contains("Body.First")
                        && !e.Message.Contains("HasValue") && !e.Message.Contains("Body.Value"));
    }

    [Fact]
    public void A_destination_named_HasValue_or_Value_does_not_bind_to_the_wrapper()
    {
        var config = ConfigurationFor(p => p.Add<Holder, WrapperNamed>().IncludeMembers(s => s.Body));

        var result = config.CreateMapper().Map<Holder, WrapperNamed>(new Holder { Body = new Name { First = "Ann" } });

        result.First.Should().Be("Ann");
        result.HasValue.Should().BeFalse();
        result.Value.Should().BeNull();
        config.Invoking(c => c.AssertConfigurationIsValid()).Should().Throw<DeltaMapperException>()
            .Where(e => e.Message.Contains("'HasValue'") && e.Message.Contains("'Value'"));
    }

    [Fact]
    public void A_name_the_source_and_the_struct_both_have_is_ambiguous_as_for_a_class()
    {
        var building = () => ConfigurationFor(p => p.Add<OwnFirstHolder, FirstOnly>().IncludeMembers(s => s.Body));

        building.Should().Throw<DeltaMapperException>().WithMessage("*Ambiguous source for member 'First'*First, Body.First*");
    }

    [Fact]
    public void Map_flattens_through_the_structs_members()
    {
        var mapper = MapperFor(p => p.Add<TaggedHolder, Flat>().IncludeMembers(s => s.Body));

        var result = mapper.Map<TaggedHolder, Flat>(
            new TaggedHolder { Body = new Tagged { Label = "L", Detail = new Detail { Level = 4 } } });

        result.Label.Should().Be("L");
        result.DetailLevel.Should().Be(4);
    }

    [Fact]
    public void Map_of_a_flattened_path_leaves_the_default_when_the_value_or_a_member_on_the_path_is_null()
    {
        var mapper = MapperFor(p => p.Add<TaggedHolder, Flat>().IncludeMembers(s => s.Body));

        var noValue = mapper.Map<TaggedHolder, Flat>(new TaggedHolder { Body = null });
        var noDetail = mapper.Map<TaggedHolder, Flat>(new TaggedHolder { Body = new Tagged { Label = "L" } });

        noValue.DetailLevel.Should().Be(9);
        noDetail.DetailLevel.Should().Be(9);
        noDetail.Label.Should().Be("L");
    }

    [Fact]
    public void ProjectTo_flattens_through_the_structs_members()
    {
        var config = ConfigurationFor(p => p.Add<TaggedHolder, Flat>().IncludeMembers(s => s.Body));
        var holder = new TaggedHolder { Body = new Tagged { Label = "L", Detail = new Detail { Level = 4 } } };

        var projected = config.GetProjection<TaggedHolder, Flat>().Compile()(holder);

        projected.Label.Should().Be("L");
        projected.DetailLevel.Should().Be(4);
    }

    [Fact]
    public void Source_validation_accepts_a_path_flattened_through_the_struct()
    {
        var config = ConfigurationFor(p => p.Add<TaggedHolder, Flat>(MemberList.Both).IncludeMembers(s => s.Body));

        config.AssertConfigurationIsValid();
    }

    public static TheoryData<Shell?, string?, int> ShellCases => new()
    {
        { new Shell { Label = "L", Core = new Core { Level = 4 } }, "L", 4 },
        { new Shell { Label = "L", Core = new Core { Level = 0 } }, "L", 0 },
        { new Shell { Label = "L", Core = null }, "L", 9 },
        { null, null, 9 },
    };

    [Theory]
    [MemberData(nameof(ShellCases))]
    public void Map_reads_a_nullable_struct_inside_an_included_nullable_struct(Shell? body, string? label, int coreLevel)
    {
        var mapper = MapperFor(p => p.Add<ShellHolder, FlatShell>().IncludeMembers(s => s.Body));

        var result = mapper.Map<ShellHolder, FlatShell>(new ShellHolder { Body = body });

        result.Label.Should().Be(label);
        result.CoreLevel.Should().Be(coreLevel);
    }

    [Fact]
    public void ProjectTo_reads_a_nullable_struct_inside_an_included_nullable_struct_when_both_are_present()
    {
        var mapper = MapperFor(p => p.Add<ShellHolder, FlatShell>().IncludeMembers(s => s.Body));
        var source = new[] { new ShellHolder { Body = new Shell { Label = "L", Core = new Core { Level = 4 } } } }.AsQueryable();

        var result = mapper.ProjectTo<ShellHolder, FlatShell>(source).Single();

        result.Label.Should().Be("L");
        result.CoreLevel.Should().Be(4);
    }

    public class CoreLevelOnly { public int CoreLevel { get; set; } }

    [Fact]
    public void ProjectTo_gives_the_default_for_a_null_nullable_struct_on_the_path_as_Map_does()
    {
        var config = ConfigurationFor(p => p.Add<ShellHolder, CoreLevelOnly>().IncludeMembers(s => s.Body));
        var holder = new ShellHolder { Body = new Shell { Label = "L", Core = null } };

        var projected = config.GetProjection<ShellHolder, CoreLevelOnly>().Compile()(holder);

        projected.CoreLevel.Should().Be(0);
        projected.CoreLevel.Should().Be(config.CreateMapper().Map<ShellHolder, CoreLevelOnly>(holder).CoreLevel);
    }
}
