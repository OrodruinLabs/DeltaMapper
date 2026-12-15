using System.Collections.Immutable;
using DeltaMapper.Configuration;
using FluentAssertions;
using Xunit;
using static DeltaMapper.UnitTests.TestMappers;

namespace DeltaMapper.UnitTests;

/// <summary>A HashSet, ISet or IReadOnlySet member is built from any collection when no map serves the pair.</summary>
public class SetMemberTests
{
    public class Item { public string Name { get; set; } = ""; }

    public class ItemDto { public string Name { get; set; } = ""; }

    public record Tag(string Name);

    public class Inbox<TCollection> { public TCollection? Items { get; set; } }

    public record Parcel(HashSet<ItemDto> Items);

    public class InitOnly { public HashSet<ItemDto> Items { get; init; } = []; }

    private static Item[] Named(params string[] names) => [.. names.Select(name => new Item { Name = name })];

    private static MapperConfiguration ConfigurationOf<TSource, TDestination>(
        Action<MapperConfigurationBuilder>? configure = null, Action<MapsProfile>? more = null)
        => ConfigurationFor(maps =>
        {
            maps.Add<Item, ItemDto>();
            maps.Add<Item, Tag>();
            maps.Add<Inbox<TSource>, Inbox<TDestination>>();
            more?.Invoke(maps);
        }, configure);

    private static TDestination? MapItems<TSource, TDestination>(
        TSource? items, Action<MapperConfigurationBuilder>? configure = null, Action<MapsProfile>? more = null)
        => ConfigurationOf<TSource, TDestination>(configure, more).CreateMapper()
            .Map<Inbox<TDestination>>(new Inbox<TSource> { Items = items }).Items;

    [Fact]
    public void Map_builds_each_set_type_a_member_can_declare_from_a_list()
    {
        var names = Named("a", "b");

        MapItems<List<Item>, HashSet<ItemDto>>([.. names])!.Select(x => x.Name).Should().BeEquivalentTo("a", "b");
        MapItems<List<Item>, ISet<ItemDto>>([.. names]).Should().BeOfType<HashSet<ItemDto>>().Which.Should().HaveCount(2);
        MapItems<List<Item>, IReadOnlySet<ItemDto>>([.. names]).Should().BeOfType<HashSet<ItemDto>>().Which.Should().HaveCount(2);
    }

    [Fact]
    public void Map_builds_a_set_from_an_array_an_interface_a_struct_and_another_set()
    {
        var names = Named("a", "b");

        MapItems<Item[], HashSet<ItemDto>>(names)!.Should().HaveCount(2);
        MapItems<IReadOnlyList<Item>, HashSet<ItemDto>>(names)!.Should().HaveCount(2);
        MapItems<ImmutableArray<Item>, HashSet<ItemDto>>([.. names])!.Should().HaveCount(2);
        MapItems<HashSet<Item>, HashSet<ItemDto>>([.. names])!.Should().HaveCount(2);
    }

    [Fact]
    public void Map_collapses_items_that_are_equal_under_the_default_comparer()
    {
        MapItems<List<string>, HashSet<string>>(["a", "A", "a"])!.Should().BeEquivalentTo("a", "A");
        MapItems<List<Item>, HashSet<Tag>>([.. Named("a", "a", "b")])!.Should().BeEquivalentTo([new Tag("a"), new Tag("b")]);
    }

    [Fact]
    public void Map_keeps_a_set_the_member_already_accepts_as_the_same_instance()
    {
        var source = new HashSet<Item>(Named("a"));

        MapItems<HashSet<Item>, ISet<Item>>(source).Should().BeSameAs(source);
    }

    [Fact]
    public void Map_gives_a_null_set_for_a_null_collection_and_an_empty_one_for_an_empty_collection()
    {
        MapItems<List<Item>, HashSet<ItemDto>>(null).Should().BeNull();
        MapItems<List<Item>, HashSet<ItemDto>>([]).Should().BeEmpty();
    }

