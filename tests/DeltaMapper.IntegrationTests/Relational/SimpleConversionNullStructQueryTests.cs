#if NET10_0_OR_GREATER
using DeltaMapper.EFCore;
using FluentAssertions;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace DeltaMapper.IntegrationTests.Relational;

/// <summary>A null nullable struct on a flattened path gives what Map gives; EF Core 10 maps one first.</summary>
public class SimpleConversionNullStructQueryTests : IDisposable
{
    public enum Level { X, Y }

    public struct Reading
    {
        public Level Tier { get; set; }
        public int Count { get; set; }
    }

    public class Meter
    {
        public int Id { get; set; }
        public Reading? Last { get; set; }
    }

    public class MeterText
    {
        public int Id { get; set; }
        public string? LastTier { get; set; }
    }

    public class MeterKind
    {
        public int Id { get; set; }
        public EB LastTier { get; set; }
    }

    public class MeterCount
    {
        public int Id { get; set; }
        public long? LastCount { get; set; }
    }

    public class MeterPlainCount
    {
        public int Id { get; set; }
        public int? LastCount { get; set; }
    }

    private sealed class MeterContext(SqliteConnection connection)
        : DbContext(new DbContextOptionsBuilder().UseSqlite(connection).Options)
    {
        public DbSet<Meter> Meters => Set<Meter>();

        protected override void OnModelCreating(ModelBuilder modelBuilder)
            => modelBuilder.Entity<Meter>().ComplexProperty(meter => meter.Last);
    }

    private sealed class MeterProfile : Profile
    {
        public MeterProfile()
        {
            CreateMap<Meter, MeterText>();
            CreateMap<Meter, MeterKind>();
            CreateMap<Meter, MeterCount>();
            CreateMap<Meter, MeterPlainCount>();
        }
    }

    private static readonly MapperConfiguration Config = MapperConfiguration.Create(cfg =>
    {
        cfg.ConvertSimpleTypes();
        cfg.AddProfile<MeterProfile>();
    });

    private readonly SqliteConnection _connection = new("DataSource=:memory:");
    private readonly MeterContext _db;

    public SimpleConversionNullStructQueryTests()
    {
        _connection.Open();
        _db = new MeterContext(_connection);
        _db.Database.EnsureCreated();
        _db.Meters.AddRange(
            new Meter { Id = 1, Last = new Reading { Tier = Level.Y, Count = 3 } },
            new Meter { Id = 2, Last = null });
        _db.SaveChanges();
        _db.ChangeTracker.Clear();
    }

    public void Dispose()
    {
        _db.Dispose();
        _connection.Dispose();
    }

    private (List<TRow> Queried, List<TRow> Mapped) QueriedAndMapped<TRow>()
        where TRow : class
    {
        var queried = _db.Meters.ProjectTo<Meter, TRow>(Config).ToList();
        var mapper = Config.CreateMapper();
        var mapped = _db.Meters.AsNoTracking().AsEnumerable().Select(meter => mapper.Map<TRow>(meter)).ToList();
        return (queried, mapped);
    }

    [Fact]
    public void SQLite_gives_null_text_for_an_enum_in_a_null_struct_as_Map_does()
    {
        var (queried, mapped) = QueriedAndMapped<MeterText>();

        queried.OrderBy(row => row.Id).Select(row => row.LastTier).Should().Equal("Y", null);
        queried.Should().BeEquivalentTo(mapped);
    }

    [Fact]
    public void SQLite_gives_the_default_enum_for_an_enum_pair_in_a_null_struct_as_Map_does()
    {
        var (queried, mapped) = QueriedAndMapped<MeterKind>();

        queried.OrderBy(row => row.Id).Select(row => row.LastTier).Should().Equal(EB.Y, (EB)0);
        queried.Should().BeEquivalentTo(mapped);
    }

    [Fact]
    public void SQLite_gives_null_for_a_number_in_a_null_struct_as_Map_does()
    {
        var (queried, mapped) = QueriedAndMapped<MeterCount>();

        queried.OrderBy(row => row.Id).Select(row => row.LastCount).Should().Equal(3L, null);
        queried.Should().BeEquivalentTo(mapped);
    }

    [Fact]
    public void SQLite_gives_null_for_a_number_that_needs_no_conversion_in_a_null_struct_as_Map_does()
    {
        var (queried, mapped) = QueriedAndMapped<MeterPlainCount>();

        queried.OrderBy(row => row.Id).Select(row => row.LastCount).Should().Equal(3, null);
        queried.Should().BeEquivalentTo(mapped);
    }
}
#endif
