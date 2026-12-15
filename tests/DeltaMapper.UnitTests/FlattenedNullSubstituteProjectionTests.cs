using FluentAssertions;
using Xunit;
using static DeltaMapper.UnitTests.FlattenedNullSubstituteTests;
using static DeltaMapper.UnitTests.TestMappers;

namespace DeltaMapper.UnitTests;

/// <summary>ProjectTo gives a flattened member its value, or the substitute for a null on its path.</summary>
public class FlattenedNullSubstituteProjectionTests
{
    private class IntDest { public int InnerTotal { get; set; } }
    private class LongDest { public long InnerTotal { get; set; } }

    private static readonly MapperConfiguration Config = ConfigurationFor(p =>
    {
        p.Add<Outer, IntDest>().ForMember(d => d.InnerTotal, o => o.NullSubstitute(-1));
        p.Add<Outer, LongDest>().ForMember(d => d.InnerTotal, o => o.NullSubstitute(0L));
    });

    private static TDest Project<TDest>(Outer source) where TDest : class
        => new[] { source }.AsQueryable().Select(Config.GetProjection<Outer, TDest>()).Single();

    public static TheoryData<Outer, int?> OuterRows() => new()
    {
        { new Outer { Inner = new Inner { Total = 7 } }, 7 },
        { new Outer { Inner = new Inner() }, null },
        { new Outer(), null },
    };

    [Theory]
    [MemberData(nameof(OuterRows))]
    public void A_flattened_member_gives_its_value_or_the_substitute_for_a_null_leaf_or_intermediate(Outer source, int? total)
        => Project<IntDest>(source).InnerTotal.Should().Be(total ?? -1);

    [Theory]
    [MemberData(nameof(OuterRows))]
    public void A_flattened_member_whose_substitute_is_null_gives_its_value_or_the_default(Outer source, int? total)
    {
        var config = ConfigurationFor(p => p.Add<Outer, IntDest>().ForMember(d => d.InnerTotal, o => o.NullSubstitute(null)));

        new[] { source }.AsQueryable().Select(config.GetProjection<Outer, IntDest>()).Single().InnerTotal.Should().Be(total ?? 0);
    }

    [Theory]
    [MemberData(nameof(OuterRows))]
    public void A_flattened_member_that_widens_gives_its_value_or_the_substitute_in_the_member_type(Outer source, int? total)
        => Project<LongDest>(source).InnerTotal.Should().Be(total ?? 0L);

    [Theory]
    [MemberData(nameof(OuterRows))]
    public void A_member_flattened_through_an_included_member_gives_its_value_or_the_substitute(Outer source, int? total)
    {
        var config = ConfigurationFor(p => p.Add<Wrapper, IntDest>()
            .IncludeMembers(w => w.Content).ForMember(d => d.InnerTotal, o => o.NullSubstitute(-1)));
        var rows = new[] { new Wrapper { Content = source }, new Wrapper() }.AsQueryable();

        rows.Select(config.GetProjection<Wrapper, IntDest>()).Select(d => d.InnerTotal).Should().Equal(total ?? -1, -1);
    }

    public enum Stage { Open, Done }

    public enum StageDto { Done, Open }

    public class Job { public Stage Stage { get; set; } }

    public class Ticket { public Job? Job { get; set; } }

    private class TicketText { public string JobStage { get; set; } = ""; }

    private class TicketStage { public StageDto JobStage { get; set; } }

    [Fact]
    public void A_flattened_enum_converts_as_Map_does_or_gives_the_substitute_when_the_option_is_on()
    {
        var config = ConfigurationFor(
            p =>
            {
                p.Add<Ticket, TicketText>().ForMember(d => d.JobStage, o => o.NullSubstitute("none"));
                p.Add<Ticket, TicketStage>().ForMember(d => d.JobStage, o => o.NullSubstitute(StageDto.Done));
            },
            cfg => cfg.ConvertSimpleTypes());
        var tickets = new[] { new Ticket { Job = new Job { Stage = Stage.Open } }, new Ticket() }.AsQueryable();

        tickets.Select(config.GetProjection<Ticket, TicketText>()).Select(d => d.JobStage).Should().Equal("Open", "none");
        tickets.Select(config.GetProjection<Ticket, TicketStage>()).Select(d => d.JobStage).Should().Equal(StageDto.Open, StageDto.Done);
    }

    public struct Size { public int Width { get; set; } }

    public class Box { public Size Size { get; set; } }

    public class BoxDto { public int SizeWidth { get; set; } }

    [Fact]
    public void A_path_of_structs_that_cannot_be_null_gives_its_value_as_Map_does()
    {
        var config = ConfigurationFor(p => p.Add<Box, BoxDto>().ForMember(d => d.SizeWidth, o => o.NullSubstitute(-1)));
        var box = new Box { Size = new Size { Width = 7 } };

        new[] { box }.AsQueryable().Select(config.GetProjection<Box, BoxDto>()).Single().SizeWidth.Should().Be(7);
        config.CreateMapper().Map<BoxDto>(box).SizeWidth.Should().Be(7);
    }
}
