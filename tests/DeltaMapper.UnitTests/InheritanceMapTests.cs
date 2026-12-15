using DeltaMapper.Configuration;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using Xunit;
using static DeltaMapper.UnitTests.TestMappers;

namespace DeltaMapper.UnitTests;

/// <summary>A base map runs the map of the linked derived pair that fits the instance it is given.</summary>
[Collection(TestCollections.SharedStatics)]
public class InheritanceMapTests
{
    // ── Model ─────────────────────────────────────────────────────────────────

    public class Animal { public string Title { get; set; } = ""; }
    public class Dog : Animal { public string Breed { get; set; } = ""; }
    public class Puppy : Dog { public int AgeWeeks { get; set; } }

    public class AnimalDto { public string Name { get; set; } = ""; }
    public class DogDto : AnimalDto { public string Breed { get; set; } = ""; }
    public class PuppyDto : DogDto { public int AgeWeeks { get; set; } }

    public class Kennel
    {
        public Animal? Resident { get; set; }
        public List<Animal> Residents { get; set; } = [];
        public Animal[] Visitors { get; set; } = [];
    }

    public class KennelDto
    {
        public AnimalDto? Resident { get; set; }
        public List<AnimalDto> Residents { get; set; } = [];
        public AnimalDto[] Visitors { get; set; } = [];
    }

    public class Person { public string Name { get; set; } = ""; public Animal? Favourite { get; set; } }
    public class PersonDto { public string Name { get; set; } = ""; public AnimalDto? Favourite { get; set; } }
    public class Hound : Animal { public Person? Owner { get; set; } }
    public class HoundDto : AnimalDto { public PersonDto? Owner { get; set; } }

    public class Bloodhound : Dog { public Person? Owner { get; set; } }
    public class BloodhoundDto : DogDto { public PersonDto? Owner { get; set; } }

    public class Stranger { public string Title { get; set; } = ""; }

    private const string DogName = "Rex";
    private const string DogBreed = "Collie";
    private const int PuppyAge = 9;

    private static Dog Rex() => new() { Title = DogName, Breed = DogBreed };
    private static Puppy Pip() => new() { Title = "Pip", Breed = DogBreed, AgeWeeks = PuppyAge };

    private static void NamedFromTitle(MapsProfile p)
        => p.Add<Animal, AnimalDto>().ForMember(d => d.Name, o => o.MapFrom(s => s.Title)).Include<Dog, DogDto>();

    private static void LinkedDogs(MapsProfile p)
    {
        NamedFromTitle(p);
        p.Add<Dog, DogDto>().Include<Puppy, PuppyDto>();
        p.Add<Puppy, PuppyDto>();
    }

    // ── A declared base type holding a derived instance ───────────────────────

    [Fact]
    public void MapBase_DerivedInstance_ReturnsDerivedDto()
    {
        var mapper = MapperFor(LinkedDogs);

        var dto = mapper.Map<Animal, AnimalDto>(Rex());

        var dog = dto.Should().BeOfType<DogDto>().Subject;
        dog.Name.Should().Be(DogName, "the derived map inherits the base MapFrom");
        dog.Breed.Should().Be(DogBreed);
    }

    [Fact]
    public void MapBase_ExactBaseInstance_UsesTheBaseMap()
    {
        var mapper = MapperFor(LinkedDogs);

        mapper.Map<Animal, AnimalDto>(new Animal { Title = "Generic" }).Should().BeOfType<AnimalDto>();
    }

    [Fact]
    public void MapBase_ThreeLevelChain_DispatchesThroughEachLink()
    {
        var mapper = MapperFor(LinkedDogs);

        var dto = mapper.Map<Animal, AnimalDto>(Pip());

        var puppy = dto.Should().BeOfType<PuppyDto>().Subject;
        puppy.AgeWeeks.Should().Be(PuppyAge);
        puppy.Breed.Should().Be(DogBreed);
    }

    [Fact]
    public void GrandchildWithoutLink_UsesNearestLinked()
    {
        var mapper = MapperFor(p =>
        {
            NamedFromTitle(p);
            p.Add<Dog, DogDto>();
            p.Add<Puppy, PuppyDto>();
        });

        var dto = mapper.Map<Animal, AnimalDto>(Pip());

        dto.Should().BeOfType<DogDto>("the Puppy map is linked to no base, so the nearest linked map is the Dog's")
            .Which.Breed.Should().Be(DogBreed);
    }

    [Fact]
    public void UnlinkedDerived_KeepsBaseMap()
    {
        var mapper = MapperFor(p =>
        {
            p.Add<Animal, AnimalDto>().ForMember(d => d.Name, o => o.MapFrom(s => s.Title));
            p.Add<Dog, DogDto>();
        });

        var dto = mapper.Map<Animal, AnimalDto>(Rex());

        dto.Should().BeOfType<AnimalDto>("1.4.0 mapped a derived instance with the base map");
        dto.Name.Should().Be(DogName);
    }

