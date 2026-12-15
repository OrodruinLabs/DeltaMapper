using System.Collections.Immutable;
using FluentAssertions;
using Xunit;

namespace DeltaMapper.UnitTests;

/// <summary>A pair is a collection when both sides enumerate and the destination can be built.</summary>
public class ElementTypeRuleTests
{
    private class Person { public string Name { get; set; } = ""; }
    private class PersonDto { public string Name { get; set; } = ""; }

    private sealed class PersonList : List<Person>;
    private sealed class PersonDtoList : List<PersonDto>;
    private sealed class PersonBag<TTag> : List<Person>;

    private class Song { public string Title { get; set; } = ""; }

    private sealed class Playlist : IEnumerable<Song>
    {
        public string Name { get; set; } = "";
        public List<Song> Songs { get; set; } = [];
        public IEnumerator<Song> GetEnumerator() => Songs.GetEnumerator();
        System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => GetEnumerator();
    }

    private class SongDto { public string Title { get; set; } = ""; }

    private sealed class PlaylistDto : IEnumerable<SongDto>
    {
        public string Name { get; set; } = "";
        public int Count { get; set; }
        public List<SongDto> Songs { get; set; } = [];
        public IEnumerator<SongDto> GetEnumerator() => Songs.GetEnumerator();
        System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => GetEnumerator();
    }

    private class SongBase : IEnumerable<Song>
    {
        public IEnumerator<Song> GetEnumerator() => Enumerable.Empty<Song>().GetEnumerator();
        System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => GetEnumerator();
    }

    private sealed class Mixed<TElement> : SongBase, IEnumerable<TElement>, System.Collections.IEnumerable
    {
        public List<TElement> Items { get; set; } = [];
        IEnumerator<TElement> IEnumerable<TElement>.GetEnumerator() => Items.GetEnumerator();
        System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => Items.GetEnumerator();
    }

    private sealed class PersonAndSongs : IEnumerable<Person>, IEnumerable<Song>
    {
        IEnumerator<Person> IEnumerable<Person>.GetEnumerator() => Enumerable.Empty<Person>().GetEnumerator();
        IEnumerator<Song> IEnumerable<Song>.GetEnumerator() => Enumerable.Empty<Song>().GetEnumerator();
        System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => Enumerable.Empty<Person>().GetEnumerator();
    }

    private class Holder { public PersonList People { get; set; } = []; }
    private class HolderDto { public List<PersonDto> People { get; set; } = []; }

    private class BagHolder { public PersonBag<int> People { get; set; } = []; }

    private class PlaylistHolder { public Playlist Mix { get; set; } = new(); }
    private class PlaylistHolderDto { public PlaylistDto Mix { get; set; } = new(); }

    private class ListHolder { public List<Person> People { get; set; } = []; }
    private class SubclassHolderDto { public PersonDtoList People { get; set; } = []; }

    private class SetHolderDto { public HashSet<PersonDto> People { get; set; } = []; }

    private class InterfaceHolder { public IReadOnlyList<Person> People { get; set; } = []; }
    private class StructHolder { public ImmutableArray<Person> People { get; set; } = []; }
    private class ListHolderDto { public List<PersonDto> People { get; set; } = []; }

    private class ArrayHolderDto { public PersonDto[] People { get; set; } = []; }
    private class ReadOnlyListHolderDto { public IReadOnlyList<PersonDto> People { get; set; } = []; }
    private class MixedHolder { public Mixed<Person> People { get; set; } = new(); }

    private class ScoreDto
    {
        public string Key { get; set; } = "";
        public int Value { get; set; }
    }

    private class ScoreDtoList { public List<ScoreDto> Scores { get; set; } = []; }

    private class ScoreBook { public Dictionary<string, int> Scores { get; set; } = []; }
    private class ScorePairs { public List<KeyValuePair<string, int>> Scores { get; set; } = []; }

    private class ElementProfile : Profile
    {
        public ElementProfile() => CreateMap<Person, PersonDto>();
    }

