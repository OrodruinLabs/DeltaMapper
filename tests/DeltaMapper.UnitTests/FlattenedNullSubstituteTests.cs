using DeltaMapper.Configuration;
using FluentAssertions;
using Xunit;
using static DeltaMapper.UnitTests.TestMappers;

namespace DeltaMapper.UnitTests;

/// <summary>A NullSubstitute on a flattened member (InnerTotal from Inner.Total) reads its flattened source.</summary>
public class FlattenedNullSubstituteTests
{
    public class Inner { public int? Total { get; set; } public string? Name { get; set; } }
    public class Outer { public Inner? Inner { get; set; } }
    public class DeepOuter { public Outer? Outer { get; set; } }
    public class Wrapper { public Outer? Content { get; set; } }
    public class OwnAndFlat { public int? InnerTotal { get; set; } public Inner? Inner { get; set; } }
    public class IncludedBody { public int? InnerTotal { get; set; } public Inner? Inner { get; set; } }
    public class IncludedBodyHolder { public IncludedBody? Content { get; set; } }
    public class Extra { public int? InnerTotal { get; set; } }
    public class FlatAndExtra { public Inner? Inner { get; set; } public Extra? Extra { get; set; } }
    public class Address { public string City { get; set; } = ""; }
    public class Place { public Address? Home { get; set; } }
    public class Holder { public Place? Place { get; set; } }
    public class OpaqueSource { public object? InnerTotal { get; set; } }

    private class FlatDest { public int InnerTotal { get; set; } }
    private class WideFlatDest { public long InnerTotal { get; set; } }
    private class DeepFlatDest { public int OuterInnerTotal { get; set; } }
    private class NameDest { public int InnerName { get; set; } }
    private class PlaceDest { public string PlaceHome { get; set; } = ""; }
    private record PositionalDest(int InnerTotal);

    private static readonly MapperConfiguration Config = ConfigurationFor(p =>
    {
        p.Add<Outer, FlatDest>().ForMember(d => d.InnerTotal, o => o.NullSubstitute(-1));
        p.Add<Outer, WideFlatDest>().ForMember(d => d.InnerTotal, o => o.NullSubstitute(-1));
        p.Add<Outer, PositionalDest>().ForMember(d => d.InnerTotal, o => o.NullSubstitute(-1));
        p.Add<Wrapper, FlatDest>().IncludeMembers(w => w.Content).ForMember(d => d.InnerTotal, o => o.NullSubstitute(-1));
        p.Add<DeepOuter, DeepFlatDest>().ForMember(d => d.OuterInnerTotal, o => o.NullSubstitute(-1));
        p.Add<OwnAndFlat, FlatDest>().ForMember(d => d.InnerTotal, o => o.NullSubstitute(-1));
        p.Add<IncludedBodyHolder, FlatDest>().IncludeMembers(h => h.Content).ForMember(d => d.InnerTotal, o => o.NullSubstitute(-1));
        p.Add<Outer, NameDest>().ForMember(d => d.InnerName, o => o.NullSubstitute(-1));
        p.Add<Holder, PlaceDest>().ForMember(d => d.PlaceHome, o => o.NullSubstitute("none"));
        p.Add<OpaqueSource, FlatDest>().ForMember(d => d.InnerTotal, o => o.NullSubstitute(-1));
    });

    private static readonly IMapper Mapper = Config.CreateMapper();

    public static TheoryData<Outer, int> OuterRows() => new()
    {
        { new Outer { Inner = new Inner { Total = 7 } }, 7 },
        { new Outer { Inner = new Inner() }, -1 },
        { new Outer(), -1 },
    };

    [Theory]
    [MemberData(nameof(OuterRows))]
    public void A_flattened_member_gives_its_value_or_the_substitute_for_a_null_leaf_or_intermediate(
        Outer source, int expected)
        => Mapper.Map<Outer, FlatDest>(source).InnerTotal.Should().Be(expected);

    [Theory]
    [MemberData(nameof(OuterRows))]
    public void A_flattened_constructor_parameter_gives_its_value_or_the_substitute(Outer source, int expected)
        => Mapper.Map<Outer, PositionalDest>(source).InnerTotal.Should().Be(expected);

    [Theory]
    [MemberData(nameof(OuterRows))]
    public void A_flattened_member_that_widens_gives_its_value_or_the_substitute_in_the_member_type(
        Outer source, int expected)
        => Mapper.Map<Outer, WideFlatDest>(source).InnerTotal.Should().Be(expected);

