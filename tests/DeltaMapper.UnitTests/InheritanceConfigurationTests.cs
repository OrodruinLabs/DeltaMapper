using DeltaMapper.Configuration;
using FluentAssertions;
using Xunit;
using static DeltaMapper.UnitTests.TestMappers;

namespace DeltaMapper.UnitTests;

/// <summary>Include and IncludeBase link a derived map to a base map that lends it its configuration.</summary>
public class InheritanceConfigurationTests
{
    // ── Model ─────────────────────────────────────────────────────────────────

    public class Animal { public string Title { get; set; } = ""; public string? Note { get; set; } }
    public class Dog : Animal { public string Breed { get; set; } = ""; }
    public class Puppy : Dog { public int AgeWeeks { get; set; } }

    public class AnimalDto { public string Name { get; set; } = ""; public string? Note { get; set; } }
    public class DogDto : AnimalDto { public string Breed { get; set; } = ""; }
    public class OtherDogDto : AnimalDto { public string Breed { get; set; } = ""; }
    public class PuppyDto : DogDto { public int AgeWeeks { get; set; } }

    public class CtorAnimalDto
    {
        public CtorAnimalDto(string name) => Name = name;
        public virtual string Name { get; }
    }

    public class CtorDogDto : CtorAnimalDto
    {
        public CtorDogDto(string name, string breed) : base(name) => Breed = breed;
        // Declared here so a projection finds Name on the type it constructs.
        public override string Name => base.Name;
        public string Breed { get; }
    }

    public class Holder<T> : Animal { }

    public class Stranger { public string Title { get; set; } = ""; }
    public class StrangerDto { public string Name { get; set; } = ""; }

    private static Dog Rex() => new() { Title = "Rex", Breed = "Collie", Note = "good" };

    private static Action Build(Action<MapsProfile> maps) => () => ConfigurationFor(maps);

    // ── What a derived map takes ──────────────────────────────────────────────

    [Fact]
    public void IncludeBase_DerivedMapGetsBaseMapFrom()
    {
        var mapper = MapperFor(p =>
        {
            p.Add<Animal, AnimalDto>().ForMember(d => d.Name, o => o.MapFrom(s => s.Title));
            p.Add<Dog, DogDto>().IncludeBase<Animal, AnimalDto>();
        });

        mapper.Map<Dog, DogDto>(Rex()).Name.Should().Be("Rex");
    }

    [Fact]
    public void Include_DerivedMapGetsBaseIgnore()
    {
        var mapper = MapperFor(p =>
        {
            p.Add<Animal, AnimalDto>()
                .ForMember(d => d.Name, o => o.MapFrom(s => s.Title))
                .ForMember(d => d.Note, o => o.Ignore())
                .Include<Dog, DogDto>();
            p.Add<Dog, DogDto>();
        });

        var result = mapper.Map<Dog, DogDto>(Rex());

        result.Note.Should().BeNull("an inherited Ignore applies as if written on the derived map");
        result.Breed.Should().Be("Collie");
    }

    [Fact]
    public void DerivedForMember_BeatsInherited()
    {
        var mapper = MapperFor(p =>
        {
            p.Add<Animal, AnimalDto>().ForMember(d => d.Name, o => o.MapFrom(s => s.Title));
            p.Add<Dog, DogDto>().IncludeBase<Animal, AnimalDto>()
                .ForMember(d => d.Name, o => o.MapFrom(s => s.Breed));
        });

        mapper.Map<Dog, DogDto>(Rex()).Name.Should().Be("Collie");
    }