    private class HolderProfile : Profile
    {
        public HolderProfile()
        {
            CreateMap<Person, PersonDto>();
            CreateMap<Holder, HolderDto>();
            CreateMap<BagHolder, HolderDto>();
        }
    }

    private class PlaylistProfile : Profile
    {
        public PlaylistProfile()
        {
            CreateMap<Song, SongDto>();
            CreateMap<Playlist, PlaylistDto>().ForMember(d => d.Count, o => o.MapFrom(s => s.Songs.Count));
            CreateMap<PlaylistHolder, PlaylistHolderDto>();
        }
    }

    private class ListToSubclassProfile : Profile
    {
        public ListToSubclassProfile()
        {
            CreateMap<Person, PersonDto>();
            CreateMap<ListHolder, SubclassHolderDto>();
        }
    }

    private class ListToSetProfile : Profile
    {
        public ListToSetProfile()
        {
            CreateMap<Person, PersonDto>();
            CreateMap<ListHolder, SetHolderDto>();
        }
    }

    private class InterfaceToSetProfile : Profile
    {
        public InterfaceToSetProfile()
        {
            CreateMap<Person, PersonDto>();
            CreateMap<InterfaceHolder, SetHolderDto>();
            CreateMap<StructHolder, SetHolderDto>();
        }
    }

    private class StructToListProfile : Profile
    {
        public StructToListProfile()
        {
            CreateMap<Person, PersonDto>();
            CreateMap<StructHolder, ListHolderDto>();
        }
    }

    private class InterfaceToListProfile : Profile
    {
        public InterfaceToListProfile()
        {
            CreateMap<Person, PersonDto>();
            CreateMap<InterfaceHolder, ListHolderDto>();
        }
    }

    private class ScoreProfile : Profile
    {
        public ScoreProfile() => CreateMap<ScoreBook, ScorePairs>();
    }

    private class ScoreDtoProfile : Profile
    {
        public ScoreDtoProfile()
        {
            CreateMap<KeyValuePair<string, int>, ScoreDto>();
            CreateMap<ScoreBook, ScoreDtoList>();
        }
    }

    private class ArrayDestinationProfile : Profile
    {
        public ArrayDestinationProfile()
        {
            CreateMap<Person, PersonDto>();
            CreateMap<Holder, ArrayHolderDto>();
            CreateMap<Holder, ReadOnlyListHolderDto>();
        }
    }

    private class MixedProfile : Profile
    {
        public MixedProfile()
        {
            CreateMap<Person, PersonDto>();
            CreateMap<MixedHolder, HolderDto>();
        }
    }

    private sealed class NameList : List<string>;

    private sealed class NameSet : HashSet<string>
    {
        public static implicit operator NameSet(NameList names) => [.. names];
    }

    private sealed class DtoBag<TElement> : List<TElement>;

    private class NameListHolder { public NameList Names { get; set; } = []; }
    private class NameSetHolder { public NameSet Names { get; set; } = []; }

    private class SeededHolder { public PersonList People { get; set; } = [new Person { Name = "seed" }]; }

    private class DtoListHolder { public List<PersonDto> People { get; set; } = []; }
    private class DtoBagHolder { public DtoBag<PersonDto> People { get; set; } = []; }

    private class CollectionSource
    {
        public HashSet<string> Names { get; set; } = [];
        public HashSet<int> Ids { get; set; } = [];
        public ImmutableArray<int> Scores { get; set; } = [];
    }

    private class CollectionTarget
    {
        public HashSet<string> Labels { get; set; } = [];
        public ISet<int> Codes { get; set; } = new HashSet<int>();
        public ImmutableArray<int> Points { get; set; } = [];
    }

    private static IMapper AssignableResolverMapper() => TestMappers.MapperFor(p => p.Add<CollectionSource, CollectionTarget>()
        .ForMember(d => d.Labels, o => o.MapFrom(s => s.Names))
        .ForMember(d => d.Codes, o => o.MapFrom(s => s.Ids))
        .ForMember(d => d.Points, o => o.MapFrom(s => s.Scores)));

