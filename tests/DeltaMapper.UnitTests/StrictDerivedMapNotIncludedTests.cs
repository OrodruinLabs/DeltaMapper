using FluentAssertions;
using Xunit;

namespace DeltaMapper.UnitTests;

/// <summary>DerivedMapNotIncluded reports a derived map that no Include or IncludeBase links to its base map.</summary>
public class StrictDerivedMapNotIncludedTests
{
    public interface IAnimal { string Name { get; } }
    public class Animal : IAnimal { public string Name { get; set; } = ""; }
    public class Dog : Animal { public string Breed { get; set; } = ""; }
    public class Puppy : Dog { public int AgeWeeks { get; set; } }
    public class Pup : Dog { }

    public class AnimalDto { public string Name { get; set; } = ""; }
    public class DogDto : AnimalDto { public string Breed { get; set; } = ""; }
    public class PuppyDto : DogDto { public int AgeWeeks { get; set; } }
    public class DogSummaryDto : AnimalDto { }

    public class Stranger { public string Name { get; set; } = ""; }
    public class StrangerDto { public string Name { get; set; } = ""; }

    [Fact]
    public void DerivedMapNotIncluded_UnlinkedDerivedMap_NamesBothPairsAndTheFix()
    {
        var config = TestMappers.ConfigurationFor(maps =>
        {
            maps.Add<Animal, AnimalDto>();
            maps.Add<Dog, DogDto>();
        });

        var act = () => config.AssertConfigurationIsValid(ValidationRules.DerivedMapNotIncluded);

        act.Should().Throw<DeltaMapperException>()
            .WithMessage("*1 error*'Dog' to 'DogDto'*'Animal' to 'AnimalDto'*Include*IncludeBase*");
    }

    [Fact]
    public void DerivedMapNotIncluded_LinkedByIncludeOrIncludeBase_IsNotReported()
    {
        var byInclude = TestMappers.ConfigurationFor(maps =>
        {
            maps.Add<Animal, AnimalDto>().Include<Dog, DogDto>();
            maps.Add<Dog, DogDto>();
        });
        var byIncludeBase = TestMappers.ConfigurationFor(maps =>
        {
            maps.Add<Animal, AnimalDto>();
            maps.Add<Dog, DogDto>().IncludeBase<Animal, AnimalDto>();
        });

        byInclude.Invoking(c => c.AssertConfigurationIsValid(ValidationRules.DerivedMapNotIncluded)).Should().NotThrow();
        byIncludeBase.Invoking(c => c.AssertConfigurationIsValid(ValidationRules.DerivedMapNotIncluded)).Should().NotThrow();
    }

    [Fact]
    public void DerivedMapNotIncluded_GrandchildLinkedThroughItsParent_IsNotReported()
    {
        var config = TestMappers.ConfigurationFor(maps =>
        {
            maps.Add<Animal, AnimalDto>().Include<Dog, DogDto>();
            maps.Add<Dog, DogDto>().Include<Puppy, PuppyDto>();
            maps.Add<Puppy, PuppyDto>();
        });

        var act = () => config.AssertConfigurationIsValid(ValidationRules.DerivedMapNotIncluded);

        act.Should().NotThrow();
    }

    [Fact]
    public void DerivedMapNotIncluded_UnlinkedGrandchild_IsReportedAgainstItsNearestBase()
    {
        var config = TestMappers.ConfigurationFor(maps =>
        {
            maps.Add<Animal, AnimalDto>().Include<Dog, DogDto>();
            maps.Add<Dog, DogDto>();
            maps.Add<Puppy, PuppyDto>();
        });

        var act = () => config.AssertConfigurationIsValid(ValidationRules.DerivedMapNotIncluded);

        act.Should().Throw<DeltaMapperException>().WithMessage("*1 error*'Puppy' to 'PuppyDto'*'Dog' to 'DogDto'*");
    }

    [Fact]
    public void DerivedMapNotIncluded_PairsThatDoNotDeriveInBothTypes_AreNotReported()
    {
        var config = TestMappers.ConfigurationFor(maps =>
        {
            maps.Add<Animal, AnimalDto>();
            maps.Add<Dog, StrangerDto>(MemberList.None);
            maps.Add<Stranger, DogDto>(MemberList.None);
            maps.Add<Animal, DogDto>(MemberList.None);
        });

        var act = () => config.AssertConfigurationIsValid(ValidationRules.DerivedMapNotIncluded);

        act.Should().NotThrow("a link needs a derived source, and a destination that derives or equals the base's");
    }

    [Fact]
    public void DerivedMapNotIncluded_SwappedReverseLinkDroppedAsAmbiguous_ReportsOneErrorForTheSource()
    {
        var config = TestMappers.ConfigurationFor(maps =>
        {
            maps.Add<Animal, AnimalDto>().ReverseMap().Include<Dog, DogDto>().Include<Pup, DogDto>();
            maps.Add<Dog, DogDto>().ReverseMap();
            maps.Add<Pup, DogDto>().ReverseMap();
        });

        var act = () => config.AssertConfigurationIsValid(ValidationRules.DerivedMapNotIncluded);

        act.Should().Throw<DeltaMapperException>()
            .WithMessage("*1 error*'DogDto'*'Dog'*'Pup'*'AnimalDto' to 'Animal'*");
    }

