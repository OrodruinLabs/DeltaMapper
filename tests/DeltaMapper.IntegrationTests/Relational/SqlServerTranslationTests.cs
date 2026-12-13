using DeltaMapper.EFCore;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace DeltaMapper.IntegrationTests.Relational;

/// <summary>
/// Every projection shape translates on the SQL Server provider. Assertions read the SQL from
/// ToQueryString(); no database server is contacted.
/// </summary>
public class SqlServerTranslationTests : IDisposable
{
    private readonly SqlServerShapeContext _db = new();
    private static MapperConfiguration Config => RelationalConfig.Instance;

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
    public void RecordWithExtraInitProperty_ComposesOnInitMembers_NotOnCtorMembers()
    {
        // Documents an EF Core limit (EF Core 10): after a constructor plus a member-init block, operators on
        // the init-property members translate, operators on constructor-parameter members do not.
        // If EF starts translating the second, update docs/efcore-integration.md.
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
    public void NullableToValue_IsCoalesce()
    {
        var sql = _db.Orders.ProjectTo<ROrder, RankRec>(Config).ToQueryString();

        sql.Should().Contain("COALESCE");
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
}