    private static CollectionSource AssignableSource => new()
    {
        Names = ["ada"], Ids = [7], Scores = [1, 2],
    };

    private class ResolverProfile : Profile
    {
        public ResolverProfile()
        {
            CreateMap<Person, PersonDto>();
            CreateMap<ListHolder, SetHolderDto>()
                .ForMember(d => d.People, o => o.MapFrom(s => (IReadOnlyList<Person>)s.People));
            CreateMap<ListHolder, ListHolderDto>()
                .ForMember(d => d.People, o => o.MapFrom(s => (IReadOnlyList<Person>)s.People));
        }
    }

    private class DowncastProfile : Profile
    {
        public DowncastProfile()
        {
            CreateMap<ListHolder, Holder>();
            CreateMap<InterfaceHolder, Holder>();
            CreateMap<InterfaceHolder, SeededHolder>();
            CreateMap<NameListHolder, NameSetHolder>();
            CreateMap<DtoListHolder, DtoBagHolder>();
        }
    }

    private static IMapper Mapper<TProfile>() where TProfile : Profile, new()
        => MapperConfiguration.Create(cfg => cfg.AddProfile<TProfile>()).CreateMapper();

    private static Person[] Ada => [new Person { Name = "Ada" }];

    [Fact]
    public void Map_to_a_list_from_a_non_generic_list_subclass_maps_each_element()
    {
        var result = Mapper<ElementProfile>().Map<List<PersonDto>>(new PersonList { new() { Name = "Ada" } });

        result.Should().ContainSingle().Which.Name.Should().Be("Ada");
    }

    [Fact]
    public void Map_to_a_list_from_a_generic_list_subclass_of_another_type_maps_each_element()
    {
        var result = Mapper<ElementProfile>().Map<List<PersonDto>>(new PersonBag<int> { new() { Name = "Ada" } });

        result.Should().ContainSingle().Which.Name.Should().Be("Ada");
    }

    [Fact]
    public void Guard_a_member_that_enumerates_and_has_its_own_map_uses_that_map()
    {
        var holder = new PlaylistHolder { Mix = new Playlist { Name = "Mix", Songs = [new Song(), new Song()] } };

        var result = Mapper<PlaylistProfile>().Map<PlaylistHolderDto>(holder);

        result.Mix.Name.Should().Be("Mix");
        result.Mix.Count.Should().Be(2);
    }

    [Fact]
    public void Map_a_non_generic_list_subclass_member_to_a_list_maps_each_element()
    {
        var result = Mapper<HolderProfile>().Map<HolderDto>(new Holder { People = [.. Ada] });

        result.People.Should().ContainSingle().Which.Name.Should().Be("Ada");
    }

    [Fact]
    public void Map_a_generic_list_subclass_member_to_a_list_maps_each_element()
    {
        var result = Mapper<HolderProfile>().Map<HolderDto>(new BagHolder { People = [.. Ada] });

        result.People.Should().ContainSingle().Which.Name.Should().Be("Ada");
    }

    [Fact]
    public void ProjectTo_a_non_generic_list_subclass_member_maps_each_element()
    {
        var source = new[] { new Holder { People = [.. Ada] } }.AsQueryable();

        var result = Mapper<HolderProfile>().ProjectTo<Holder, HolderDto>(source).ToList();

        result.Single().People.Should().ContainSingle().Which.Name.Should().Be("Ada");
    }

    [Fact]
    public void ProjectTo_a_generic_list_subclass_member_maps_each_element()
    {
        var source = new[] { new BagHolder { People = [.. Ada] } }.AsQueryable();

        var result = Mapper<HolderProfile>().ProjectTo<BagHolder, HolderDto>(source).ToList();

        result.Single().People.Should().ContainSingle().Which.Name.Should().Be("Ada");
    }

