using FluentAssertions;
using Xunit;
using static DeltaMapper.UnitTests.TestMappers;

namespace DeltaMapper.UnitTests;

/// <summary>A null struct on a flattened path gives in ProjectTo what it gives in Map, with no option on.</summary>
public class NullStructPathProjectionTests
{
    public struct Reading { public int Score { get; set; } }

    public class Meter { public Reading? Last { get; set; } }

    private class NullableRow { public int? LastScore { get; set; } }

    private class PlainRow { public int LastScore { get; set; } }

    private record DefaultedRow(int LastScore = 9);

    private static readonly MapperConfiguration Config = ConfigurationFor(p =>
    {
        p.Add<Meter, NullableRow>();
        p.Add<Meter, PlainRow>();
        p.Add<Meter, DefaultedRow>();
    });

    private static void MapAndProjectToGive<TRow>(Func<TRow, int?> read, int? whenRead, int? whenNull)
    {
        Meter[] meters = [new() { Last = new Reading { Score = 3 } }, new()];

        meters.Select(meter => read(Config.CreateMapper().Map<Meter, TRow>(meter))).Should().Equal(whenRead, whenNull);
        meters.AsQueryable().Select(Config.GetProjection<Meter, TRow>()).AsEnumerable().Select(read).Should().Equal(whenRead, whenNull);
    }

    [Fact]
    public void A_nullable_member_gets_null_for_a_null_struct()
        => MapAndProjectToGive<NullableRow>(row => row.LastScore, whenRead: 3, whenNull: null);

    [Fact]
    public void A_non_nullable_member_still_gets_zero()
        => MapAndProjectToGive<PlainRow>(row => row.LastScore, whenRead: 3, whenNull: 0);

    [Fact]
    public void A_record_parameter_gets_its_declared_default()
        => MapAndProjectToGive<DefaultedRow>(row => row.LastScore, whenRead: 3, whenNull: 9);
}
