using System.Linq.Expressions;
using FluentAssertions;
using Xunit;
using static DeltaMapper.UnitTests.NullSubstituteWideningTests;

namespace DeltaMapper.UnitTests;

/// <summary>ProjectTo applies a NullSubstitute that is or widens to the member, and keeps one that does not.</summary>
public class NullSubstituteProjectionWideningTests
{
    public enum Destination { Settable, ConstructorParameter, Nullable }

    private class Source { public int? Total { get; set; } }
    private class LongSource { public long? Total { get; set; } }
    private class Empty { }
    private class SettableDest { public long Total { get; set; } }
    private class NullableDest { public long? Total { get; set; } }
    private class IntDest { public int Total { get; set; } }
    private class ShortDest { public short Total { get; set; } }
    private class ByteDest { public byte Total { get; set; } }
    private class DecimalDest { public decimal Total { get; set; } }
    private record PositionalDest(long Total);

    private static TDst Project<TSrc, TDst, TMember>(
        Expression<Func<TDst, TMember>> member, object substitute, TSrc source)
        where TSrc : class where TDst : class
    {
        var config = MapperConfiguration.Create(cfg => cfg.AddProfile(new SubstituteProfile<TSrc, TDst, TMember>(member, substitute)));
        return new[] { source }.AsQueryable().Select(config.GetProjection<TSrc, TDst>()).Single();
    }

    private static long? ProjectTotal(Destination destination, int? total, object substitute)
    {
        var source = new Source { Total = total };
        return destination switch
        {
            Destination.Settable => Project<Source, SettableDest, long>(d => d.Total, substitute, source).Total,
            Destination.ConstructorParameter => Project<Source, PositionalDest, long>(d => d.Total, substitute, source).Total,
            _ => Project<Source, NullableDest, long?>(d => d.Total, substitute, source).Total,
        };
    }

    public static TheoryData<Destination, int?, object, long> TotalRows()
    {
        var rows = new TheoryData<Destination, int?, object, long>();
        foreach (var destination in Enum.GetValues<Destination>())
        {
            rows.Add(destination, null, -1L, -1L);
            rows.Add(destination, null, -1, -1L);
            rows.Add(destination, 7, -1L, 7L);
            rows.Add(destination, 7, -1, 7L);
        }
        return rows;
    }

    [Theory]
    [MemberData(nameof(TotalRows))]
    public void A_nullable_int_into_a_long_gives_its_value_or_the_substitute_in_the_long_type(
        Destination destination, int? total, object substitute, long expected)
        => ProjectTotal(destination, total, substitute).Should().Be(expected);

    [Theory]
    [InlineData(-1)]
    [InlineData(-1L)]
    public void A_member_with_no_source_gives_the_substitute_in_the_long_type(object substitute)
        => Project<Empty, SettableDest, long>(d => d.Total, substitute, new Empty()).Total.Should().Be(-1L);

    [Theory]
    [InlineData(null, -1)]
    [InlineData(7, 7)]
    public void A_nullable_int_into_a_decimal_gives_its_value_or_the_substitute_in_the_decimal_type(int? total, int expected)
        => Project<Source, DecimalDest, decimal>(d => d.Total, -1, new Source { Total = total })
            .Total.Should().Be(expected);

    private class IncludedProfile : Profile
    {
        public IncludedProfile()
            => CreateMap<Outer, SettableDest>().IncludeMembers(s => s.Inner).ForMember(d => d.Total, o => o.NullSubstitute(-1));
    }

    public static TheoryData<Outer, long> IncludedRows() => new()
    {
        { new Outer { Inner = new Inner() }, -1L },
        { new Outer { Inner = new Inner { Total = 7 } }, 7L },
    };

    [Theory]
    [MemberData(nameof(IncludedRows))]
    public void A_source_read_through_an_included_member_gives_its_value_or_the_substitute_in_the_long_type(
        Outer source, long expected)
    {
        var config = MapperConfiguration.Create(cfg => cfg.AddProfile<IncludedProfile>());

        new[] { source }.AsQueryable().Select(config.GetProjection<Outer, SettableDest>()).Single()
            .Total.Should().Be(expected);
    }

    [Theory]
    [InlineData(null, 0)]
    [InlineData(7, 7)]
    public void A_nullable_int_into_a_short_still_gives_its_value_or_the_substitute(int? total, short expected)
        => Project<Source, ShortDest, short>(d => d.Total, 0, new Source { Total = total })
            .Total.Should().Be(expected);

    [Theory]
    [InlineData(null, 0)]
    [InlineData(7, 7)]
    public void A_nullable_int_into_a_byte_still_gives_its_value_or_the_substitute(int? total, byte expected)
        => Project<Source, ByteDest, byte>(d => d.Total, 0, new Source { Total = total })
            .Total.Should().Be(expected);

    [Theory]
    [InlineData(null, -1)]
    [InlineData(7L, 7)]
    public void A_nullable_long_into_an_int_still_gives_its_value_or_the_substitute(long? total, int expected)
        => Project<LongSource, IntDest, int>(d => d.Total, -1L, new LongSource { Total = total })
            .Total.Should().Be(expected);

    [Theory]
    [InlineData(null, -1)]
    [InlineData(7, 7)]
    public void A_nullable_int_into_an_int_still_gives_its_value_or_the_substitute(int? total, int expected)
        => Project<Source, IntDest, int>(d => d.Total, -1, new Source { Total = total })
            .Total.Should().Be(expected);
}
