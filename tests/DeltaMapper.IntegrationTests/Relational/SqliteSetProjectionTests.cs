using DeltaMapper.EFCore;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace DeltaMapper.IntegrationTests.Relational;

/// <summary>A set member projects as its list does: the query loads the items, then the set collects them.</summary>
public class SqliteSetProjectionTests : IDisposable
{
    private readonly SqliteContext _db = SqliteContext.CreateSeeded();

    public void Dispose() => _db.Dispose();

    public record HashSetRec(int Id, HashSet<ItemRec> Items);

    public class ISetDto
    {
        public int Id { get; set; }
        public ISet<ItemRec> Items { get; set; } = new HashSet<ItemRec>();
    }

    public class ReadOnlySetDto
    {
        public int Id { get; set; }
        public IReadOnlySet<ItemRec> Items { get; set; } = new HashSet<ItemRec>();
    }

    public class SkuLengthsDto
    {
        public int Id { get; set; }
        public HashSet<int> Items { get; set; } = [];
    }

    public class OtherSkusDto
    {
        public int Id { get; set; }
        public HashSet<string> Items { get; set; } = [];
    }

    public record SkuSetRec(int Id, HashSet<string> Items);

    private sealed class SetProfile : Profile
    {
        public SetProfile()
        {
            CreateMap<RItem, ItemRec>();
            CreateMap<ROrder, HashSetRec>();
            CreateMap<ROrder, ISetDto>();
            CreateMap<ROrder, ReadOnlySetDto>();
            CreateMap<ROrder, OtherSkusDto>().ForMember(
                d => d.Items, o => o.MapFrom(s => s.Items.Where(i => i.Sku != "a").Select(i => i.Sku)));
            CreateMap<ROrder, SkuSetRec>().ForMember(d => d.Items, o => o.MapFrom(s => s.Items.Select(i => i.Sku)));
            CreateMap<ROrder, SkuLengthsDto>().ForMember(d => d.Items, o => o.MapFrom(s => s.Items.Select(i => i.Sku.Length)));
        }
    }

    private static readonly MapperConfiguration Config = MapperConfiguration.Create(cfg => cfg.AddProfile<SetProfile>());

    [Fact]
    public void SQLite_loads_the_items_of_each_row_into_a_hash_set_and_an_empty_set_for_none()
    {
        var rows = _db.Orders.ProjectTo<ROrder, HashSetRec>(Config).OrderBy(d => d.Id).ToList();

        rows[0].Items.Select(i => i.Sku).Should().BeEquivalentTo("a", "b");
        rows[1].Items.Should().BeEmpty();
    }

    [Fact]
    public void SQLite_builds_a_hash_set_for_an_ISet_and_an_IReadOnlySet_member()
    {
        var sets = _db.Orders.ProjectTo<ROrder, ISetDto>(Config).OrderBy(d => d.Id).ToList();
        var readOnlySets = _db.Orders.ProjectTo<ROrder, ReadOnlySetDto>(Config).OrderBy(d => d.Id).ToList();

        sets[0].Items.Should().BeOfType<HashSet<ItemRec>>().Which.Select(i => i.Sku).Should().BeEquivalentTo("a", "b");
        readOnlySets[0].Items.Should().BeOfType<HashSet<ItemRec>>().Which.Select(i => i.Sku).Should().BeEquivalentTo("a", "b");
    }

    [Fact]
    public void SQLite_collapses_equal_items_of_a_set_built_from_a_resolver()
    {
        var rows = _db.Orders.ProjectTo<ROrder, SkuLengthsDto>(Config).OrderBy(d => d.Id).ToList();

        rows[0].Items.Should().Equal(1);
        rows[1].Items.Should().BeEmpty();
    }

    [Fact]
    public void SQLite_loads_a_set_of_strings_from_a_filtered_resolver()
    {
        var rows = _db.Orders.ProjectTo<ROrder, OtherSkusDto>(Config).OrderBy(d => d.Id).ToList();

        rows[0].Items.Should().Equal("b");
        rows[1].Items.Should().BeEmpty();
    }

    [Fact]
    public void SQLite_passes_a_set_of_strings_to_a_constructor()
    {
        var rows = _db.Orders.ProjectTo<ROrder, SkuSetRec>(Config).OrderBy(d => d.Id).ToList();

        rows[0].Items.Should().BeEquivalentTo("a", "b");
        rows[1].Items.Should().BeEmpty();
    }
}