    [Fact]
    public void Patch_a_non_generic_list_subclass_member_maps_each_element()
    {
        var diff = Mapper<HolderProfile>().Patch(new Holder { People = [.. Ada] }, new HolderDto());

        diff.Result.People.Should().ContainSingle().Which.Name.Should().Be("Ada");
    }

    [Fact]
    public void Patch_a_generic_list_subclass_member_maps_each_element()
    {
        var diff = Mapper<HolderProfile>().Patch(new BagHolder { People = [.. Ada] }, new HolderDto());

        diff.Result.People.Should().ContainSingle().Which.Name.Should().Be("Ada");
    }

    [Fact]
    public void Map_a_list_member_to_a_list_subclass_member_has_no_registered_map_for_the_subclass()
    {
        var mapper = Mapper<ListToSubclassProfile>();

        var map = () => mapper.Map<SubclassHolderDto>(new ListHolder { People = [.. Ada] });

        map.Should().Throw<DeltaMapperException>().WithMessage("*No mapping registered*");
    }

    [Fact]
    public void Map_a_list_member_to_a_hash_set_member_maps_each_element()
    {
        var mapper = Mapper<ListToSetProfile>();

        var result = mapper.Map<SetHolderDto>(new ListHolder { People = [.. Ada] });

        result.People.Should().ContainSingle().Which.Name.Should().Be("Ada");
    }

    [Fact]
    public void Map_an_interface_member_to_a_hash_set_member_maps_each_element()
    {
        var mapper = Mapper<InterfaceToSetProfile>();

        var result = mapper.Map<SetHolderDto>(new InterfaceHolder { People = Ada });

        result.People.Should().ContainSingle().Which.Name.Should().Be("Ada");
    }

    [Fact]
    public void Map_a_struct_member_to_a_hash_set_member_maps_each_element()
    {
        var mapper = Mapper<InterfaceToSetProfile>();

        var result = mapper.Map<SetHolderDto>(new StructHolder { People = [.. Ada] });

        result.People.Should().ContainSingle().Which.Name.Should().Be("Ada");
    }

    [Fact]
    public void ProjectTo_an_interface_member_to_a_hash_set_member_projects_each_element()
    {
        var mapper = Mapper<InterfaceToSetProfile>();
        var source = new[] { new InterfaceHolder { People = Ada } }.AsQueryable();

        var result = mapper.ProjectTo<InterfaceHolder, SetHolderDto>(source).Single();

        result.People.Should().ContainSingle().Which.Name.Should().Be("Ada");
    }

    [Fact]
    public void ProjectTo_a_struct_member_to_a_hash_set_member_projects_each_element()
    {
        var mapper = Mapper<InterfaceToSetProfile>();
        var source = new[] { new StructHolder { People = [.. Ada] } }.AsQueryable();

        var result = mapper.ProjectTo<StructHolder, SetHolderDto>(source).Single();

        result.People.Should().ContainSingle().Which.Name.Should().Be("Ada");
    }

    [Fact]
    public void ProjectTo_a_struct_member_to_a_list_member_projects_each_element()
    {
        var source = new[] { new StructHolder { People = [.. Ada] } }.AsQueryable();

        var result = Mapper<StructToListProfile>().ProjectTo<StructHolder, ListHolderDto>(source).Single();

        result.People.Should().ContainSingle().Which.Name.Should().Be("Ada");
    }

    [Fact]
    public void Guard_an_interface_member_to_a_list_member_still_maps_each_element()
    {
        var result = Mapper<InterfaceToListProfile>().Map<ListHolderDto>(new InterfaceHolder { People = Ada });

        result.People.Should().ContainSingle().Which.Name.Should().Be("Ada");
    }

    [Fact]
    public void ProjectTo_a_list_member_to_a_hash_set_member_projects_each_element()
    {
        var mapper = Mapper<ListToSetProfile>();
        var source = new[] { new ListHolder { People = [.. Ada] } }.AsQueryable();

        var result = mapper.ProjectTo<ListHolder, SetHolderDto>(source).Single();

        result.People.Should().ContainSingle().Which.Name.Should().Be("Ada");
    }

