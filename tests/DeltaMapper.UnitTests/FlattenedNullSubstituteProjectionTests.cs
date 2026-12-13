using FluentAssertions;
using Xunit;
using static DeltaMapper.UnitTests.FlattenedNullSubstituteTests;
using static DeltaMapper.UnitTests.TestMappers;

namespace DeltaMapper.UnitTests;

/// <summary>ProjectTo keeps the substitute for a flattened member: its path has no null guard in a query.</summary>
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

    public static TheoryData<Outer> OuterRows() => new()
    {
        new Outer { Inner = new Inner { Total = 7 } },
        new Outer { Inner = new Inner() },
        new Outer(),
    };

    [Theory]
    [MemberData(nameof(OuterRows))]
    public void A_flattened_member_gives_the_substitute_on_every_row_and_never_fails_on_a_null_intermediate(Outer source)
        => Project<IntDest>(source).InnerTotal.Should().Be(-1);

    [Theory]
    [MemberData(nameof(OuterRows))]
    public void A_flattened_member_whose_substitute_is_null_gives_the_default_on_every_row(Outer source)
    {
        var config = ConfigurationFor(p => p.Add<Outer, IntDest>().ForMember(d => d.InnerTotal, o => o.NullSubstitute(null!)));

        new[] { source }.AsQueryable().Select(config.GetProjection<Outer, IntDest>()).Single().InnerTotal.Should().Be(0);
    }

    [Theory]
    [MemberData(nameof(OuterRows))]
    public void A_flattened_nullable_int_into_a_long_member_with_a_long_substitute_builds(Outer source)
        => Project<LongDest>(source).InnerTotal.Should().Be(0L);
}
