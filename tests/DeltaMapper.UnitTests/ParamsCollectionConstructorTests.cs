using DeltaMapper.Configuration;
using FluentAssertions;
using Xunit;
using static DeltaMapper.UnitTests.TestMappers;

namespace DeltaMapper.UnitTests;

/// <summary>A params collection parameter no source feeds gets an empty collection; the rest is 1.3.1's.</summary>
public class ParamsCollectionConstructorTests
{
    private const int DeclaredSeed = 7;

    public class Source { public int Id { get; set; } }
    public class ValuesSource { public List<int>? Values { get; set; } = [1, 2]; }
    public class Extra { public List<int> Values { get; set; } = [3]; }
    public class Holder { public Extra? Extra { get; set; } }

    public class ListDestination(params List<int> values) { public List<int> Values { get; } = values; }
    public class EnumerableDestination(params IEnumerable<int> values) { public IEnumerable<int> Values { get; } = values; }
    public class ReadOnlyListDestination(params IReadOnlyList<int> values) { public IReadOnlyList<int> Values { get; } = values; }
    public class ListInterfaceDestination(params IList<int> values) { public IList<int> Values { get; } = values; }
    public class ArrayDestination(params int[] values) { public int[] Values { get; } = values; }

    public class SpanOnlyDestination(params ReadOnlySpan<int> values) { public int Count { get; } = values.Length; }

    public class SpanBesideNameDestination
    {
        public SpanBesideNameDestination(params ReadOnlySpan<int> values) => Constructor = "span";
        public SpanBesideNameDestination(string name) => Constructor = "name";
        public string Constructor { get; }
    }

    public class NamedSource { public string Name { get; set; } = "n"; }

    public class SeedBesideParamsListDestination
    {
        public SeedBesideParamsListDestination(int id, int seed = DeclaredSeed) => Constructor = "seed";
        public SeedBesideParamsListDestination(int id, int other = 1, params List<int> values) => Constructor = "params";
        public string Constructor { get; }
    }

    public class ArrayBesideCollectionDestination
    {
        public ArrayBesideCollectionDestination(params int[] values) => Constructor = "array";
        public ArrayBesideCollectionDestination(params IEnumerable<int> values) => Constructor = "collection";
        public string Constructor { get; }
    }

    public class OnlyParamsListsDestination
    {
        public OnlyParamsListsDestination(params List<int> values) => Constructor = "list";
        public OnlyParamsListsDestination(params IEnumerable<int> values) => Constructor = "enumerable";
        public string Constructor { get; }
    }

    public class SeededDestination(int id, int seed = DeclaredSeed)
    {
        public int Id { get; } = id;
        public int Seed { get; } = seed;
    }

    public class SeededSource { public int Id { get; set; } public int Seed { get; set; } }

    public struct ListStruct
    {
        public ListStruct(params List<int> values) => Count = values.Count;
        public int Count { get; init; }
    }

    [Fact]
    public void Map_a_params_list_no_source_feeds_gets_an_empty_list()
    {
        var mapper = MapperFor(p => p.Add<Source, ListDestination>());

        mapper.Map<Source, ListDestination>(new Source()).Values.Should().BeEmpty();
    }

    [Fact]
    public void Map_a_params_enumerable_no_source_feeds_gets_an_empty_sequence()
    {
        var mapper = MapperFor(p => p.Add<Source, EnumerableDestination>());

        mapper.Map<Source, EnumerableDestination>(new Source()).Values.Should().BeEmpty();
    }

    [Fact]
    public void Map_a_params_read_only_list_no_source_feeds_gets_an_empty_list()
    {
        var mapper = MapperFor(p => p.Add<Source, ReadOnlyListDestination>());

        mapper.Map<Source, ReadOnlyListDestination>(new Source()).Values.Should().BeEmpty();
    }

    [Fact]
    public void Map_a_params_list_interface_gets_an_empty_list_it_can_add_to()
    {
        var mapper = MapperFor(p => p.Add<Source, ListInterfaceDestination>());

        var values = mapper.Map<Source, ListInterfaceDestination>(new Source()).Values;

        values.Add(1);
        values.Should().Equal(1);
    }

    [Fact]
    public void Map_a_params_collection_gets_a_new_collection_for_every_destination()
    {
        var mapper = MapperFor(p => p.Add<Source, ListDestination>());

        mapper.Map<Source, ListDestination>(new Source()).Values.Add(1);
        var second = mapper.Map<Source, ListDestination>(new Source());

        second.Values.Should().BeEmpty();
    }

    [Fact]
    public void ProjectTo_a_params_collection_gets_a_new_empty_collection_for_every_row()
    {
        var mapper = MapperFor(p => p.Add<Source, ListDestination>());

        var rows = mapper.ProjectTo<Source, ListDestination>(new[] { new Source(), new Source() }.AsQueryable()).ToList();

        rows[0].Values.Add(1);
        rows[1].Values.Should().BeEmpty();
    }

    [Fact]
    public void Map_a_params_array_no_source_feeds_still_shares_one_empty_array()
    {
        var mapper = MapperFor(p => p.Add<Source, ArrayDestination>());

        var first = mapper.Map<Source, ArrayDestination>(new Source()).Values;
        var second = mapper.Map<Source, ArrayDestination>(new Source()).Values;

        second.Should().BeEmpty().And.BeSameAs(first);
    }

    // ── A parameter a source or ForMember feeds keeps the result 1.3.1 gave ──

    [Fact]
    public void Map_a_params_collection_a_source_member_feeds_takes_the_source_value()
    {
        var mapper = MapperFor(p => p.Add<ValuesSource, ListDestination>());

        mapper.Map<ValuesSource, ListDestination>(new ValuesSource()).Values.Should().Equal(1, 2);
    }