    // ── Members and elements ──────────────────────────────────────────────────

    [Fact]
    public void NestedMember_DerivedInstance_Dispatches()
    {
        var mapper = MapperFor(p =>
        {
            LinkedDogs(p);
            p.Add<Kennel, KennelDto>();
        });

        var dto = mapper.Map<Kennel, KennelDto>(new Kennel { Resident = Rex() });

        dto.Resident.Should().BeOfType<DogDto>().Which.Breed.Should().Be(DogBreed);
    }

    [Fact]
    public void ListElements_Mixed_EachDispatches()
    {
        var mapper = MapperFor(p =>
        {
            LinkedDogs(p);
            p.Add<Kennel, KennelDto>();
        });
        List<Animal> animals = [new Animal { Title = "Generic" }, Rex(), Pip()];

        var dto = mapper.Map<Kennel, KennelDto>(new Kennel { Residents = animals, Visitors = [.. animals] });

        dto.Residents.Select(d => d.GetType()).Should().Equal(typeof(AnimalDto), typeof(DogDto), typeof(PuppyDto));
        dto.Visitors.Select(d => d.GetType()).Should().Equal(typeof(AnimalDto), typeof(DogDto), typeof(PuppyDto));
    }

    [Fact]
    public void RootList_Mixed_EachDispatches()
    {
        var mapper = MapperFor(LinkedDogs);
        List<Animal> animals = [Rex(), new Animal { Title = "Generic" }];

        var dtos = mapper.Map<Animal, AnimalDto>(animals);

        dtos.Select(d => d.GetType()).Should().Equal(typeof(DogDto), typeof(AnimalDto));
    }

    [Fact]
    public void RootListOfDerived_MapsThroughNearestBase()
    {
        var mapper = MapperFor(LinkedDogs);

        var dtos = mapper.Map<List<AnimalDto>>(new List<Dog> { Rex(), Pip() });

        dtos.Select(d => d.GetType()).Should().Equal(typeof(DogDto), typeof(PuppyDto));
    }

    [Fact]
    public void RootListOfDerived_UnlinkedBase_MapsToBaseDtos()
    {
        var mapper = MapperFor(p => p.Add<Animal, AnimalDto>().ForMember(d => d.Name, o => o.MapFrom(s => s.Title)));

        var dtos = mapper.Map<List<AnimalDto>>(new List<Dog> { Rex() });

        var dto = dtos.Should().ContainSingle().Subject;
        dto.Should().BeOfType<AnimalDto>().Which.Name.Should().Be(DogName);
    }

    [Fact]
    public void CycleThroughDerived_KeepsReference()
    {
        var mapper = MapperFor(p =>
        {
            p.Add<Animal, AnimalDto>().Include<Hound, HoundDto>();
            p.Add<Hound, HoundDto>();
            p.Add<Person, PersonDto>();
        });
        var hound = new Hound { Title = "Rex" };
        hound.Owner = new Person { Name = "Sam", Favourite = hound };

        var dto = mapper.Map<Animal, AnimalDto>(hound);

        var mapped = dto.Should().BeOfType<HoundDto>().Subject;
        mapped.Owner!.Favourite.Should().BeSameAs(mapped, "the base-typed member finds the derived destination already built");
    }

    [Fact]
    public void CycleThroughGrandchild_KeepsReference()
    {
        var mapper = MapperFor(p =>
        {
            NamedFromTitle(p);
            p.Add<Dog, DogDto>().Include<Bloodhound, BloodhoundDto>();
            p.Add<Bloodhound, BloodhoundDto>();
            p.Add<Person, PersonDto>();
        });
        var bloodhound = new Bloodhound { Title = "Rex", Breed = DogBreed };
        bloodhound.Owner = new Person { Name = "Sam", Favourite = bloodhound };

        var dto = mapper.Map<Animal, AnimalDto>(bloodhound);

        var mapped = dto.Should().BeOfType<BloodhoundDto>().Subject;
        mapped.Owner!.Favourite.Should().BeSameAs(mapped, "the base-typed member finds the grandchild destination already built");
    }

    // ── An existing destination ───────────────────────────────────────────────

    [Fact]
    public void ExistingBaseDestination_FilledByBaseMap()
    {
        var mapper = MapperFor(LinkedDogs);
        var existing = new AnimalDto();

        var result = mapper.Map<Animal, AnimalDto>(Rex(), existing);

        result.Should().BeSameAs(existing);
        existing.Name.Should().Be(DogName);
    }