    [Fact]
    public void Map_keeps_a_null_item_as_one_null_member_of_a_set_of_references()
    {
        MapItems<List<Item?>, HashSet<ItemDto?>>([null, new Item { Name = "a" }, null])!
            .Select(x => x?.Name).Should().BeEquivalentTo([null, "a"]);
    }

    [Fact]
    public void Map_a_set_of_nullable_structs_keeps_each_null_and_each_value()
    {
        MapItems<List<int?>, HashSet<int?>>([1, null, 1])!.Should().BeEquivalentTo([1, (int?)null]);
    }

    [Fact]
    public void Map_a_null_item_into_a_set_of_non_nullable_structs_is_refused_by_the_member_name()
    {
        var act = () => MapItems<List<int?>, HashSet<int>>([1, null], cfg => cfg.ConvertSimpleTypes());

        act.Should().Throw<DeltaMapperException>().WithMessage("*'Items'*null element*");
    }

    public struct ItemView { public string Name { get; set; } }

    [Fact]
    public void Map_a_null_item_into_a_set_of_mapped_structs_is_refused_by_the_member_name()
    {
        var act = () => MapItems<List<Item?>, HashSet<ItemView>>([null], more: maps => maps.Add<Item, ItemView>());

        act.Should().Throw<DeltaMapperException>().WithMessage("*'Items'*null element*'ItemView'*");
    }

    [Fact]
    public void A_null_substitute_for_a_set_gives_the_built_set_or_the_substitute_in_Map_and_ProjectTo()
    {
        var config = ConfigurationFor(maps => maps.Add<Inbox<List<string>>, Inbox<ISet<string>>>()
            .ForMember(d => d.Items, o => o.NullSubstitute(new HashSet<string> { "none" })));
        Inbox<List<string>>[] inboxes = [new() { Items = ["a", "a"] }, new()];

        var mapped = inboxes.Select(inbox => config.CreateMapper().Map<Inbox<ISet<string>>>(inbox)).ToList();
        var projected = inboxes.AsQueryable().Select(config.GetProjection<Inbox<List<string>>, Inbox<ISet<string>>>()).ToList();

        mapped.Select(inbox => string.Join(",", inbox.Items!)).Should().Equal("a", "none");
        projected.Select(inbox => string.Join(",", inbox.Items!)).Should().Equal("a", "none");
    }

    [Fact]
    public void Map_a_set_of_lists_maps_the_lists_through_their_own_pair()
    {
        var mapper = ConfigurationOf<List<List<Item>>, HashSet<List<ItemDto>>>(
            more: maps => maps.Add<List<Item>, List<ItemDto>>()
                .ConstructUsing(items => [.. items.Select(item => new ItemDto { Name = item.Name })])).CreateMapper();

        var result = mapper.Map<Inbox<HashSet<List<ItemDto>>>>(
            new Inbox<List<List<Item>>> { Items = [[.. Named("a")], [.. Named("b")]] });

        result.Items!.SelectMany(x => x).Select(x => x.Name).Should().BeEquivalentTo("a", "b");
    }

    [Fact]
    public void Map_gives_a_registered_map_of_the_pair_priority_over_the_items()
    {
        var result = MapItems<List<Item>, HashSet<ItemDto>>(
            [.. Named("a")],
            more: maps => maps.Add<List<Item>, HashSet<ItemDto>>()
                .ConstructUsing(_ => [new ItemDto { Name = "from the pair map" }]));

        result!.Should().ContainSingle().Which.Name.Should().Be("from the pair map");
    }

    [Fact]
    public void Map_builds_the_set_when_only_an_interface_of_the_source_has_a_map_which_Map_never_runs()
    {
        var result = MapItems<List<Item>, HashSet<ItemDto>>(
            [.. Named("a")],
            more: maps => maps.Add<IEnumerable<Item>, HashSet<ItemDto>>()
                .ConstructUsing(_ => [new ItemDto { Name = "from the interface map" }]));

        result!.Should().ContainSingle().Which.Name.Should().Be("a");
    }

    public class ItemList : List<Item>;