    [Fact]
    public void Map_a_params_collection_a_null_source_member_feeds_stays_null()
    {
        var mapper = MapperFor(p => p.Add<ValuesSource, ListDestination>());

        mapper.Map<ValuesSource, ListDestination>(new ValuesSource { Values = null }).Values.Should().BeNull();
    }

    [Fact]
    public void Map_a_params_collection_ForMember_ignores_stays_null()
    {
        var mapper = MapperFor(p => p.Add<ValuesSource, ListDestination>().ForMember(d => d.Values, o => o.Ignore()));

        mapper.Map<ValuesSource, ListDestination>(new ValuesSource()).Values.Should().BeNull();
    }

    [Fact]
    public void ProjectTo_a_params_collection_ForMember_ignores_stays_null()
    {
        var mapper = MapperFor(p => p.Add<ValuesSource, ListDestination>().ForMember(d => d.Values, o => o.Ignore()));

        var row = mapper.ProjectTo<ValuesSource, ListDestination>(new[] { new ValuesSource() }.AsQueryable()).Single();

        row.Values.Should().BeNull();
    }

    [Fact]
    public void Map_a_params_collection_whose_Condition_is_false_stays_null()
    {
        var mapper = MapperFor(p => p.Add<ValuesSource, ListDestination>().ForMember(d => d.Values, o => o.Condition(_ => false)));

        mapper.Map<ValuesSource, ListDestination>(new ValuesSource()).Values.Should().BeNull();
    }

    [Fact]
    public void Map_a_params_collection_an_included_member_feeds_is_null_when_that_member_is_null()
    {
        var mapper = MapperFor(p => p.Add<Holder, ListDestination>().IncludeMembers(h => h.Extra));

        mapper.Map<Holder, ListDestination>(new Holder { Extra = new Extra() }).Values.Should().Equal(3);
        mapper.Map<Holder, ListDestination>(new Holder()).Values.Should().BeNull();
    }

    // ── Constructor selection is 1.3.1's wherever 1.3.1 could build the type ──

    [Fact]
    public void Map_a_constructor_that_takes_only_defaults_wins_over_one_that_also_takes_a_params_collection()
    {
        var mapper = MapperFor(p => p.Add<Source, SeedBesideParamsListDestination>());

        mapper.Map<Source, SeedBesideParamsListDestination>(new Source()).Constructor.Should().Be("seed");
    }

    [Fact]
    public void Map_a_params_array_constructor_is_picked_beside_a_params_collection_one()
    {
        var mapper = MapperFor(p => p.Add<Source, ArrayBesideCollectionDestination>());

        mapper.Map<Source, ArrayBesideCollectionDestination>(new Source()).Constructor.Should().Be("array");
    }

    [Fact]
    public void Build_two_params_collection_constructors_are_ambiguous()
    {
        var build = () => ConfigurationFor(p => p.Add<Source, OnlyParamsListsDestination>());

        build.Should().Throw<DeltaMapperException>().WithMessage("*OnlyParamsListsDestination*ambiguous*");
    }

    [Fact]
    public void Map_a_struct_whose_only_constructor_takes_a_params_collection_is_default_initialised()
    {
        var mapper = MapperFor(p => p.Add<Source, ListStruct>());

        mapper.Map<Source, ListStruct>(new Source()).Count.Should().Be(0);
    }

    // ── A params span cannot be built empty ─────────────────────────────────

    [Fact]
    public void Build_refuses_a_destination_whose_only_constructor_takes_a_params_span()
    {
        var build = () => ConfigurationFor(p => p.Add<Source, SpanOnlyDestination>());

        build.Should().Throw<DeltaMapperException>().WithMessage("*Unresolved parameters*values*");
    }

    [Fact]
    public void Map_builds_through_the_constructor_a_source_feeds_beside_one_that_takes_a_params_span()
    {
        var mapper = MapperFor(p => p.Add<NamedSource, SpanBesideNameDestination>());

        mapper.Map<NamedSource, SpanBesideNameDestination>(new NamedSource()).Constructor.Should().Be("name");
    }

    // ── MemberMapInfo.HasDefaultValue ───────────────────────────────────────

    [Fact]
    public void HasDefaultValue_is_true_for_a_params_collection_no_source_feeds()
    {
        var map = ConfigurationFor(p => p.Add<Source, ListDestination>()).GetTypeMaps().Single();

        map.Members.Single(m => m.DestinationMember == "values").HasDefaultValue.Should().BeTrue();
    }

    [Fact]
    public void HasDefaultValue_is_false_for_a_params_collection_a_source_feeds()
    {
        var map = ConfigurationFor(p => p.Add<ValuesSource, ListDestination>()).GetTypeMaps().Single();

        map.Members.Single(m => m.DestinationMember == "values").HasDefaultValue.Should().BeFalse();
    }

    // ── The per-call path ───────────────────────────────────────────────────

    [Fact]
    public void Map_a_defaulted_parameter_allocates_no_more_than_a_fed_one()
    {
        var mapper = MapperFor(p =>
        {
            p.Add<Source, SeededDestination>();
            p.Add<SeededSource, SeededDestination>();
        });
        var unfed = new Source { Id = 1 };
        var fed = new SeededSource { Id = 1, Seed = DeclaredSeed };

        var defaulted = AllocationMeter.BytesPerCall(() => mapper.Map<Source, SeededDestination>(unfed));
        var read = AllocationMeter.BytesPerCall(() => mapper.Map<SeededSource, SeededDestination>(fed));

        defaulted.Should().BeLessThanOrEqualTo(read, "a declared default is shared and nothing is looked up per call");
    }
}
