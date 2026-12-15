using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace DeltaMapper.IntegrationTests.Relational;

// ── Entities ──────────────────────────────────────────────────────────────────

public enum EA { X = 1, Y = 2 }
public enum EB { Y = 1, X = 2 }
public enum EOnlyX { X = 1 }

public class RCustomer
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public int Age { get; set; }
    public int? Score { get; set; }
    public EA Tier { get; set; }
}

public class RItem
{
    public int Id { get; set; }
    public int OrderId { get; set; }
    public string Sku { get; set; } = "";
}

public class ROrder
{
    public int Id { get; set; }
    public string? Note { get; set; }
    public EA Kind { get; set; }
    public EA? KindN { get; set; }
    public int? Rank { get; set; }
    public DateTime Created { get; set; }
    public bool Shipped { get; set; }
    public bool? ShippedN { get; set; }
    public char Grade { get; set; }
    public char? GradeN { get; set; }
    public short? RankS { get; set; }
    public int? CustomerId { get; set; }
    public RCustomer? Customer { get; set; }
    public List<RItem> Items { get; set; } = [];
}

/// <summary>The base of an inheritance hierarchy: one table (TPH) or one table per type (TPT).</summary>
public class RVehicle
{
    public int Id { get; set; }
    public string Plate { get; set; } = "";
}

public class RCar : RVehicle { public int Doors { get; set; } }
public class RTruck : RVehicle { public int PayloadKg { get; set; } }

/// <summary>Owns a collection of the vehicle hierarchy's base type.</summary>
public class RFleet
{
    public int Id { get; set; }
    public List<RVehicle> Vehicles { get; set; } = [];
}

/// <summary>An intermediate shape for two-stage projections (an earlier Select, then ProjectTo).</summary>
public class OrderWithFact
{
    public ROrder Order { get; set; } = null!;
    public string? Fact { get; set; }
}

// ── Destination shapes ────────────────────────────────────────────────────────

public record PosRec(int Id, string? Note);
public class OrderCls { public int Id { get; set; } public string? Note { get; set; } }
public record ExtraRec(int Id) { public string? Note { get; init; } }
public record CustomerRec(string Name);
public record NestedRec(int Id, CustomerRec? Customer);
public record ItemRec(string Sku);
public record ListRec(int Id, List<ItemRec> Items);
public record ArrayRec(int Id, ItemRec[] Items);
public record KindRec(int Id, EB Kind);
public record KindNRec(int Id, EB? KindN);
public record KindOnlyXRec(int Id, EOnlyX? Kind);
public record KindCodeRec(int Id, int Kind);
public record IdShortRec(short Id);
public record RankRec(int Id, int Rank);
public record RankLongRec(int Id, long Rank);
public record RankShortRec(int Id, short Rank);
public record FlatRec(int Id, string? CustomerName);
public record FlatAgeRec(int Id, int CustomerAge);
public record FlatScoreRec(int Id, int CustomerScore);
public class FlatScoreLongDto { public int Id { get; set; } public long CustomerScore { get; set; } }
public record FactRec(int OrderId, string? Fact);
public record IncRec(int Id, string? Name);
public record IncScoreLongRec(int Id, long Score);
public record RankKindRec(int Id, EA Rank);
public record CodedNullRec(int Id, int ShippedN, int GradeN, int RankS);

public class VehicleDto { public int Id { get; set; } public string Plate { get; set; } = ""; }
public class CarDto : VehicleDto { public int Doors { get; set; } }
public class TruckDto : VehicleDto { public int PayloadKg { get; set; } }
public class FleetDto { public int Id { get; set; } public List<VehicleDto> Vehicles { get; set; } = []; }

public class InitBoth
{
    public InitBoth() { }
    public InitBoth(int id, string? note) { Id = id; Note = note; }
    public int Id { get; init; }
    public string? Note { get; init; }
    public int Rank { get; init; }
}

public class RelationalProfile : Profile
{
    public RelationalProfile()
    {
        CreateMap<ROrder, PosRec>();
        CreateMap<ROrder, OrderCls>();
        CreateMap<ROrder, ExtraRec>();
        CreateMap<RCustomer, CustomerRec>();
        CreateMap<ROrder, NestedRec>();
        CreateMap<RItem, ItemRec>();
        CreateMap<ROrder, ListRec>();
        CreateMap<ROrder, ArrayRec>();
        CreateMap<ROrder, KindRec>();
        CreateMap<ROrder, KindNRec>();
        CreateMap<ROrder, KindOnlyXRec>();
        CreateMap<ROrder, KindCodeRec>();
        CreateMap<ROrder, IdShortRec>();
        CreateMap<ROrder, RankRec>();
        CreateMap<ROrder, RankLongRec>();
        CreateMap<ROrder, RankShortRec>();
        CreateMap<ROrder, FlatRec>();
        CreateMap<ROrder, FlatAgeRec>();
        CreateMap<ROrder, FlatScoreRec>();
        CreateMap<ROrder, FlatScoreLongDto>();
        CreateMap<OrderWithFact, FactRec>();
        CreateMap<ROrder, IncRec>().IncludeMembers(o => o.Customer).ForMember(d => d.Id, o => o.MapFrom(s => s.Id));
        CreateMap<ROrder, IncScoreLongRec>()
            .IncludeMembers(o => o.Customer)
            .ForMember(d => d.Id, o => o.MapFrom(s => s.Id));
        CreateMap<ROrder, RankKindRec>();
        CreateMap<ROrder, CodedNullRec>();
        CreateMap<ROrder, InitBoth>();
    }
}