    [Fact]
    public void ThreeLevelChain_NearestBaseWins()
    {
        var mapper = MapperFor(p =>
        {
            p.Add<Animal, AnimalDto>()
                .ForMember(d => d.Name, o => o.MapFrom(s => s.Title))
                .ForMember(d => d.Note, o => o.Ignore());
            p.Add<Dog, DogDto>().IncludeBase<Animal, AnimalDto>()
                .ForMember(d => d.Name, o => o.MapFrom(s => s.Breed));
            p.Add<Puppy, PuppyDto>().IncludeBase<Dog, DogDto>();
        });

        var result = mapper.Map<Puppy, PuppyDto>(new Puppy { Title = "Bit", Breed = "Pup", Note = "n", AgeWeeks = 8 });

        result.Name.Should().Be("Pup", "the nearest base, Dog, configures Name");
        result.Note.Should().BeNull("Animal's Ignore still reaches two levels down");
        result.AgeWeeks.Should().Be(8);
    }

    [Fact]
    public void InheritedBeforeAfterMap_Run_BaseFirst()
    {
        var runs = new List<string>();
        var mapper = MapperFor(p =>
        {
            p.Add<Animal, AnimalDto>()
                .BeforeMap((s, d) => runs.Add("base before"))
                .AfterMap((s, d) => d.Note = "set by base");
            p.Add<Dog, DogDto>().IncludeBase<Animal, AnimalDto>()
                .BeforeMap((s, d) => runs.Add("derived before"))
                .AfterMap((s, d) => d.Note += " and derived");
        });

        var result = mapper.Map<Dog, DogDto>(Rex());

        runs.Should().Equal("base before", "derived before");
        result.Note.Should().Be("set by base and derived");
    }

    [Fact]
    public void InheritedAfterMap_RunsOnDerivedMapWithoutItsOwn()
    {
        var mapper = MapperFor(p =>
        {
            p.Add<Animal, AnimalDto>().AfterMap((s, d) => d.Note = "set by base").Include<Dog, DogDto>();
            p.Add<Dog, DogDto>();
        });

        mapper.Map<Dog, DogDto>(Rex()).Note.Should().Be("set by base");
    }

    [Fact]
    public void AssertConfigurationIsValid_CountsInheritedMember()
    {
        var unlinked = ConfigurationFor(p =>
        {
            p.Add<Animal, AnimalDto>().ForMember(d => d.Name, o => o.MapFrom(s => s.Title));
            p.Add<Dog, DogDto>();
        });
        var linked = ConfigurationFor(p =>
        {
            p.Add<Animal, AnimalDto>().ForMember(d => d.Name, o => o.MapFrom(s => s.Title));
            p.Add<Dog, DogDto>().IncludeBase<Animal, AnimalDto>();
        });

        ((Action)unlinked.AssertConfigurationIsValid).Should().Throw<DeltaMapperException>().WithMessage("*Unmapped property 'Name'*");
        ((Action)linked.AssertConfigurationIsValid).Should().NotThrow();
    }

    [Fact]
    public void ConstructUsing_IsNotInherited()
    {
        var mapper = MapperFor(p =>
        {
            p.Add<Animal, AnimalDto>().ConstructUsing(s => new AnimalDto { Name = "from factory" });
            p.Add<Dog, DogDto>().IncludeBase<Animal, AnimalDto>();
        });

        mapper.Map<Dog, DogDto>(Rex()).Name.Should().Be("", "the derived map builds DogDto itself");
    }

    [Fact]
    public void DerivedForMember_ReplacesWholeInheritedMember()
    {
        var mapper = MapperFor(p =>
        {
            p.Add<Animal, AnimalDto>().ForMember(d => d.Name, o => o.MapFrom(s => s.Title));
            p.Add<Dog, DogDto>().IncludeBase<Animal, AnimalDto>()
                .ForMember(d => d.Name, o => o.Condition(s => s.Breed != ""));
        });

        mapper.Map<Dog, DogDto>(Rex()).Name.Should().Be("", "the derived ForMember drops the base MapFrom, as one ForMember per member");
    }

