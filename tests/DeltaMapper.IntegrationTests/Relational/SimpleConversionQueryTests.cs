using DeltaMapper.EFCore;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace DeltaMapper.IntegrationTests.Relational;

/// <summary>An enum column projected as its name: a CASE in SQL that SQLite runs and SQL Server translates.</summary>
public class SimpleConversionQueryTests : IDisposable
{
    private readonly SqliteContext _db = SqliteContext.CreateSeeded();

    public void Dispose() => _db.Dispose();

    public class KindText
    {
        public int Id { get; set; }
        public string? Kind { get; set; }
        public string? KindN { get; set; }
    }

    public class TierRow
    {
        public int Id { get; set; }
        public EB CustomerTier { get; set; }
    }

    public class TierText
    {
        public int Id { get; set; }
        public string? CustomerTier { get; set; }
    }

    public class RankInt
    {
        public int Id { get; set; }
        public int Value { get; set; }
    }

    public class RankLong
    {
        public int Id { get; set; }
        public long Value { get; set; }
    }

    private sealed class KindProfile : Profile
    {
        public KindProfile()
        {
            CreateMap<ROrder, KindText>();
            CreateMap<ROrder, TierRow>();
            CreateMap<ROrder, TierText>();
            CreateMap<ROrder, RankInt>().ForMember(d => d.Value, o => o.MapFrom(s => s.Rank));
            CreateMap<ROrder, RankLong>().ForMember(d => d.Value, o => o.MapFrom(s => s.Rank));
        }
    }

    private static readonly MapperConfiguration Config = MapperConfiguration.Create(cfg =>
    {
        cfg.ConvertSimpleTypes();
        cfg.AddProfile<KindProfile>();
    });

    [Fact]
    public void SQLite_runs_the_CASE_for_an_enum_and_a_nullable_enum()
    {
        var rows = _db.Orders.ProjectTo<ROrder, KindText>(Config).OrderBy(d => d.Id).ToList();

        rows.Select(r => (r.Kind, r.KindN)).Should().Equal(("X", (string?)null), ("Y", "Y"));
    }

    [Fact]
    public void SQLite_filters_on_the_projected_text()
    {
        var ids = _db.Orders.ProjectTo<ROrder, KindText>(Config).Where(d => d.Kind == "Y").Select(d => d.Id).ToList();

        ids.Should().Equal(2);
    }

    [Fact]
    public void SQL_Server_translates_the_enum_as_a_CASE_over_its_values()
    {
        using var server = new SqlServerShapeContext();

        var sql = server.Orders.ProjectTo<ROrder, KindText>(Config).ToQueryString();

        sql.Should().Contain("CASE").And.Contain("N'X'").And.Contain("N'Y'");
    }

    [Fact]
    public void SQLite_maps_a_flattened_enum_pair_by_name_as_Map_does()
    {
        var tier = _db.Orders.Where(o => o.Id == 1).ProjectTo<ROrder, TierRow>(Config).Single().CustomerTier;

        tier.Should().Be(EB.X, "EA.X is number 1 and EB.X is number 2");
    }

    [Fact]
    public void SQLite_throws_for_a_null_navigation_into_a_non_nullable_enum_as_it_did_before()
    {
        var act = () => _db.Orders.Where(o => o.Id == 2).ProjectTo<ROrder, TierRow>(Config).ToList();

        act.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void SQLite_gives_null_text_for_a_flattened_enum_below_a_null_navigation()
    {
        var rows = _db.Orders.ProjectTo<ROrder, TierText>(Config).OrderBy(d => d.Id).ToList();

        rows.Select(r => r.CustomerTier).Should().Equal("X", null);
    }

    private (List<TRow> Queried, List<TRow> Mapped) QueriedAndMapped<TRow>()
    {
        var queried = _db.Orders.ProjectTo<ROrder, TRow>(Config).ToList();
        var mapper = Config.CreateMapper();
        var mapped = _db.Orders.AsNoTracking().AsEnumerable().Select(order => mapper.Map<TRow>(order)).ToList();
        return (queried, mapped);
    }

    [Fact]
    public void SQLite_gives_0_for_a_null_MapFrom_into_an_int_as_Map_does()
    {
        var (queried, mapped) = QueriedAndMapped<RankInt>();

        queried.OrderBy(r => r.Id).Select(r => r.Value).Should().Equal(0, 5);
        queried.Should().BeEquivalentTo(mapped);
    }

    [Fact]
    public void SQLite_gives_0_for_a_null_MapFrom_into_a_long_as_Map_does()
    {
        var (queried, mapped) = QueriedAndMapped<RankLong>();

        queried.OrderBy(r => r.Id).Select(r => r.Value).Should().Equal(0L, 5L);
        queried.Should().BeEquivalentTo(mapped);
    }
}
