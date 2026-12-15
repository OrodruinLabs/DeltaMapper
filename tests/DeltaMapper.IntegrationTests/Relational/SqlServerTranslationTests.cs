using System.Text.RegularExpressions;
using DeltaMapper.EFCore;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace DeltaMapper.IntegrationTests.Relational;

/// <summary>Every projection shape translates on the SQL Server provider; no server is contacted.</summary>
public class SqlServerTranslationTests : IDisposable
{
    private readonly SqlServerShapeContext _db = new();
    private static MapperConfiguration Config => RelationalConfig.Instance;

    // EF Core 11's SQL Server provider spells the null default ISNULL; EF Core 8 to 10 spell it COALESCE.
    private const string RankDefaultedToZero = @"(COALESCE|ISNULL)\(\[o\]\.\[Rank\], 0\)";

    public void Dispose() => _db.Dispose();

    [Fact]
    public void PositionalRecord_SelectsOnlyMappedColumns()
    {
        var sql = _db.Orders.ProjectTo<ROrder, PosRec>(Config).ToQueryString();

        sql.Should().Contain("[o].[Id]").And.Contain("[o].[Note]").And.NotContain("[o].[Created]");
    }

    [Fact]
    public void PositionalRecord_ComposesWithWhereAndOrderBy()
    {
        var sql = _db.Orders.ProjectTo<ROrder, PosRec>(Config)
            .Where(d => d.Note == "x").OrderBy(d => d.Id).ToQueryString();

        sql.Should().Contain("WHERE").And.Contain("ORDER BY");
    }

    [Fact]
    public void SettableClass_ComposesWithWhereAndOrderBy()
    {
        var sql = _db.Orders.ProjectTo<ROrder, OrderCls>(Config)
            .Where(d => d.Note == "x").OrderBy(d => d.Id).ToQueryString();

        sql.Should().Contain("WHERE").And.Contain("ORDER BY");
    }

    [Fact]
    public void SettableClass_ComposesWithSkipAndTake_AsOffsetFetch()
    {
        var sql = _db.Orders.ProjectTo<ROrder, OrderCls>(Config)
            .OrderBy(d => d.Id).Skip(1).Take(2).ToQueryString();

        var paging = Regex.Match(sql, @"OFFSET (?<offset>@\w+) ROWS FETCH NEXT (?<fetch>@\w+) ROWS ONLY");
        paging.Success.Should().BeTrue("Skip and Take compose as OFFSET/FETCH");
        sql.Should().Contain($"DECLARE {paging.Groups["offset"].Value} int = 1;", "Skip(1) is the offset")
            .And.Contain($"DECLARE {paging.Groups["fetch"].Value} int = 2;", "Take(2) is the fetch count");
    }

