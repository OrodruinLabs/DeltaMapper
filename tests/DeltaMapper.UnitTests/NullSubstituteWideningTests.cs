using System.Linq.Expressions;
using FluentAssertions;
using Xunit;

namespace DeltaMapper.UnitTests;

/// <summary>A NullSubstitute on a member whose source widens to it gives the value in the member's type.</summary>
public class NullSubstituteWideningTests
{
    public enum Destination { Settable, ConstructorParameter, InitOnly, Nullable }

    private class Source { public int? Total { get; set; } }
    private class PlainSource { public int Total { get; set; } }
    public class Inner { public int? Total { get; set; } }
    public class Outer { public Inner? Inner { get; set; } }
    private class Empty { }
    private class SettableDest { public long Total { get; set; } }
    private class InitOnlyDest { public long Total { get; init; } }
    private class NullableDest { public long? Total { get; set; } }
    private record PositionalDest(long Total);

    private class Reading<T> where T : struct { public T? Value { get; set; } }
    private class Outcome<T> { public T? Value { get; set; } }

    private static IMapper MapperWith<TSrc, TDst, TMember>(Expression<Func<TDst, TMember>> member, object substitute)
        where TSrc : class where TDst : class
        => MapperConfiguration.Create(cfg => cfg.AddProfile(new SubstituteProfile<TSrc, TDst, TMember>(member, substitute)))
            .CreateMapper();

    /// <summary>The one-member NullSubstitute profile, shared with the ProjectTo tests.</summary>
    internal class SubstituteProfile<TSrc, TDst, TMember> : Profile where TSrc : class where TDst : class
    {
        public SubstituteProfile(Expression<Func<TDst, TMember>> member, object substitute)
            => CreateMap<TSrc, TDst>().ForMember(member, o => o.NullSubstitute(substitute));
    }

    private static long? MapTotal(Destination destination, int? total, object substitute)
    {
        var source = new Source { Total = total };
        return destination switch
        {
            Destination.Settable => MapperWith<Source, SettableDest, long>(d => d.Total, substitute)
                .Map<Source, SettableDest>(source).Total,
            Destination.ConstructorParameter => MapperWith<Source, PositionalDest, long>(d => d.Total, substitute)
                .Map<Source, PositionalDest>(source).Total,
            Destination.InitOnly => MapperWith<Source, InitOnlyDest, long>(d => d.Total, substitute)
                .Map<Source, InitOnlyDest>(source).Total,
            _ => MapperWith<Source, NullableDest, long?>(d => d.Total, substitute)
                .Map<Source, NullableDest>(source).Total,
        };
    }

    /// <summary>Every assignment path shares one resolver; the constructor and init-only rows pin that.</summary>
    public static TheoryData<Destination, int?, object, long> TotalRows()
    {
        var rows = new TheoryData<Destination, int?, object, long>();
        foreach (var destination in Enum.GetValues<Destination>())
        {
            rows.Add(destination, null, -1, -1L);
            rows.Add(destination, null, -1L, -1L);
            rows.Add(destination, 7, -1, 7L);
        }
        return rows;
    }

    [Theory]
    [MemberData(nameof(TotalRows))]
    public void A_nullable_int_into_a_long_gives_its_value_or_the_substitute_in_the_long_type(
        Destination destination, int? total, object substitute, long expected)
        => MapTotal(destination, total, substitute).Should().Be(expected);

    public static TheoryData<Func<object?>, object> PairRows() => new()
    {
        { () => MapReading<int, double>(null, -1), -1.0 },
        { () => MapReading<int, double>(7, -1), 7.0 },
        { () => MapReading<int, decimal>(null, -1), -1m },
        { () => MapReading<short, long>(null, (short)-1), -1L },
        { () => MapReading<float, double>(null, -1f), -1.0 },
        { () => MapReading<long, long>(null, -1), -1L },
    };

    [Theory]
    [MemberData(nameof(PairRows))]
    public void A_nullable_source_gives_its_value_or_the_substitute_in_the_destination_type_for_other_pairs(
        Func<object?> map, object expected)
        => map().Should().Be(expected);

    private static object? MapReading<TSrc, TDst>(TSrc? value, object substitute) where TSrc : struct
        => MapperWith<Reading<TSrc>, Outcome<TDst>, TDst?>(d => d.Value, substitute)
            .Map<Reading<TSrc>, Outcome<TDst>>(new Reading<TSrc> { Value = value }).Value;

    [Fact]
    public void A_non_nullable_int_source_gives_its_value_in_the_long_type()
    {
        var mapper = MapperWith<PlainSource, SettableDest, long>(d => d.Total, -1);

        mapper.Map<PlainSource, SettableDest>(new PlainSource { Total = 7 }).Total.Should().Be(7L);
    }

    private class IncludedProfile : Profile
    {
        public IncludedProfile()
            => CreateMap<Outer, SettableDest>().IncludeMembers(s => s.Inner).ForMember(d => d.Total, o => o.NullSubstitute(-1));
    }

    public static TheoryData<Outer, long> IncludedRows() => new()
    {
        { new Outer(), -1L },
        { new Outer { Inner = new Inner() }, -1L },
        { new Outer { Inner = new Inner { Total = 7 } }, 7L },
    };

    [Theory]
    [MemberData(nameof(IncludedRows))]
    public void A_source_read_through_an_included_member_gives_its_value_or_the_substitute_in_the_long_type(
        Outer source, long expected)
    {
        var mapper = MapperConfiguration.Create(cfg => cfg.AddProfile<IncludedProfile>()).CreateMapper();

        mapper.Map<Outer, SettableDest>(source).Total.Should().Be(expected);
    }

    [Fact]
    public void A_member_with_no_source_gives_the_substitute_in_the_long_type()
    {
        var mapper = MapperWith<Empty, SettableDest, long>(d => d.Total, -1);

        mapper.Map<Empty, SettableDest>(new Empty()).Total.Should().Be(-1L);
    }
}
