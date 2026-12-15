using FluentAssertions;
using Xunit;
using static DeltaMapper.UnitTests.InheritanceMapTests;
using static DeltaMapper.UnitTests.TestMappers;

namespace DeltaMapper.UnitTests;

/// <summary>Patch reads the destination as the type it holds when its pair links a derived map.</summary>
public class PatchInheritanceTests
{
    private const string OldBreed = "Beagle";
    private const string NewBreed = "Collie";
    private const string DogName = "Rex";

    private static Dog Rex() => new() { Title = DogName, Breed = NewBreed };

    [Fact]
    public void Patch_LinkedPair_DiffsDerivedMembers()
    {
        var mapper = MapperFor(maps =>
        {
            maps.Add<Animal, AnimalDto>().ForMember(d => d.Name, o => o.MapFrom(s => s.Title)).Include<Dog, DogDto>();
            maps.Add<Dog, DogDto>();
        });
        var destination = new DogDto { Name = DogName, Breed = OldBreed };

        var diff = mapper.Patch<Animal, AnimalDto>(Rex(), destination);

        var change = diff.Changes.Should().ContainSingle().Subject;
        change.PropertyName.Should().Be(nameof(DogDto.Breed));
        change.To.Should().Be(NewBreed);
    }

    [Fact]
    public void Patch_UnlinkedPair_DiffsDeclaredMembersAsBefore()
    {
        var mapper = MapperFor(p =>
        {
            p.Add<Animal, AnimalDto>().ForMember(d => d.Name, o => o.MapFrom(s => s.Title));
            p.Add<Dog, DogDto>();
        });
        var destination = new DogDto { Name = "Old", Breed = OldBreed };

        var diff = mapper.Patch<Animal, AnimalDto>(Rex(), destination);

        diff.Changes.Should().ContainSingle().Which.PropertyName.Should().Be(nameof(AnimalDto.Name));
        destination.Breed.Should().Be(OldBreed, "the base map does not touch a derived member");
    }

    [Fact]
    public void Patch_FallbackToLinkedBase_DiffsDerivedMembers()
    {
        var mapper = MapperFor(maps =>
        {
            maps.Add<Animal, AnimalDto>().ForMember(d => d.Name, o => o.MapFrom(s => s.Title)).Include<Dog, DogDto>();
            maps.Add<Dog, DogDto>();
        });
        var destination = new DogDto { Name = DogName, Breed = OldBreed };

        var diff = mapper.Patch<Dog, AnimalDto>(Rex(), destination);

        var change = diff.Changes.Should().ContainSingle().Subject;
        change.PropertyName.Should().Be(nameof(DogDto.Breed));
        change.To.Should().Be(NewBreed);
    }

    [Fact]
    public void Patch_UnlinkedPair_AfterMapWritesDerivedMember_NotInDiff()
    {
        var mapper = MapperFor(maps =>
        {
            maps.Add<Animal, AnimalDto>()
                .ForMember(d => d.Name, o => o.MapFrom(s => s.Title))
                .AfterMap((_, d) => { if (d is DogDto dog) dog.Breed = NewBreed; });
            maps.Add<Dog, DogDto>();
        });
        var destination = new DogDto { Name = DogName, Breed = OldBreed };

        var diff = mapper.Patch<Animal, AnimalDto>(Rex(), destination);

        diff.Changes.Should().BeEmpty("1.4 compared the declared members only, and Name did not change");
        destination.Breed.Should().Be(NewBreed);
    }
}