    [Fact]
    public void RecordWithExtraInitProperty_ComposesOnInitMembers_NotOnCtorMembers()
    {
        // EF Core 10 translates operators on init members, not constructor ones; if that changes, update the EF guide
        var onInitMember = _db.Orders.ProjectTo<ROrder, ExtraRec>(Config).Where(d => d.Note == "x").OrderBy(d => d.Note).ToQueryString();
        var onCtorMember = () => _db.Orders.ProjectTo<ROrder, ExtraRec>(Config).OrderBy(d => d.Id).ToQueryString();

        onInitMember.Should().Contain("WHERE").And.Contain("ORDER BY");
        onCtorMember.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void NestedRecord_NullGuard_TranslatesAndComposes()
    {
        var sql = _db.Orders.ProjectTo<ROrder, NestedRec>(Config)
            .Where(d => d.Customer!.Name == "x").ToQueryString();

        sql.Should().Contain("LEFT JOIN").And.Contain("WHERE");
    }

    [Fact]
    public void Collections_ListAndArray_InCtorArgument_Translate()
    {
        var list = _db.Orders.ProjectTo<ROrder, ListRec>(Config).ToQueryString();
        var array = _db.Orders.ProjectTo<ROrder, ArrayRec>(Config).ToQueryString();

        list.Should().Contain("[Sku]");
        array.Should().Contain("[Sku]");
    }

    [Fact]
    public void Enum_ByName_IsCaseExpression()
    {
        var sql = _db.Orders.ProjectTo<ROrder, KindRec>(Config).ToQueryString();

        sql.Should().Contain("CASE").And.Contain("WHEN [o].[Kind] = 1 THEN 2");
    }

    [Fact]
    public void Enum_Nullable_ChecksNull()
    {
        var sql = _db.Orders.ProjectTo<ROrder, KindNRec>(Config).ToQueryString();

        sql.Should().Contain("IS NULL");
    }

    [Fact]
    public void NullableToValue_IsNullHandledInSql()
    {
        var sql = _db.Orders.ProjectTo<ROrder, RankRec>(Config).ToQueryString();

        sql.Should().MatchRegex(RankDefaultedToZero);
    }

    [Fact]
    public void NullableBoolCharAndShort_IntoInt_AreNullChecked_WithNoNulCharLiteral()
    {
        var sql = _db.Orders.ProjectTo<ROrder, CodedNullRec>(Config).ToQueryString();

        sql.Should().NotContain("\0");
        foreach (var column in new[] { "ShippedN", "GradeN", "RankS" })
        {
            sql.Should().Contain(
                $"WHEN [o].[{column}] IS NOT NULL THEN CAST([o].[{column}] AS int)", "column {0} is null-checked", column);
        }
    }

    [Fact]
    public void IncludedMember_IsPlainColumnAccess()
    {
        // Id is the order's own; Name comes from the included Customer navigation.
        var sql = _db.Orders.ProjectTo<ROrder, IncRec>(Config).ToQueryString();

        sql.Should().Contain("SELECT [o].[Id], [c].[Name]").And.Contain("LEFT JOIN");
    }

    [Fact]
    public void TwoStageProjection_SelectsOnlyDtoColumns()
    {
        var sql = _db.Orders
            .Select(o => new OrderWithFact { Order = o, Fact = o.Customer!.Name })
            .ProjectTo<OrderWithFact, FactRec>(Config)
            .OrderBy(d => d.Fact)
            .ToQueryString();

        sql.Should().Contain("[o].[Id]").And.NotContain("[o].[Created]").And.Contain("ORDER BY");
    }

    [Fact]
    public void EnumToInt_IsAPlainColumn()
    {
        var sql = _db.Orders.ProjectTo<ROrder, KindCodeRec>(Config).ToQueryString();

        sql.Should().Contain("[o].[Kind]").And.NotContain("CASE");
    }

    [Fact]
    public void NarrowingNumericPair_IsACast()
    {
        var sql = _db.Orders.ProjectTo<ROrder, IdShortRec>(Config).ToQueryString();

        sql.Should().Contain("CAST([o].[Id] AS smallint)");
    }

    [Fact]
    public void EnumWithAMissingName_IsCaseExpressionWithNullForTheMissingValue()
    {
        var sql = _db.Orders.ProjectTo<ROrder, KindOnlyXRec>(Config).ToQueryString();

        sql.Should().Contain("CASE").And.Contain("WHEN [o].[Kind] = 1 THEN 1");
    }

    [Fact]
    public void CollectionWithATypeConverter_ProjectsAsASubquery()
    {
        var sql = _db.Orders.ProjectTo<ROrder, ListRec>(RelationalConfig.WithItemListConverter).ToQueryString();

        sql.Should().Contain("[Sku]").And.Contain("LEFT JOIN");
    }

    [Fact]
    public void Tph_ProjectTo_TranslatesTypeChecks()
    {
        var sql = _db.Vehicles.ProjectTo<RVehicle, VehicleDto>(RelationalConfig.Vehicles).ToQueryString();

        sql.Should().Contain("CASE").And.Contain("[v].[Discriminator]").And.Contain("[v].[Doors]").And.Contain("[v].[PayloadKg]");
    }

    [Fact]
    public void Tph_WhereOnDtoAfterProjectTo_IsNotTranslated()
    {
        // EF Core does not bind a member through a type-test conditional; if that changes, update the EF guide
        var act = () => _db.Vehicles.ProjectTo<RVehicle, VehicleDto>(RelationalConfig.Vehicles).Where(d => d.Plate == "C-2").ToQueryString();

        act.Should().Throw<InvalidOperationException>().WithMessage("*could not be translated*");
    }

    [Fact]
    public void Tph_OrderByOnDtoAfterProjectTo_IsNotTranslated()
    {
        var act = () => _db.Vehicles.ProjectTo<RVehicle, VehicleDto>(RelationalConfig.Vehicles).OrderBy(d => d.Plate).ToQueryString();

        act.Should().Throw<InvalidOperationException>().WithMessage("*could not be translated*");
    }
}