    [Fact]
    public void ExistingDerivedDestination_FilledByDerivedMap()
    {
        var mapper = MapperFor(LinkedDogs);
        var existing = new DogDto();

        var result = mapper.Map<Animal, AnimalDto>(Rex(), existing);

        result.Should().BeSameAs(existing);
        existing.Breed.Should().Be(DogBreed);
    }

    // ── The type pair is the caller's ─────────────────────────────────────────

    [Fact]
    public void MapObjectTypeType_RuntimeDerived_ToBaseDto()
    {
        var mapper = MapperFor(LinkedDogs);

        var dto = mapper.Map(Rex(), typeof(Dog), typeof(AnimalDto));

        dto.Should().BeOfType<DogDto>("the runtime source type has no map to the base destination, its base has");
    }

    [Fact]
    public void ReverseLink_DispatchesBack()
    {
        var mapper = MapperFor(p =>
        {
            p.Add<Animal, AnimalDto>().ReverseMap().Include<Dog, DogDto>();
            p.Add<Dog, DogDto>().ReverseMap();
        });

        var animal = mapper.Map<AnimalDto, Animal>(new DogDto { Name = DogName, Breed = DogBreed });

        animal.Should().BeOfType<Dog>().Which.Breed.Should().Be(DogBreed);
    }

    // ── Middleware ────────────────────────────────────────────────────────────

    [Fact]
    public void WithMiddleware_DispatchIsNotAnotherPipelineCall()
    {
        CountingMiddleware.Reset();
        var mapper = ConfigurationFor(p =>
        {
            LinkedDogs(p);
            p.Add<Kennel, KennelDto>();
        }, cfg => cfg.Use<CountingMiddleware>()).CreateMapper();

        var dto = mapper.Map<Kennel, KennelDto>(new Kennel { Resident = Rex() });

        dto.Resident.Should().BeOfType<DogDto>();
        CountingMiddleware.Destinations.Should().Equal(typeof(KennelDto), typeof(AnimalDto));
    }

    // ── The nearest mapped base class, where Map used to throw ────────────────

    [Fact]
    public void MapObject_UnlinkedDerived_UsesBaseMap()
    {
        var mapper = MapperFor(p => p.Add<Animal, AnimalDto>().ForMember(d => d.Name, o => o.MapFrom(s => s.Title)));

        var dto = mapper.Map<AnimalDto>((object)Rex());

        dto.Should().BeOfType<AnimalDto>().Which.Name.Should().Be(DogName);
    }

    [Fact]
    public void MapObject_LinkedDerived_DispatchesThroughTheBaseMap()
    {
        var mapper = MapperFor(LinkedDogs);

        mapper.Map<AnimalDto>((object)Rex()).Should().BeOfType<DogDto>();
    }

    [Fact]
    public void MapObjectOntoExisting_UnlinkedDerived_UsesBaseMap()
    {
        var mapper = MapperFor(p => p.Add<Animal, AnimalDto>().ForMember(d => d.Name, o => o.MapFrom(s => s.Title)));
        var existing = new AnimalDto();

        var result = mapper.Map(Rex(), existing);

        result.Should().BeSameAs(existing);
        existing.Name.Should().Be(DogName);
    }

    [Fact]
    public void Fallback_WithMiddleware_RunsOnce()
    {
        CountingMiddleware.Reset();
        var mapper = ConfigurationFor(
            p => p.Add<Animal, AnimalDto>().ForMember(d => d.Name, o => o.MapFrom(s => s.Title)),
            cfg => cfg.Use<CountingMiddleware>()).CreateMapper();

        mapper.Map<AnimalDto>((object)Rex()).Name.Should().Be(DogName);

        CountingMiddleware.Calls.Should().Be(1);
    }

    [Fact]
    public void FallbackOntoExisting_WithMiddleware_RunsOnce()
    {
        CountingMiddleware.Reset();
        var mapper = ConfigurationFor(
            p => p.Add<Animal, AnimalDto>().ForMember(d => d.Name, o => o.MapFrom(s => s.Title)),
            cfg => cfg.Use<CountingMiddleware>()).CreateMapper();

        var result = mapper.Map(Rex(), new AnimalDto());

        result.Name.Should().Be(DogName);
        CountingMiddleware.Calls.Should().Be(1);
    }

    [Fact]
    public void MapObject_NoMappedBase_StillThrows()
    {
        var mapper = MapperFor(p => p.Add<Animal, AnimalDto>());

        var act = () => mapper.Map<AnimalDto>(new Stranger());

        act.Should().Throw<DeltaMapperException>();
    }