    [Fact]
    public void Map_gives_the_map_of_a_members_base_class_priority_over_the_items()
    {
        ItemList items = [.. Named("a")];

        var result = MapItems<ItemList, HashSet<ItemDto>>(
            items,
            more: maps => maps.Add<List<Item>, HashSet<ItemDto>>()
                .ConstructUsing(_ => [new ItemDto { Name = "from the base map" }]));

        result!.Should().ContainSingle().Which.Name.Should().Be("from the base map");
    }

    [Fact]
    public void Map_leaves_a_member_declared_as_an_interface_to_the_map_of_the_class_it_holds()
    {
        var act = () => MapItems<IReadOnlyList<Item>, HashSet<ItemDto>>(
            Named("a"),
            more: maps => maps.Add<List<Item>, HashSet<ItemDto>>()
                .ConstructUsing(_ => [new ItemDto { Name = "from the class map" }]));

        act.Should().Throw<DeltaMapperException>().WithMessage("*No mapping registered from 'IReadOnlyList<Item>'*");
    }

    [Fact]
    public void Map_gives_a_type_converter_of_the_pair_priority_over_the_items()
    {
        var result = MapItems<List<int>, HashSet<string>>(
            [1, 2], cfg => cfg.CreateTypeConverter<List<int>, HashSet<string>>(list => [$"{list.Count} numbers"]));

        result.Should().Equal("2 numbers");
    }

    [Fact]
    public void Map_reaches_a_set_member_by_a_constructor_an_init_accessor_and_a_resolver()
    {
        var mapper = MapperFor(maps =>
        {
            maps.Add<Item, ItemDto>();
            maps.Add<Inbox<List<Item>>, Parcel>();
            maps.Add<Inbox<List<Item>>, InitOnly>();
        });
        var inbox = new Inbox<List<Item>> { Items = [.. Named("a")] };

        mapper.Map<Parcel>(inbox).Items.Should().ContainSingle().Which.Name.Should().Be("a");
        mapper.Map<InitOnly>(inbox).Items.Should().ContainSingle().Which.Name.Should().Be("a");

        var resolved = MapperFor(maps =>
        {
            maps.Add<Item, ItemDto>();
            maps.Add<Inbox<string>, InitOnly>().ForMember(d => d.Items, o => o.MapFrom(s => Named(s.Items!)));
        });
        resolved.Map<InitOnly>(new Inbox<string> { Items = "b" }).Items.Should().ContainSingle().Which.Name.Should().Be("b");
    }

    [Fact]
    public void Map_onto_an_existing_destination_replaces_its_set()
    {
        var mapper = ConfigurationOf<List<Item>, HashSet<ItemDto>>().CreateMapper();
        var destination = new Inbox<HashSet<ItemDto>> { Items = [new ItemDto { Name = "old" }] };

        mapper.Map(new Inbox<List<Item>> { Items = [.. Named("new")] }, destination);

        destination.Items.Should().ContainSingle().Which.Name.Should().Be("new");
    }

    [Fact]
    public void Patch_reports_the_set_a_map_replaced_and_nothing_for_an_equal_set()
    {
        var mapper = ConfigurationOf<List<string>, HashSet<string>>().CreateMapper();

        var changed = mapper.Patch(
            new Inbox<List<string>> { Items = ["a", "b"] }, new Inbox<HashSet<string>> { Items = ["a"] });
        var equal = mapper.Patch(
            new Inbox<List<string>> { Items = ["b", "a", "a"] }, new Inbox<HashSet<string>> { Items = ["a", "b"] });

        changed.Result.Items.Should().BeEquivalentTo("a", "b");
        changed.Changes.Should().ContainSingle().Which.Should().Be(new PropertyChange("Items", null, "b", ChangeKind.Added));
        equal.HasChanges.Should().BeFalse();
    }

    [Fact]
    public void Map_a_set_that_reaches_its_own_parent_keeps_one_object_per_source()
    {
        var mapper = MapperFor(maps => maps.Add<Group, GroupDto>());
        var parent = new Group { Name = "parent" };
        var child = new Group { Name = "child", Parent = parent };
        parent.Members = [child];

        var result = mapper.Map<GroupDto>(parent);

        var mappedChild = result.Members.Should().ContainSingle().Subject;
        mappedChild.Parent.Should().BeSameAs(result);
    }