public class VehicleProfile : Profile
{
    public VehicleProfile()
    {
        CreateMap<RVehicle, VehicleDto>().Include<RCar, CarDto>().Include<RTruck, TruckDto>();
        CreateMap<RCar, CarDto>();
        CreateMap<RTruck, TruckDto>();
        CreateMap<RFleet, FleetDto>();
    }
}

public static class RelationalConfig
{
    /// <summary>The vehicle hierarchy, each derived map linked to the base map.</summary>
    public static readonly MapperConfiguration Vehicles =
        MapperConfiguration.Create(cfg => cfg.AddProfile<VehicleProfile>());

    public static readonly MapperConfiguration Instance =
        MapperConfiguration.Create(cfg => cfg.AddProfile<RelationalProfile>());

    /// <summary>The same maps, with a type converter for the item collection of <see cref="ListRec"/>.</summary>
    public static readonly MapperConfiguration WithItemListConverter =
        MapperConfiguration.Create(cfg =>
        {
            cfg.AddProfile<RelationalProfile>();
            cfg.CreateTypeConverter<List<RItem>, List<ItemRec>>(items => items.ConvertAll(i => new ItemRec(i.Sku.ToUpperInvariant())));
        });
}

// ── Contexts ──────────────────────────────────────────────────────────────────

public abstract class RelationalContext(DbContextOptions options) : DbContext(options)
{
    public DbSet<ROrder> Orders => Set<ROrder>();
    public DbSet<RCustomer> Customers => Set<RCustomer>();
    public DbSet<RVehicle> Vehicles => Set<RVehicle>();
    public DbSet<RFleet> Fleets => Set<RFleet>();

    /// <summary>Declares the vehicle hierarchy, one table unless a context maps one per type.</summary>
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<RCar>();
        modelBuilder.Entity<RTruck>();
    }
}

/// <summary>SQL Server provider, used only to read the SQL a query translates to (no server is contacted).</summary>
public sealed class SqlServerShapeContext() : RelationalContext(
    new DbContextOptionsBuilder<SqlServerShapeContext>()
        .UseSqlServer("Server=localhost;Database=DeltaMapperShapes;Trusted_Connection=True")
        .Options);

/// <summary>SQLite in memory: executes real SQL. One open connection per context instance.</summary>
/// <remarks>Each context class has its own model, since EF caches a model per context type.</remarks>
public abstract class SqliteBackedContext(SqliteConnection connection) : RelationalContext(
    new DbContextOptionsBuilder().UseSqlite(connection).Options)
{
    public override void Dispose()
    {
        base.Dispose();
        connection.Dispose();
    }

    protected static TContext CreateEmpty<TContext>(Func<SqliteConnection, TContext> create)
        where TContext : SqliteBackedContext
    {
        var connection = new SqliteConnection("DataSource=:memory:");
        connection.Open();
        var db = create(connection);
        db.Database.EnsureCreated();
        return db;
    }

    /// <summary>A plain vehicle (1), a car (2) and a truck (3), all in fleet 1.</summary>
    protected static TContext SeedVehicles<TContext>(TContext db) where TContext : SqliteBackedContext
    {
        RVehicle[] vehicles =
        [
            new RVehicle { Id = 1, Plate = "V-1" },
            new RCar { Id = 2, Plate = "C-2", Doors = 4 },
            new RTruck { Id = 3, Plate = "T-3", PayloadKg = 900 },
        ];
        db.Vehicles.AddRange(vehicles);
        db.Fleets.Add(new RFleet { Id = 1, Vehicles = [.. vehicles] });
        return Saved(db);
    }

    protected static TContext Saved<TContext>(TContext db) where TContext : SqliteBackedContext
    {
        db.SaveChanges();
        db.ChangeTracker.Clear();
        return db;
    }
}

/// <summary>SQLite in memory with the orders and the vehicles, which share one table.</summary>
public sealed class SqliteContext(SqliteConnection connection) : SqliteBackedContext(connection)
{
    /// <summary>Order 1: customer, items, note, Kind X, shipped, grade A; order 2: Kind Y, grade B.</summary>
    public static SqliteContext CreateSeeded()
    {
        var db = CreateEmpty(c => new SqliteContext(c));
        db.Orders.AddRange(
            new ROrder
            {
                Id = 1, Note = "first", Kind = EA.X, KindN = null, Rank = null, Shipped = true, ShippedN = null, Grade = 'A', GradeN = null, RankS = null, Created = new DateTime(2026, 1, 1),
                Customer = new RCustomer { Id = 1, Name = "Ann", Age = 40, Score = 9, Tier = EA.X },
                Items = [new RItem { Id = 1, Sku = "a" }, new RItem { Id = 2, Sku = "b" }],
            },
            new ROrder
            {
                Id = 2, Note = null, Kind = EA.Y, KindN = EA.Y, Rank = 5, Shipped = false, ShippedN = true, Grade = 'B', GradeN = 'A', RankS = 7, Created = new DateTime(2026, 1, 2),
                Customer = null,
            });
        return Saved(db);
    }

    public static SqliteContext CreateSeededVehicles() => SeedVehicles(CreateEmpty(c => new SqliteContext(c)));
}

/// <summary>SQLite in memory with the vehicles in one table per type.</summary>
public sealed class SqliteTptContext(SqliteConnection connection) : SqliteBackedContext(connection)
{
    public static SqliteTptContext CreateSeededVehicles() => SeedVehicles(CreateEmpty(c => new SqliteTptContext(c)));

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.Entity<RVehicle>().ToTable("Vehicles");
        modelBuilder.Entity<RCar>().ToTable("Cars");
        modelBuilder.Entity<RTruck>().ToTable("Trucks");
    }
}