    public static TheoryData<DeepOuter, int> DeepRows() => new()
    {
        { new DeepOuter { Outer = new Outer { Inner = new Inner { Total = 7 } } }, 7 },
        { new DeepOuter { Outer = new Outer { Inner = new Inner() } }, -1 },
        { new DeepOuter { Outer = new Outer() }, -1 },
        { new DeepOuter(), -1 },
    };

    [Theory]
    [MemberData(nameof(DeepRows))]
    public void A_member_flattened_through_two_levels_gives_its_value_or_the_substitute(DeepOuter source, int expected)
        => Mapper.Map<DeepOuter, DeepFlatDest>(source).OuterInnerTotal.Should().Be(expected);

    public static TheoryData<Wrapper, int> IncludedRows() => new()
    {
        { new Wrapper { Content = new Outer { Inner = new Inner { Total = 7 } } }, 7 },
        { new Wrapper { Content = new Outer { Inner = new Inner() } }, -1 },
        { new Wrapper { Content = new Outer() }, -1 },
        { new Wrapper(), -1 },
    };

    [Theory]
    [MemberData(nameof(IncludedRows))]
    public void A_member_flattened_through_an_included_member_gives_its_value_or_the_substitute(
        Wrapper source, int expected)
        => Mapper.Map<Wrapper, FlatDest>(source).InnerTotal.Should().Be(expected);

    [Fact]
    public void Patch_reports_a_flattened_member_changing_to_its_source_value()
    {
        var diff = Mapper.Patch(new Outer { Inner = new Inner { Total = 7 } }, new FlatDest { InnerTotal = 3 });

        diff.Changes.Should().ContainSingle(c => c.PropertyName == "InnerTotal" && (int?)c.From == 3 && (int?)c.To == 7);
    }

    // ── Binding order: own, flattened, included, included-flattened ──────────

    public static TheoryData<int?, int?, int> PrecedenceRows() => new()
    {
        { 5, 7, 5 },
        { null, 7, -1 },
    };

    [Theory]
    [MemberData(nameof(PrecedenceRows))]
    public void An_own_property_ranks_above_a_flattened_path(int? own, int? flattened, int expected)
    {
        var source = new OwnAndFlat { InnerTotal = own, Inner = new Inner { Total = flattened } };

        Mapper.Map<OwnAndFlat, FlatDest>(source).InnerTotal.Should().Be(expected);
    }

    [Theory]
    [MemberData(nameof(PrecedenceRows))]
    public void An_included_property_ranks_above_the_same_included_members_flattened_path(
        int? property, int? flattened, int expected)
    {
        var source = new IncludedBodyHolder
        {
            Content = new IncludedBody { InnerTotal = property, Inner = new Inner { Total = flattened } },
        };

        Mapper.Map<IncludedBodyHolder, FlatDest>(source).InnerTotal.Should().Be(expected);
    }

    [Fact]
    public void A_flattened_path_and_an_included_property_that_both_match_fail_the_build()
    {
        var building = () => ConfigurationFor(p => p.Add<FlatAndExtra, FlatDest>()
            .IncludeMembers(s => s.Extra)
            .ForMember(d => d.InnerTotal, o => o.NullSubstitute(-1)));

        building.Should().Throw<DeltaMapperException>()
            .WithMessage("*Ambiguous source for member 'InnerTotal'*Inner.Total, Extra.InnerTotal*");
    }

    // ── A source the ordinary binding rejects is not a substitute source ─────

    [Theory]
    [InlineData("abc")]
    [InlineData(null)]
    public void A_flattened_leaf_that_does_not_convert_to_the_member_gives_the_substitute(string? name)
        => Mapper.Map<Outer, NameDest>(new Outer { Inner = new Inner { Name = name } }).InnerName.Should().Be(-1);

    [Fact]
    public void A_flattened_object_leaf_for_a_string_member_gives_the_substitute()
    {
        var source = new Holder { Place = new Place { Home = new Address { City = "Lima" } } };

        Mapper.Map<Holder, PlaceDest>(source).PlaceHome.Should().Be("none");
    }

    [Fact]
    public void An_own_property_whose_value_converts_at_run_time_keeps_its_value()
        => Mapper.Map<OpaqueSource, FlatDest>(new OpaqueSource { InnerTotal = 7 }).InnerTotal.Should().Be(7);

    [Fact]
    public void A_source_member_read_only_through_a_flattened_substitute_counts_as_consumed()
    {
        var config = ConfigurationFor(p => p.Add<Outer, FlatDest>(MemberList.Source)
            .ForMember(d => d.InnerTotal, o => o.NullSubstitute(-1)));

        config.AssertConfigurationIsValid();
    }
}