    [Fact]
    public void Include_DerivedMapGetsBaseConditionAndNullSubstitute()
    {
        var mapper = MapperFor(p =>
        {
            p.Add<Animal, AnimalDto>()
                .ForMember(d => d.Name, o => { o.MapFrom(s => s.Title); o.Condition(s => s.Title != "skip"); })
                .ForMember(d => d.Note, o => o.NullSubstitute("n/a"))
                .Include<Dog, DogDto>();
            p.Add<Dog, DogDto>();
        });

        var kept = mapper.Map<Dog, DogDto>(Rex());
        var skipped = mapper.Map<Dog, DogDto>(new Dog { Title = "skip", Breed = "Collie" });

        kept.Name.Should().Be("Rex");
        skipped.Name.Should().Be("", "the inherited Condition is false");
        skipped.Note.Should().Be("n/a");
    }

    [Fact]
    public void ProjectTo_DerivedPair_UsesInheritedMapFrom()
    {
        var mapper = MapperFor(p =>
        {
            p.Add<Animal, AnimalDto>().ForMember(d => d.Name, o => o.MapFrom(s => s.Title));
            p.Add<Dog, DogDto>().IncludeBase<Animal, AnimalDto>();
        });

        var projected = mapper.ProjectTo<Dog, DogDto>(new[] { Rex() }.AsQueryable()).Single();

        projected.Name.Should().Be("Rex");
        projected.Breed.Should().Be("Collie");
    }

    [Fact]
    public void InheritedMapFrom_FeedsConstructorParameter()
    {
        var mapper = MapperFor(p =>
        {
            p.Add<Animal, CtorAnimalDto>().ForMember(d => d.Name, o => o.MapFrom(s => s.Title));
            p.Add<Dog, CtorDogDto>().IncludeBase<Animal, CtorAnimalDto>();
        });

        var mapped = mapper.Map<Dog, CtorDogDto>(Rex());
        var projected = mapper.ProjectTo<Dog, CtorDogDto>(new[] { Rex() }.AsQueryable()).Single();

        mapped.Name.Should().Be("Rex");
        projected.Name.Should().Be("Rex");
        projected.Breed.Should().Be("Collie");
    }

    [Fact]
    public void BaseRepeatedForMember_ReportedOnlyForBase()
    {
        var config = ConfigurationFor(p =>
        {
            p.Add<Animal, AnimalDto>()
                .ForMember(d => d.Name, o => o.MapFrom(s => s.Title))
                .ForMember(d => d.Name, o => o.MapFrom(s => s.Note));
            p.Add<Dog, DogDto>().IncludeBase<Animal, AnimalDto>();
        });

        var act = () => config.AssertConfigurationIsValid(ValidationRules.DuplicateMemberConfiguration);

        act.Should().Throw<DeltaMapperException>()
            .Which.Message.Should().Contain("'AnimalDto'").And.NotContain("'DogDto'");
    }

    [Fact]
    public void DerivedRepeatedForMember_ReportedOnTheDerivedMap()
    {
        var config = ConfigurationFor(p =>
        {
            p.Add<Animal, AnimalDto>().ForMember(d => d.Name, o => o.MapFrom(s => s.Title));
            p.Add<Dog, DogDto>().IncludeBase<Animal, AnimalDto>()
                .ForMember(d => d.Name, o => o.MapFrom(s => s.Breed))
                .ForMember(d => d.Name, o => o.MapFrom(s => s.Note));
        });

        var act = () => config.AssertConfigurationIsValid(ValidationRules.DuplicateMemberConfiguration);

        act.Should().Throw<DeltaMapperException>().WithMessage("*'DogDto'*2 ForMember calls*");
    }

    [Fact]
    public void ReplacedDerivedMap_DropsItsIncludeBase()
    {
        var config = ConfigurationFor(p =>
        {
            p.Add<Animal, AnimalDto>().ForMember(d => d.Name, o => o.MapFrom(s => s.Title));
            p.Add<Dog, DogDto>().IncludeBase<Animal, AnimalDto>();
            p.Add<Dog, DogDto>();
        });

        config.CreateMapper().Map<Dog, DogDto>(Rex()).Name.Should().Be("", "the last registration of the pair declares no link");
    }

