using DeltaMapper.EFCore;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace DeltaMapper.IntegrationTests.Relational;

/// <summary>The parts of an unflattened object in a query: enums convert, text into a number is refused.</summary>
public class UnflattenedPartQueryTests : IDisposable
{
    private readonly SqliteContext _db = SqliteContext.CreateSeeded();

    public void Dispose() => _db.Dispose();

    public class TagFlat
    {
        public int Id { get; set; }
        public EA TagKind { get; set; }
        public EA? TagKindN { get; set; }
        public EA TagGrade { get; set; }
    }

    public class TagRow
    {
        public string? Kind { get; set; }
        public string? KindN { get; set; }
        public EB Grade { get; set; }
    }

    public class TaggedRow
    {
        public int Id { get; set; }
        public TagRow? Tag { get; set; }
    }

    public class NoteFlat
    {
        public int Id { get; set; }
        public string? TagCount { get; set; }
    }

    public class NoteTag { public int Count { get; set; } }

    public class NotedRow
    {
        public int Id { get; set; }
        public NoteTag? Tag { get; set; }
    }

    private static readonly MapperConfiguration Config = MapperConfiguration.Create(cfg =>
    {
        cfg.ConvertSimpleTypes();
        cfg.AddProfile<UnflattenedPartProfile>();
    });

    private sealed class UnflattenedPartProfile : Profile
    {
        public UnflattenedPartProfile()
        {
            CreateMap<TagFlat, TaggedRow>();
            CreateMap<NoteFlat, NotedRow>();
        }
    }

    private IQueryable<TagFlat> Tags()
        => _db.Orders.Select(o => new TagFlat { Id = o.Id, TagKind = o.Kind, TagKindN = o.KindN, TagGrade = o.Kind });

    [Fact]
    public void SQLite_runs_enum_to_text_and_an_enum_pair_by_name_for_the_parts_as_Map_does()
    {
        var queried = Tags().ProjectTo<TagFlat, TaggedRow>(Config).OrderBy(r => r.Id).ToList();
        var mapper = Config.CreateMapper();
        var mapped = Tags().AsEnumerable().OrderBy(f => f.Id).Select(f => mapper.Map<TaggedRow>(f)).ToList();

        queried.Select(r => (r.Tag!.Kind, r.Tag.KindN, r.Tag.Grade)).Should().Equal(("X", null, EB.X), ("Y", "Y", EB.Y));
        queried.Should().BeEquivalentTo(mapped);
    }

    [Fact]
    public void SQLite_filters_on_the_text_of_a_part()
    {
        var ids = Tags().ProjectTo<TagFlat, TaggedRow>(Config).Where(r => r.Tag!.Kind == "Y").Select(r => r.Id).ToList();

        ids.Should().Equal(2);
    }

    [Fact]
    public void A_query_refuses_text_into_a_number_part_naming_the_part()
    {
        var act = () => _db.Orders.Select(o => new NoteFlat { Id = o.Id, TagCount = o.Note })
            .ProjectTo<NoteFlat, NotedRow>(Config).ToList();

        act.Should().Throw<DeltaMapperException>().WithMessage("*member 'Tag.Count'*");
    }
}
