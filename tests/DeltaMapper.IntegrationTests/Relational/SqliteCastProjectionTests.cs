using DeltaMapper.EFCore;
using FluentAssertions;
using Xunit;

namespace DeltaMapper.IntegrationTests.Relational;

/// <summary>Pairs only a cast converts (operator, downcast, bool, char) projected on SQLite, as in 1.2.0.</summary>
public class SqliteCastProjectionTests : IDisposable
{
    private readonly SqliteContext _db = SqliteContext.CreateSeeded();

    public void Dispose() => _db.Dispose();

    public class NoteText
    {
        public string Text { get; init; } = "";
        public static explicit operator NoteText?(string? text) => text is null ? null : new NoteText { Text = text.ToUpperInvariant() };
    }

    public class NoteOrder { public int Id { get; set; } public NoteText? Note { get; set; } }

    public class PremiumCustomer : RCustomer;

    public class PremiumOrder { public int Id { get; set; } public PremiumCustomer? Customer { get; set; } }

    public class CodedOrder { public int Id { get; set; } public int Shipped { get; set; } public int Grade { get; set; } }

    private sealed class CastProfile : Profile
    {
        public CastProfile()
        {
            CreateMap<ROrder, NoteOrder>();
            CreateMap<ROrder, PremiumOrder>();
            CreateMap<ROrder, CodedOrder>();
        }
    }

    private static readonly MapperConfiguration Config = MapperConfiguration.Create(cfg => cfg.AddProfile<CastProfile>());

    [Fact]
    public void ExplicitOperator_ProjectsTheOperatorResultForEachRow()
    {
        var notes = _db.Orders.ProjectTo<ROrder, NoteOrder>(Config).OrderBy(d => d.Id).Select(d => d.Note).ToList();

        notes[0]!.Text.Should().Be("FIRST");
        notes[1].Should().BeNull();
    }

    [Fact]
    public void Downcast_OfAnEntityThatIsOnlyTheBase_ThrowsInvalidCastWhenEnumerated()
    {
        var act = () => _db.Orders.ProjectTo<ROrder, PremiumOrder>(Config).OrderBy(d => d.Id).ToList();

        act.Should().Throw<InvalidCastException>();
    }

    [Fact]
    public void BoolAndCharColumns_ProjectAsTheirNumericValues_AsIn120()
    {
        var coded = _db.Orders.ProjectTo<ROrder, CodedOrder>(Config).OrderBy(d => d.Id).ToList();

        coded.Select(c => (c.Shipped, c.Grade)).Should().Equal((1, 65), (0, 66));
    }

    [Fact]
    public void NullableBoolCharAndShortColumns_NullGivesZero_AndAValueIsCast()
    {
        var coded = _db.Orders.ProjectTo<ROrder, CodedNullRec>(RelationalConfig.Instance).OrderBy(d => d.Id).ToList();

        coded.Select(c => (c.ShippedN, c.GradeN, c.RankS)).Should().Equal((0, 0, 0), (1, 65, 7));
    }
}