    [Fact]
    public void Map_a_dictionary_member_to_a_list_of_key_value_pairs_copies_each_entry()
    {
        var book = new ScoreBook { Scores = new Dictionary<string, int> { ["ada"] = 3 } };

        var result = Mapper<ScoreProfile>().Map<ScorePairs>(book);

        result.Scores.Should().ContainSingle().Which.Should().Be(new KeyValuePair<string, int>("ada", 3));
    }

    [Fact]
    public void Map_a_dictionary_member_to_a_list_of_dtos_maps_each_entry_with_the_pair_map()
    {
        var book = new ScoreBook { Scores = new Dictionary<string, int> { ["ada"] = 3 } };

        var result = Mapper<ScoreDtoProfile>().Map<ScoreDtoList>(book);

        var score = result.Scores.Should().ContainSingle().Subject;
        score.Key.Should().Be("ada");
        score.Value.Should().Be(3);
    }

    [Fact]
    public void Patch_a_list_member_to_a_hash_set_member_writes_the_mapped_elements()
    {
        var mapper = Mapper<ListToSetProfile>();

        var diff = mapper.Patch(new ListHolder { People = [.. Ada] }, new SetHolderDto());

        diff.Result.People.Should().ContainSingle().Which.Name.Should().Be("Ada");
        diff.HasChanges.Should().BeTrue();
    }

    [Fact]
    public void ProjectTo_a_list_subclass_member_is_refused_as_an_unmapped_nested_pair()
    {
        var mapper = Mapper<ListToSubclassProfile>();
        var source = new[] { new ListHolder { People = [.. Ada] } }.AsQueryable();

        var project = () => mapper.ProjectTo<ListHolder, SubclassHolderDto>(source);

        project.Should().Throw<DeltaMapperException>().WithMessage("*from List<Person> to PersonDtoList*");
    }

    [Fact]
    public void Map_a_list_subclass_member_to_an_array_member_maps_each_element()
    {
        var result = Mapper<ArrayDestinationProfile>().Map<ArrayHolderDto>(new Holder { People = [.. Ada] });

        result.People.Should().ContainSingle().Which.Name.Should().Be("Ada");
    }

    [Fact]
    public void Map_a_list_subclass_member_to_a_read_only_list_member_maps_each_element()
    {
        var result = Mapper<ArrayDestinationProfile>().Map<ReadOnlyListHolderDto>(new Holder { People = [.. Ada] });

        result.People.Should().ContainSingle().Which.Name.Should().Be("Ada");
    }

    [Fact]
    public void Map_a_member_enumerating_its_own_argument_and_another_type_takes_its_argument_as_the_element()
    {
        var holder = new MixedHolder { People = new Mixed<Person> { Items = [.. Ada] } };

        var result = Mapper<MixedProfile>().Map<HolderDto>(holder);

        result.People.Should().ContainSingle().Which.Name.Should().Be("Ada");
    }

    [Fact]
    public void Map_a_source_enumerating_two_unrelated_types_has_no_element_type_to_pick()
    {
        var mapper = Mapper<ElementProfile>();

        var map = () => mapper.Map<List<PersonDto>>(new PersonAndSongs());

        map.Should().Throw<DeltaMapperException>().WithMessage("*No mapping registered*");
    }

    [Fact]
    public void ProjectTo_a_list_member_to_a_list_subclass_member_downcasts_the_runtime_value()
    {
        var source = new[] { new ListHolder { People = new PersonList { new Person { Name = "Ada" } } } }.AsQueryable();

        var result = Mapper<DowncastProfile>().ProjectTo<ListHolder, Holder>(source).ToList();

        result.Single().People.Should().ContainSingle().Which.Name.Should().Be("Ada");
    }