    [Fact]
    public void ReplacedBaseMap_DropsItsInclude()
    {
        var config = ConfigurationFor(p =>
        {
            p.Add<Animal, AnimalDto>().ForMember(d => d.Name, o => o.MapFrom(s => s.Title)).Include<Dog, DogDto>();
            p.Add<Animal, AnimalDto>().ForMember(d => d.Name, o => o.MapFrom(s => s.Title));
            p.Add<Dog, DogDto>();
        });

        config.CreateMapper().Map<Dog, DogDto>(Rex()).Name.Should().Be("", "the last registration of the base declares no link");
    }

    // ── Rules checked at Build ────────────────────────────────────────────────

    [Fact]
    public void Include_WithoutDerivedCreateMap_FailsBuild()
    {
        Build(p => p.Add<Animal, AnimalDto>().Include<Dog, DogDto>())
            .Should().Throw<DeltaMapperException>()
            .WithMessage("*Dog*DogDto*no CreateMap*generated map cannot inherit the base configuration*");
    }

    [Fact]
    public void BuildError_NamesGenericPairsAsWrittenInCSharp()
    {
        Build(p => p.Add<Animal, AnimalDto>().Include<Holder<Dog>, DogDto>())
            .Should().Throw<DeltaMapperException>().WithMessage("*Holder<Dog> → DogDto*");
    }

    [Fact]
    public void IncludeBase_WithoutBaseCreateMap_FailsBuild()
    {
        Build(p => p.Add<Dog, DogDto>().IncludeBase<Animal, AnimalDto>())
            .Should().Throw<DeltaMapperException>().WithMessage("*Animal*AnimalDto*no CreateMap*");
    }

    [Fact]
    public void IncludeBase_UnrelatedTypes_FailsBuild()
    {
        Build(p =>
        {
            p.Add<Stranger, StrangerDto>();
            p.Add<Dog, DogDto>().IncludeBase<Stranger, StrangerDto>();
        }).Should().Throw<DeltaMapperException>().WithMessage("*Dog*DogDto*Stranger*StrangerDto*derive*");
    }

    [Fact]
    public void LinkFromPairToItself_FailsBuild()
    {
        Build(p => p.Add<Animal, AnimalDto>().IncludeBase<Animal, AnimalDto>())
            .Should().Throw<DeltaMapperException>().WithMessage("*Animal*AnimalDto*itself*");
    }

    [Fact]
    public void TwoLinksSameDerivedSource_FailsBuild()
    {
        Build(p =>
        {
            p.Add<Animal, AnimalDto>().Include<Dog, DogDto>().Include<Dog, OtherDogDto>();
            p.Add<Dog, DogDto>();
            p.Add<Dog, OtherDogDto>();
        }).Should().Throw<DeltaMapperException>().WithMessage("*Dog*DogDto*OtherDogDto*");
    }

    [Fact]
    public void DerivedPairWithTwoBases_FailsBuild()
    {
        Build(p =>
        {
            p.Add<Animal, AnimalDto>();
            p.Add<Dog, DogDto>();
            p.Add<Puppy, PuppyDto>().IncludeBase<Animal, AnimalDto>().IncludeBase<Dog, DogDto>();
        }).Should().Throw<DeltaMapperException>().WithMessage("*Puppy*PuppyDto*more than one base*");
    }

    // ── Links in the plan ─────────────────────────────────────────────────────

    private static IReadOnlyList<(Type Source, Type Destination)> LinksOf<TSrc, TDst>(MapperConfiguration config)
        => config.GetPlan(typeof(TSrc), typeof(TDst))!.Links;

    [Fact]
    public void LinkDeclaredFromBothSides_IsOneLink()
    {
        var mapper = MapperFor(p =>
        {
            p.Add<Animal, AnimalDto>().ForMember(d => d.Name, o => o.MapFrom(s => s.Title)).Include<Dog, DogDto>();
            p.Add<Dog, DogDto>().IncludeBase<Animal, AnimalDto>();
        });

        mapper.Map<Dog, DogDto>(Rex()).Name.Should().Be("Rex", "two statements of one link are not two bases");
    }

