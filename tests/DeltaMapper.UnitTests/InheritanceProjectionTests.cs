using System.Linq.Expressions;
using DeltaMapper.Configuration;
using FluentAssertions;
using Xunit;
using static DeltaMapper.UnitTests.TestMappers;

namespace DeltaMapper.UnitTests;

/// <summary>A projection of a base map tests the source type and builds the linked derived destination.</summary>
public class InheritanceProjectionTests
{
    // ── Model ─────────────────────────────────────────────────────────────────

    public class Animal { public string Title { get; set; } = ""; public string? Note { get; set; } }
    public class Dog : Animal { public string Breed { get; set; } = ""; }
    public class Puppy : Dog { public int AgeWeeks { get; set; } }
    public class Cat : Animal { public int Lives { get; set; } }
    public class Kitten : Cat { }

    public class AnimalDto { public string Name { get; set; } = ""; public string? Note { get; set; } }
    public class DogDto : AnimalDto { public string Breed { get; set; } = ""; }
    public class PuppyDto : DogDto { public int AgeWeeks { get; set; } }
    public class CatDto : AnimalDto { public int Lives { get; set; } }

    public class Pet { public string Title { get; set; } = ""; }
    public class Hound : Pet { public List<Hound> Litter { get; set; } = []; }
    public class HoundPup : Hound { }

    public class PetDto { public string Title { get; set; } = ""; }
    public class HoundDto : PetDto { public List<HoundDto> Litter { get; set; } = []; }
    public class HoundPupDto : HoundDto { }

    public class Kennel { public Animal? Resident { get; set; } public List<Animal> Guests { get; set; } = []; }
    public class KennelDto { public AnimalDto? Resident { get; set; } public List<AnimalDto> Guests { get; set; } = []; }

    public class CtorAnimalDto
    {
        public CtorAnimalDto(string name) => Name = name;
        public string Name { get; }
    }

    public class CtorDogDto : CtorAnimalDto
    {
        public CtorDogDto(string name, string breed) : base(name) => Breed = breed;
        public string Breed { get; }
    }

    private static void Animals(MapsProfile p)
    {
        p.Add<Animal, AnimalDto>().ForMember(d => d.Name, o => o.MapFrom(s => s.Title))
            .Include<Dog, DogDto>().Include<Cat, CatDto>();
        p.Add<Dog, DogDto>().Include<Puppy, PuppyDto>();
        p.Add<Puppy, PuppyDto>();
        p.Add<Cat, CatDto>();
    }

    private static IQueryable<Animal> Mixed() => new Animal[]
    {
        new() { Title = "Generic" },
        new Dog { Title = "Rex", Breed = "Collie" },
        new Puppy { Title = "Bit", Breed = "Pup", AgeWeeks = 8 },
        new Cat { Title = "Tom", Lives = 9 },
    }.AsQueryable();

    // ── Results ───────────────────────────────────────────────────────────────

    [Fact]
    public void ProjectTo_InMemory_MostDerivedFirst()
    {
        var result = MapperFor(Animals).ProjectTo<Animal, AnimalDto>(Mixed()).ToList();

        result.Select(dto => dto.GetType()).Should().Equal(typeof(AnimalDto), typeof(DogDto), typeof(PuppyDto), typeof(CatDto));
        result.Select(dto => dto.Name).Should().Equal("Generic", "Rex", "Bit", "Tom");
        ((PuppyDto)result[2]).AgeWeeks.Should().Be(8);
        ((PuppyDto)result[2]).Breed.Should().Be("Pup");
        ((CatDto)result[3]).Lives.Should().Be(9);
    }

    [Fact]
    public void ProjectTo_FlatIncludes_MostDerivedFirst()
    {
        var mapper = MapperFor(p =>
        {
            p.Add<Animal, AnimalDto>().ForMember(d => d.Name, o => o.MapFrom(s => s.Title))
                .Include<Dog, DogDto>().Include<Puppy, PuppyDto>();
            p.Add<Dog, DogDto>();
            p.Add<Puppy, PuppyDto>();
        });

        var result = mapper.ProjectTo<Animal, AnimalDto>(Mixed()).ToList();

        result.Select(dto => dto.GetType()).Should().Equal(typeof(AnimalDto), typeof(DogDto), typeof(PuppyDto), typeof(AnimalDto));
    }

    [Fact]
    public void ProjectTo_InheritedSelfReference_LeftOutInEveryArm()
    {
        var mapper = MapperFor(p =>
        {
            p.Add<Pet, PetDto>().Include<Hound, HoundDto>();
            p.Add<Hound, HoundDto>().Include<HoundPup, HoundPupDto>();
            p.Add<HoundPup, HoundPupDto>();
        });
        var pets = new Pet[]
        {
            new Hound { Litter = [new Hound()] },
            new HoundPup { Litter = [new Hound()] },
        }.AsQueryable();

        var result = mapper.ProjectTo<Pet, PetDto>(pets).ToList();

        result.Select(dto => dto.GetType()).Should().Equal(typeof(HoundDto), typeof(HoundPupDto));
        result.Cast<HoundDto>().Select(dto => dto.Litter).Should().OnlyContain(litter => litter.Count == 0);
    }