    [Fact]
    public void Map_an_interface_member_to_a_list_subclass_member_without_a_map_leaves_it_unmapped()
    {
        var config = MapperConfiguration.Create(cfg => cfg.AddProfile<DowncastProfile>());

        var result = config.CreateMapper().Map<SeededHolder>(new InterfaceHolder { People = Ada });

        result.People.Should().ContainSingle().Which.Name.Should().Be("seed");
        var validate = () => config.AssertConfigurationIsValid();
        validate.Should().Throw<Exception>().WithMessage("*Unmapped property 'People'*");
    }

    [Fact]
    public void ProjectTo_an_interface_member_to_a_list_subclass_member_downcasts_the_runtime_value()
    {
        var source = new[] { new InterfaceHolder { People = new PersonList { new Person { Name = "Ada" } } } }.AsQueryable();

        var result = Mapper<DowncastProfile>().ProjectTo<InterfaceHolder, Holder>(source).ToList();

        result.Single().People.Should().ContainSingle().Which.Name.Should().Be("Ada");
    }

    [Fact]
    public void ProjectTo_a_list_subclass_member_to_a_hash_set_subclass_member_converts_through_the_operator()
    {
        var source = new[] { new NameListHolder { Names = ["Ada"] } }.AsQueryable();

        var result = Mapper<DowncastProfile>().ProjectTo<NameListHolder, NameSetHolder>(source).ToList();

        result.Single().Names.Should().BeEquivalentTo("Ada");
    }

    [Fact]
    public void Guard_ProjectTo_a_list_member_to_a_generic_list_subclass_member_is_refused_though_the_downcast_compiles()
    {
        var mapper = Mapper<DowncastProfile>();
        var source = new[] { new DtoListHolder { People = [new PersonDto { Name = "Ada" }] } }.AsQueryable();

        var project = () => mapper.ProjectTo<DtoListHolder, DtoBagHolder>(source);

        project.Should().Throw<DeltaMapperException>().WithMessage("*from List<PersonDto> to DtoBag<PersonDto>*");
    }

    [Fact]
    public void Map_a_resolver_returning_an_interface_to_a_hash_set_member_maps_each_element()
    {
        var mapper = Mapper<ResolverProfile>();

        var result = mapper.Map<SetHolderDto>(new ListHolder { People = [.. Ada] });

        result.People.Should().ContainSingle().Which.Name.Should().Be("Ada");
    }

    [Fact]
    public void ProjectTo_a_resolver_returning_an_interface_to_a_hash_set_member_projects_each_element()
    {
        var mapper = Mapper<ResolverProfile>();
        var source = new[] { new ListHolder { People = [.. Ada] } }.AsQueryable();

        var result = mapper.ProjectTo<ListHolder, SetHolderDto>(source).Single();

        result.People.Should().ContainSingle().Which.Name.Should().Be("Ada");
    }

    [Fact]
    public void Guard_a_resolver_returning_an_interface_to_a_list_member_still_maps_each_element()
    {
        var result = Mapper<ResolverProfile>().Map<ListHolderDto>(new ListHolder { People = [.. Ada] });

        result.People.Should().ContainSingle().Which.Name.Should().Be("Ada");
    }

    [Fact]
    public void Map_a_resolver_returning_a_type_the_member_accepts_keeps_the_value_as_it_is()
    {
        var result = AssignableResolverMapper().Map<CollectionSource, CollectionTarget>(AssignableSource);

        result.Labels.Should().BeEquivalentTo("ada");
        result.Codes.Should().BeEquivalentTo([7]);
        result.Points.Should().Equal(1, 2);
    }

    [Fact]
    public void ProjectTo_a_resolver_returning_a_type_the_member_accepts_keeps_the_value_as_it_is()
    {
        var source = new[] { AssignableSource }.AsQueryable();

        var result = AssignableResolverMapper().ProjectTo<CollectionSource, CollectionTarget>(source).Single();

        result.Labels.Should().BeEquivalentTo("ada");
        result.Codes.Should().BeEquivalentTo([7]);
        result.Points.Should().Equal(1, 2);
    }
}