    [Fact]
    public void Links_ListNearestDerivedFirst()
    {
        var config = ConfigurationFor(p =>
        {
            p.Add<Animal, AnimalDto>().Include<Dog, DogDto>().Include<Puppy, PuppyDto>();
            p.Add<Dog, DogDto>();
            p.Add<Puppy, PuppyDto>();
        });

        LinksOf<Animal, AnimalDto>(config).Should().Equal(
            (typeof(Puppy), typeof(PuppyDto)), (typeof(Dog), typeof(DogDto)));
    }

    [Fact]
    public void Links_ProfileOrderIndependent()
    {
        MapperConfiguration Configure(bool baseFirst)
        {
            var baseProfile = new MapsProfile(p => p.Add<Animal, AnimalDto>()
                .ForMember(d => d.Name, o => o.MapFrom(s => s.Title)));
            var derivedProfile = new MapsProfile(p => p.Add<Dog, DogDto>().IncludeBase<Animal, AnimalDto>());
            return MapperConfiguration.Create(cfg =>
            {
                if (baseFirst) { cfg.AddProfile(baseProfile); cfg.AddProfile(derivedProfile); }
                else { cfg.AddProfile(derivedProfile); cfg.AddProfile(baseProfile); }
            });
        }

        var baseFirst = Configure(baseFirst: true);
        var derivedFirst = Configure(baseFirst: false);

        LinksOf<Animal, AnimalDto>(derivedFirst).Should().Equal(LinksOf<Animal, AnimalDto>(baseFirst))
            .And.Equal((typeof(Dog), typeof(DogDto)));
        derivedFirst.CreateMapper().Map<Dog, DogDto>(Rex()).Name.Should().Be("Rex");
        baseFirst.CreateMapper().Map<Dog, DogDto>(Rex()).Name.Should().Be("Rex");
    }

    // ── ReverseMap ────────────────────────────────────────────────────────────

    [Fact]
    public void ReverseMap_BothPairsReversed_AddsSwappedLink()
    {
        var config = ConfigurationFor(p =>
        {
            p.Add<Animal, AnimalDto>().ReverseMap().Include<Dog, DogDto>();
            p.Add<Dog, DogDto>().ReverseMap();
        });

        LinksOf<AnimalDto, Animal>(config).Should().Equal((typeof(DogDto), typeof(Dog)));
    }

    [Fact]
    public void ReverseMap_OnlyBaseReversed_NoLink()
    {
        var config = ConfigurationFor(p =>
        {
            p.Add<Animal, AnimalDto>().ReverseMap().Include<Dog, DogDto>();
            p.Add<Dog, DogDto>();
        });

        LinksOf<AnimalDto, Animal>(config).Should().BeEmpty();
    }

    [Fact]
    public void ExplicitReversePair_NoAutomaticLink()
    {
        var config = ConfigurationFor(p =>
        {
            p.Add<Animal, AnimalDto>().ReverseMap().Include<Dog, DogDto>();
            p.Add<Dog, DogDto>().ReverseMap();
            p.Add<DogDto, Dog>();
        });

        LinksOf<AnimalDto, Animal>(config).Should().BeEmpty("an explicit reverse map declares its own links");
    }

    [Fact]
    public void ReverseMap_AmbiguousSwappedLinks_BuildsWithoutReverseLink()
    {
        var config = ConfigurationFor(p =>
        {
            p.Add<Animal, AnimalDto>().ReverseMap().Include<Dog, DogDto>().Include<Puppy, DogDto>();
            p.Add<Dog, DogDto>().ReverseMap();
            p.Add<Puppy, DogDto>().ReverseMap();
        });

        LinksOf<Animal, AnimalDto>(config).Should().HaveCount(2, "the forward links are valid");
        LinksOf<AnimalDto, Animal>(config).Should().BeEmpty("the swap would send DogDto to two destinations");
    }
}
