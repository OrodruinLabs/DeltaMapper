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

public static class RelationalConfig
{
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
}

/// <summary>SQL Server provider, used only to read the SQL a query translates to (no server is contacted).</summary>
public sealed class SqlServerShapeContext() : RelationalContext(
    new DbContextOptionsBuilder<SqlServerShapeContext>()
        .UseSqlServer("Server=localhost;Database=DeltaMapperShapes;Trusted_Connection=True")
        .Options);

/// <summary>SQLite in memory: executes real SQL. One open connection per context instance.</summary>
public sealed class SqliteContext : RelationalContext
{
    private SqliteContext(SqliteConnection connection) : base(
        new DbContextOptionsBuilder<SqliteContext>().UseSqlite(connection).Options)
        => Connection = connection;

    public SqliteConnection Connection { get; }

    /// <summary>Order 1: customer, items, note, Kind X, shipped, grade A; order 2: Kind Y, grade B.</summary>
    public static SqliteContext CreateSeeded()
    {
        var connection = new SqliteConnection("DataSource=:memory:");
        connection.Open();
        var db = new SqliteContext(connection);
        db.Database.EnsureCreated();
        db.Orders.AddRange(
            new ROrder
            {
                Id = 1, Note = "first", Kind = EA.X, KindN = null, Rank = null, Shipped = true, ShippedN = null, Grade = 'A', GradeN = null, RankS = null, Created = new DateTime(2026, 1, 1),
                Customer = new RCustomer { Id = 1, Name = "Ann", Age = 40, Score = 9 },
                Items = [new RItem { Id = 1, Sku = "a" }, new RItem { Id = 2, Sku = "b" }],
            },
            new ROrder
            {
                Id = 2, Note = null, Kind = EA.Y, KindN = EA.Y, Rank = 5, Shipped = false, ShippedN = true, Grade = 'B', GradeN = 'A', RankS = 7, Created = new DateTime(2026, 1, 2),
                Customer = null,
            });
        db.SaveChanges();
        db.ChangeTracker.Clear();
        return db;
    }

    public override void Dispose()
    {
        base.Dispose();
        Connection.Dispose();
    }
}