    [Fact]
    public void DerivedMapNotIncluded_DerivedSourceToTheBaseDestination_IsNotReported()
    {
        var config = TestMappers.ConfigurationFor(maps =>
        {
            maps.Add<Animal, AnimalDto>();
            maps.Add<Dog, AnimalDto>();
        });

        var act = () => config.AssertConfigurationIsValid(ValidationRules.DerivedMapNotIncluded);

        act.Should().NotThrow("a link to a base with the same destination would change how Map dispatches");
    }

    [Fact]
    public void DerivedMapNotIncluded_SourceAlreadyLinkedToAnotherDestination_IsNotReported()
    {
        var config = TestMappers.ConfigurationFor(maps =>
        {
            maps.Add<Animal, AnimalDto>().Include<Dog, DogDto>();
            maps.Add<Dog, DogDto>();
            maps.Add<Dog, DogSummaryDto>();
        });

        var act = () => config.AssertConfigurationIsValid(ValidationRules.DerivedMapNotIncluded);

        act.Should().NotThrow("a base map links each source to one destination, so there is nothing to add");
    }

    [Fact]
    public void DerivedMapNotIncluded_TwoUnlinkedDestinationsForOneSource_OneErrorNamingBoth()
    {
        var config = TestMappers.ConfigurationFor(maps =>
        {
            maps.Add<Animal, AnimalDto>();
            maps.Add<Dog, DogDto>();
            maps.Add<Dog, DogSummaryDto>();
        });
        var followed = TestMappers.ConfigurationFor(maps =>
        {
            maps.Add<Animal, AnimalDto>().Include<Dog, DogDto>();
            maps.Add<Dog, DogDto>();
            maps.Add<Dog, DogSummaryDto>();
        });

        var act = () => config.AssertConfigurationIsValid(ValidationRules.DerivedMapNotIncluded);
        var afterTheAdvice = () => followed.AssertConfigurationIsValid(ValidationRules.DerivedMapNotIncluded);

        act.Should().Throw<DeltaMapperException>().WithMessage("*1 error*'Dog'*DogDto*DogSummaryDto*'Animal' to 'AnimalDto'*");
        afterTheAdvice.Should().NotThrow();
    }

    [Fact]
    public void DerivedMapNotIncluded_BasesSharingASource_ReportsTheClosestDestinationInAnyOrder()
    {
        var closestFirst = TestMappers.ConfigurationFor(maps =>
        {
            maps.Add<Animal, DogDto>(MemberList.None);
            maps.Add<Animal, AnimalDto>();
            maps.Add<Dog, PuppyDto>(MemberList.None);
        });
        var closestLast = TestMappers.ConfigurationFor(maps =>
        {
            maps.Add<Animal, AnimalDto>();
            maps.Add<Dog, PuppyDto>(MemberList.None);
            maps.Add<Animal, DogDto>(MemberList.None);
        });

        var first = () => closestFirst.AssertConfigurationIsValid(ValidationRules.DerivedMapNotIncluded);
        var last = () => closestLast.AssertConfigurationIsValid(ValidationRules.DerivedMapNotIncluded);

        first.Should().Throw<DeltaMapperException>().WithMessage("*'Animal' to 'DogDto'*");
        last.Should().Throw<DeltaMapperException>().WithMessage("*'Animal' to 'DogDto'*");
    }

    [Fact]
    public void DerivedMapNotIncluded_InterfaceSourceBase_IsReported()
    {
        var config = TestMappers.ConfigurationFor(maps =>
        {
            maps.Add<IAnimal, AnimalDto>();
            maps.Add<Dog, DogDto>();
        });

        var act = () => config.AssertConfigurationIsValid(ValidationRules.DerivedMapNotIncluded);

        act.Should().Throw<DeltaMapperException>().WithMessage("*1 error*'Dog' to 'DogDto'*'IAnimal' to 'AnimalDto'*");
    }

    [Fact]
    public void DerivedMapNotIncluded_LinkedPastItsNearestRegisteredBase_IsNotReported()
    {
        var config = TestMappers.ConfigurationFor(maps =>
        {
            maps.Add<Animal, AnimalDto>();
            maps.Add<Dog, DogDto>().IncludeBase<Animal, AnimalDto>();
            maps.Add<Puppy, PuppyDto>().IncludeBase<Animal, AnimalDto>();
        });

        var act = () => config.AssertConfigurationIsValid(ValidationRules.DerivedMapNotIncluded);

        act.Should().NotThrow("an IncludeBase to an ancestor is an explicit choice of base");
    }

    [Fact]
    public void Strict_ConfigurationWithAnUnlinkedDerivedMap_StillPasses()
    {
        var config = TestMappers.ConfigurationFor(maps =>
        {
            maps.Add<Animal, AnimalDto>();
            maps.Add<Dog, DogDto>();
        });

        var strict = () => config.AssertConfigurationIsValid(ValidationRules.Strict);
        var plain = () => config.AssertConfigurationIsValid();

        strict.Should().NotThrow("Strict is the 1.4.0 set for all of 1.x");
        plain.Should().NotThrow();
    }
}