    [Fact]
    public void MapObject_MappedBaseOfAnotherDestination_StillThrows()
    {
        var mapper = MapperFor(p => p.Add<Animal, AnimalDto>());

        var act = () => mapper.Map(Rex(), typeof(Dog), typeof(DogDto));

        act.Should().Throw<DeltaMapperException>("Animal maps to AnimalDto only; a DogDto is not what it builds");
    }

    // ── A resolver of a derived map ───────────────────────────────────────────

    internal sealed class TitleTagResolver(ITagger tagger) : IMemberResolver<Animal, string>
    {
        public string Resolve(Animal source) => tagger.Tag(source.Title);
    }

    internal sealed class BreedTagResolver(ITagger tagger) : IMemberResolver<Dog, string>
    {
        public string Resolve(Dog source) => tagger.Tag(source.Breed);
    }

    internal sealed class PuppyBreedTagResolver(ITagger tagger) : IMemberResolver<Puppy, string>
    {
        public string Resolve(Puppy source) => tagger.Tag(source.Breed);
    }

    private const string TagPrefix = "tag";

    private static ServiceProvider TaggingServices()
        => new ServiceCollection()
            .AddSingleton<ITagger>(new PrefixTagger(TagPrefix))
            .AddTransient<TitleTagResolver>()
            .AddTransient<BreedTagResolver>()
            .AddTransient<PuppyBreedTagResolver>()
            .BuildServiceProvider();

    [Fact]
    public void Dispatch_StatelessBaseToDerivedWithResolver_Runs()
    {
        using var services = TaggingServices();
        var mapper = ConfigurationFor(p =>
        {
            p.Add<Animal, AnimalDto>().ForMember(d => d.Name, o => o.MapFrom(s => s.Title)).Include<Dog, DogDto>();
            p.Add<Dog, DogDto>().ForMember(d => d.Breed, o => o.MapFrom<BreedTagResolver, string>());
        }).CreateMapper(services);

        var dto = mapper.Map<Animal, AnimalDto>(Rex());

        dto.Should().BeOfType<DogDto>().Which.Breed.Should().Be($"{TagPrefix}:{DogBreed}");
    }

    [Fact]
    public void Dispatch_StatelessBaseToGrandchildWithResolver_Runs()
    {
        using var services = TaggingServices();
        var mapper = ConfigurationFor(p =>
        {
            NamedFromTitle(p);
            p.Add<Dog, DogDto>().Include<Puppy, PuppyDto>();
            p.Add<Puppy, PuppyDto>().ForMember(d => d.Breed, o => o.MapFrom<PuppyBreedTagResolver, string>());
        }).CreateMapper(services);

        var dto = mapper.Map<Animal, AnimalDto>(Pip());

        dto.Should().BeOfType<PuppyDto>().Which.Breed.Should().Be($"{TagPrefix}:{DogBreed}");
    }

    [Fact]
    public void Fallback_BaseMapWithResolver_Runs()
    {
        using var services = TaggingServices();
        var mapper = ConfigurationFor(
            p => p.Add<Animal, AnimalDto>().ForMember(d => d.Name, o => o.MapFrom<TitleTagResolver, string>()))
            .CreateMapper(services);

        mapper.Map<Dog, AnimalDto>(Rex()).Name.Should().Be($"{TagPrefix}:{DogName}");
        mapper.Map<AnimalDto>((object)Rex()).Name.Should().Be($"{TagPrefix}:{DogName}");
    }

    // ── What a build can still say ────────────────────────────────────────────

    public class Creature { public string Title { get; set; } = ""; }
    public class Pet : Creature { public string Breed { get; set; } = ""; }
    public class PetDog : Pet { public string Tricks { get; set; } = ""; }
    public class CreatureDto { public string Name { get; set; } = ""; }
    public class PetDto : CreatureDto { public string Breed { get; set; } = ""; }
    public class PetDogDto : PetDto { public string Tricks { get; set; } = ""; }

    [Fact]
    public void ReverseMap_SwappedLinkSharingDeclaredDerived_BuildsWithoutReverseLink()
    {
        var mapper = MapperFor(p =>
        {
            p.Add<Pet, PetDto>().ReverseMap().Include<PetDog, PetDogDto>();
            p.Add<PetDog, PetDogDto>().ReverseMap();
            p.Add<CreatureDto, Creature>().Include<PetDogDto, PetDog>();
        });

        mapper.Map<PetDto, Pet>(new PetDogDto { Name = DogName }).Should().BeOfType<Pet>(
            "the swapped link would give (PetDogDto, PetDog) a second base, so it is dropped and the reverse map slices");
        mapper.Map<CreatureDto, Creature>(new PetDogDto { Name = DogName }).Should().BeOfType<PetDog>(
            "the declared link dispatches");
    }
}