    [Fact]
    public void ProjectTo_DerivedWithoutLink_UsesNearestLinked()
    {
        var result = MapperFor(Animals).ProjectTo<Animal, AnimalDto>(new Animal[] { new Kitten { Title = "Kit", Lives = 8 } }.AsQueryable()).Single();

        result.Should().BeOfType<CatDto>().Which.Lives.Should().Be(8);
    }

    [Fact]
    public void ProjectTo_DerivedMap_InheritsBaseConfiguration()
    {
        var result = MapperFor(Animals).ProjectTo<Animal, AnimalDto>(Mixed()).OfType<DogDto>().First();

        result.Name.Should().Be("Rex", "the Dog arm takes Animal's MapFrom for Name");
    }

    [Fact]
    public void ProjectTo_NestedMembers_Dispatch()
    {
        var kennels = new[]
        {
            new Kennel { Resident = new Dog { Title = "Rex", Breed = "Collie" }, Guests = [new Cat { Title = "Tom", Lives = 9 }, new Animal { Title = "Generic" }] },
            new Kennel(),
        }.AsQueryable();
        var mapper = MapperFor(p =>
        {
            Animals(p);
            p.Add<Kennel, KennelDto>();
        });

        var result = mapper.ProjectTo<Kennel, KennelDto>(kennels).ToList();

        result[0].Resident.Should().BeOfType<DogDto>();
        result[0].Guests.Select(g => g.GetType()).Should().Equal(typeof(CatDto), typeof(AnimalDto));
        result[1].Resident.Should().BeNull();
    }

    [Fact]
    public void ProjectTo_PairWithoutLinks_BuildsNoTypeTest()
    {
        var config = ConfigurationFor(p =>
        {
            p.Add<Animal, AnimalDto>().ForMember(d => d.Name, o => o.MapFrom(s => s.Title));
            p.Add<Dog, DogDto>();
        });

        var projection = config.GetProjection<Animal, AnimalDto>();

        TypeTests(projection).Should().BeEmpty("an unlinked derived map stays a separate map, as in 1.4.0");
    }

    [Fact]
    public void ProjectTo_ConstructorParameterBackedByBasePropertyOfDestination_Builds()
    {
        var mapper = MapperFor(p => p.Add<Dog, CtorDogDto>().ForMember(d => d.Name, o => o.MapFrom(s => s.Title)));
        var dogs = new[] { new Dog { Title = "Rex", Breed = "Collie" } }.AsQueryable();

        var result = mapper.ProjectTo<Dog, CtorDogDto>(dogs).Single();

        result.Name.Should().Be("Rex");
        result.Breed.Should().Be("Collie");
    }

    // ── The expression ────────────────────────────────────────────────────────

    [Fact]
    public void GetProjection_HasTypeIsChain()
    {
        var projection = ConfigurationFor(Animals).GetProjection<Animal, AnimalDto>();

        var tests = TypeTests(projection);
        tests.Should().Contain([typeof(Puppy), typeof(Dog), typeof(Cat)]);
        tests.Should().HaveCount(3);
        tests.IndexOf(typeof(Puppy)).Should().BeLessThan(tests.IndexOf(typeof(Dog)), "a Puppy is also a Dog and must reach its own map");
    }

    // ── Refusals ──────────────────────────────────────────────────────────────

    [Fact]
    public void GetProjection_LinkedDerivedMapWithCondition_IsRefusedByName()
    {
        var config = ConfigurationFor(p =>
        {
            p.Add<Animal, AnimalDto>().Include<Dog, DogDto>();
            p.Add<Dog, DogDto>().ForMember(d => d.Breed, o => o.Condition(s => s.Breed != ""));
        });

        var act = () => config.GetProjection<Animal, AnimalDto>();

        act.Should().Throw<DeltaMapperException>().WithMessage("*Condition()*'Breed'*Dog*DogDto*");
    }

    // ── Helpers ───────────────────────────────────────────────────────────────

    /// <summary>The types the projection tests the source against, in the order the chain asks.</summary>
    private static List<Type> TypeTests(LambdaExpression projection)
    {
        var finder = new TypeTestFinder();
        finder.Visit(projection);
        return finder.Types;
    }

    private sealed class TypeTestFinder : ExpressionVisitor
    {
        public List<Type> Types { get; } = [];

        protected override Expression VisitTypeBinary(TypeBinaryExpression node)
        {
            Types.Add(node.TypeOperand);
            return base.VisitTypeBinary(node);
        }
    }
}
