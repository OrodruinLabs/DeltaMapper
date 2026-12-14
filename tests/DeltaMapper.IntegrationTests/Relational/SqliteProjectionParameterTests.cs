using DeltaMapper.EFCore;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace DeltaMapper.IntegrationTests.Relational;

/// <summary>A projection parameter reaches SQLite as a query parameter, so one SQL text serves every value.</summary>
public class SqliteProjectionParameterTests : IDisposable
{
    public record OverdueRec(int Id, bool IsOverdue);

    private sealed class OverdueProfile : Profile
    {
        public OverdueProfile()
            => CreateMap<ROrder, OverdueRec>()
                .ForMember(d => d.IsOverdue, o => o.MapFrom(s => s.Created < ProjectionParameter.Of<DateTime>("now")));
    }

    private static readonly MapperConfiguration Config = MapperConfiguration.Create(cfg => cfg.AddProfile<OverdueProfile>());
    private static readonly DateTime FirstDay = new(2026, 1, 1);

    private readonly SqliteContext _db = SqliteContext.CreateSeeded();

    public void Dispose() => _db.Dispose();

    private static Dictionary<string, object?> Now(DateTime value) => new() { ["now"] = value };

    [Fact]
    public void ProjectTo_RunsAsSqlWithTheSuppliedValue_EachCall()
    {
        var overdueAtNoon = _db.Orders.ProjectTo<ROrder, OverdueRec>(Config, Now(FirstDay.AddHours(12))).OrderBy(d => d.Id).ToList();
        var overdueNextWeek = _db.Orders.ProjectTo<ROrder, OverdueRec>(Config, Now(FirstDay.AddDays(7))).OrderBy(d => d.Id).ToList();

        overdueAtNoon.Select(d => d.IsOverdue).Should().Equal(true, false);
        overdueNextWeek.Select(d => d.IsOverdue).Should().Equal(true, true);
    }

    [Fact]
    public void Sql_CarriesAParameter_NotTheValue()
    {
        var early = _db.Orders.ProjectTo<ROrder, OverdueRec>(Config, Now(new DateTime(2031, 3, 4))).ToQueryString();
        var late = _db.Orders.ProjectTo<ROrder, OverdueRec>(Config, Now(new DateTime(2032, 5, 6))).ToQueryString();

        early.Should().Contain(".param set").And.Contain("2031-03-04");
        SqlBody(early).Should().Contain("< @").And.NotContain("2031");
        SqlBody(early).Should().Be(SqlBody(late));
    }

    [Fact]
    public void InferredElementType_BindsTheParameterToo()
    {
        var overdue = _db.Orders.AsQueryable().ProjectTo<OverdueRec>(Config, Now(FirstDay.AddHours(12))).OrderBy(d => d.Id).ToList();

        overdue.Select(d => d.IsOverdue).Should().Equal(true, false);
    }

    /// <summary>The query text after the parameter declarations that ToQueryString puts first.</summary>
    private static string SqlBody(string queryString)
        => string.Join('\n', queryString.Split('\n').Where(line => !line.StartsWith("-- ", StringComparison.Ordinal)
                                                                     && !line.StartsWith(".param", StringComparison.Ordinal)));
}