    public class Group
    {
        public string Name { get; set; } = "";
        public Group? Parent { get; set; }
        public List<Group> Members { get; set; } = [];
    }

    public class GroupDto
    {
        public string Name { get; set; } = "";
        public GroupDto? Parent { get; set; }
        public HashSet<GroupDto> Members { get; set; } = [];
    }

    public enum Level { Low, High }

    [Fact]
    public void Map_converts_each_item_of_a_set_as_a_list_converts_them_when_the_option_is_on()
    {
        MapItems<List<int>, HashSet<string>>([1, 2, 1], cfg => cfg.ConvertSimpleTypes())!
            .Should().BeEquivalentTo("1", "2");
        MapItems<List<Level>, ISet<string>>([Level.High], cfg => cfg.ConvertSimpleTypes()).Should().Equal("High");
    }

    [Fact]
    public void Map_a_registered_converter_ranks_before_widening_for_the_items_of_a_set()
    {
        var result = MapItems<List<int>, HashSet<long>>(
            [1, 2], cfg => cfg.ConvertSimpleTypes().CreateTypeConverter<int, long>(n => n * 100L));

        result.Should().BeEquivalentTo([100L, 200L]);
    }

    [Fact]
    public void Strict_names_the_item_pair_a_set_member_has_no_map_for()
    {
        var config = ConfigurationFor(maps => maps.Add<Inbox<List<Item>>, Inbox<HashSet<ItemDto>>>());

        var validate = () => config.AssertConfigurationIsValid(ValidationRules.Strict);

        validate.Should().Throw<DeltaMapperException>().WithMessage("*Item*ItemDto*");
    }

    private static List<Inbox<TDestination>> Project<TSource, TDestination>(
        TSource items, Action<MapperConfigurationBuilder>? configure = null)
        => ConfigurationOf<TSource, TDestination>(configure).CreateMapper()
            .ProjectTo<Inbox<TSource>, Inbox<TDestination>>(new[] { new Inbox<TSource> { Items = items } }.AsQueryable()).ToList();

    [Fact]
    public void ProjectTo_builds_each_set_type_from_the_mapped_items_and_collapses_equal_ones()
    {
        Project<List<Item>, HashSet<Tag>>([.. Named("a", "a", "b")]).Single().Items.Should().BeEquivalentTo([new Tag("a"), new Tag("b")]);
        Project<List<Item>, ISet<ItemDto>>([.. Named("a")]).Single().Items.Should().BeOfType<HashSet<ItemDto>>();
        Project<ImmutableArray<Item>, IReadOnlySet<ItemDto>>([.. Named("a")]).Single().Items.Should().BeOfType<HashSet<ItemDto>>();
        Project<List<string>, HashSet<string>>(["a", "a"]).Single().Items.Should().Equal("a");
    }

    [Fact]
    public void ProjectTo_runs_the_enum_to_text_conversion_for_the_items_of_a_set()
    {
        var rows = Project<List<Level>, HashSet<string>>([Level.High, Level.High], cfg => cfg.ConvertSimpleTypes());

        rows.Single().Items.Should().Equal("High");
    }

    [Fact]
    public void ProjectTo_refuses_the_items_of_a_set_that_a_converter_serves_and_names_the_pair()
    {
        var project = () => Project<List<int>, HashSet<string>>(
            [1], cfg => cfg.ConvertSimpleTypes().CreateTypeConverter<int, string>(n => $"#{n}"));

        project.Should().Throw<DeltaMapperException>().WithMessage("*converts its items from Int32 to String*");
    }

    [Fact]
    public void Map_does_not_convert_the_items_of_a_set_when_the_option_is_off()
    {
        var act = () => MapItems<List<int>, HashSet<string>>([1]);

        act.Should().Throw<DeltaMapperException>().WithMessage("*No mapping registered*");
    }
}
