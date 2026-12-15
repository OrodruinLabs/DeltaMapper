using DeltaMapper.EFCore;
using FluentAssertions;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace DeltaMapper.IntegrationTests.Relational;

/// <summary>A NullSubstitute works through a complex type, which EF Core 8 and 9 cannot compare to null.</summary>
public class SqliteComplexTypeSubstituteTests : IDisposable
{
    public class Place
    {
        public string? Name { get; set; }
        public int Floor { get; set; }
    }

    public class Site
    {
        public string? City { get; set; }
        public Place Place { get; set; } = new();
    }

    public struct Size
    {
        public int Width { get; set; }
    }

    public class Owner
    {
        public int Id { get; set; }
        public Site Home { get; set; } = new();
    }

    public class Parcel
    {
        public int Id { get; set; }
        public Site Site { get; set; } = new();
        public Size Size { get; set; }
        public Owner? Owner { get; set; }
    }

    public class ParcelDto
    {
        public int Id { get; set; }
        public string SiteCity { get; set; } = "";
        public string SitePlaceName { get; set; } = "";
        public int SitePlaceFloor { get; set; }
        public int SizeWidth { get; set; }
        public int OwnerHomePlaceFloor { get; set; }
    }

    private sealed class ParcelContext(SqliteConnection connection)
        : DbContext(new DbContextOptionsBuilder().UseSqlite(connection).Options)
    {
        public DbSet<Parcel> Parcels => Set<Parcel>();

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Owner>().ComplexProperty(
                owner => owner.Home, home => home.IsRequired().ComplexProperty(site => site.Place).IsRequired());
            modelBuilder.Entity<Parcel>(parcel =>
            {
                parcel.ComplexProperty(p => p.Site, site => site.IsRequired().ComplexProperty(s => s.Place).IsRequired());
                parcel.ComplexProperty(p => p.Size);
            });
        }
    }

    private sealed class ParcelProfile : Profile
    {
        public ParcelProfile()
            => CreateMap<Parcel, ParcelDto>()
                .ForMember(d => d.SiteCity, o => o.NullSubstitute("n/a"))
                .ForMember(d => d.SitePlaceName, o => o.NullSubstitute("n/a"))
                .ForMember(d => d.SitePlaceFloor, o => o.NullSubstitute(-1))
                .ForMember(d => d.SizeWidth, o => o.NullSubstitute(-1))
                .ForMember(d => d.OwnerHomePlaceFloor, o => o.NullSubstitute(-1));
    }

    private static readonly MapperConfiguration Config = MapperConfiguration.Create(cfg => cfg.AddProfile<ParcelProfile>());

    private readonly SqliteConnection _connection = new("DataSource=:memory:");
    private readonly ParcelContext _db;

    public SqliteComplexTypeSubstituteTests()
    {
        _connection.Open();
        _db = new ParcelContext(_connection);
        _db.Database.EnsureCreated();
        _db.Parcels.AddRange(
            new Parcel
            {
                Id = 1,
                Site = new Site { City = "Rome", Place = new Place { Name = "Dock", Floor = 2 } },
                Size = new Size { Width = 7 },
                Owner = new Owner { Id = 1, Home = new Site { Place = new Place { Floor = 3 } } },
            },
            new Parcel { Id = 2 });
        _db.SaveChanges();
        _db.ChangeTracker.Clear();
    }

    public void Dispose()
    {
        _db.Dispose();
        _connection.Dispose();
    }

    [Fact]
    public void SQLite_gives_the_value_behind_a_complex_type_or_the_substitute_as_Map_does()
    {
        var mapper = Config.CreateMapper();
        var loaded = _db.Parcels.Include(p => p.Owner).AsNoTracking().OrderBy(p => p.Id).ToList();

        var queried = _db.Parcels.ProjectTo<Parcel, ParcelDto>(Config).OrderBy(d => d.Id).ToList();

        queried.Select(d => (d.SiteCity, d.SitePlaceName, d.SitePlaceFloor, d.SizeWidth, d.OwnerHomePlaceFloor))
            .Should().Equal(("Rome", "Dock", 2, 7, 3), ("n/a", "n/a", 0, 0, -1));
        queried.Should().BeEquivalentTo(loaded.Select(mapper.Map<ParcelDto>), options => options.WithStrictOrdering());
    }

    [Fact]
    public void SQLite_filters_on_a_member_substituted_behind_a_complex_type()
        => _db.Parcels.ProjectTo<Parcel, ParcelDto>(Config)
            .Where(d => d.SitePlaceName == "n/a" && d.OwnerHomePlaceFloor == -1)
            .Select(d => d.Id).Should().Equal(2);
}
