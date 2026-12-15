using FluentAssertions;
using Xunit;
using static DeltaMapper.UnitTests.TestMappers;

namespace DeltaMapper.UnitTests;

/// <summary>Where the null-skipping setting comes from: the map, its base map, a reverse map, the builder.</summary>
public class SkipNullSourceMembersInheritanceTests
{
    public class PetForm { public string? Name { get; set; } }
    public class DogForm : PetForm { public string? Breed { get; set; } }
    public class PetCard { public string? Name { get; set; } = "old"; }
    public class DogCard : PetCard { public string? Breed { get; set; } = "old breed"; }

    private static IMapper PetMapper(
        Action<IMappingExpression<DogForm, DogCard>>? derived = null, bool global = false, bool baseSkips = true)
        => ConfigurationFor(
            p =>
            {
                p.Add<PetForm, PetCard>().SkipNullSourceMembers(baseSkips).Include<DogForm, DogCard>();
                var dog = p.Add<DogForm, DogCard>();
                derived?.Invoke(dog);
            },
            global ? cfg => cfg.SkipNullSourceMembers() : null).CreateMapper();

    [Fact]
    public void Map_DerivedMapWithNoSetting_TakesItFromItsBaseMap()
    {
        var result = PetMapper().Map(new DogForm(), new DogCard());

        result.Name.Should().Be("old");
        result.Breed.Should().Be("old breed", "the derived map's own members skip too");
    }

    [Fact]
    public void Map_DerivedMapWithItsOwnSetting_KeepsIt()
    {
        var result = PetMapper(dog => dog.SkipNullSourceMembers(false)).Map(new DogForm(), new DogCard());

        result.Name.Should().BeNull();
        result.Breed.Should().BeNull();
    }

    public class PuppyForm : DogForm { public string? Toy { get; set; } }
    public class PuppyCard : DogCard { public string? Toy { get; set; } = "old toy"; }

    [Fact]
    public void Map_DerivedMapUnderTheGlobalSetting_TakesItsBaseMapsFalse()
    {
        var result = PetMapper(global: true, baseSkips: false).Map(new DogForm(), new DogCard());

        result.Name.Should().BeNull("the base map opts out, and the derived map follows it, not the global setting");
        result.Breed.Should().BeNull();
    }

    [Fact]
    public void Map_ThreeLevelChain_TakesTheNearestBaseSetting()
    {
        var mapper = ConfigurationFor(p =>
        {
            p.Add<PetForm, PetCard>().SkipNullSourceMembers().Include<DogForm, DogCard>();
            p.Add<DogForm, DogCard>().SkipNullSourceMembers(false).Include<PuppyForm, PuppyCard>();
            p.Add<PuppyForm, PuppyCard>();
        }).CreateMapper();

        var result = mapper.Map(new PuppyForm(), new PuppyCard());

        result.Name.Should().BeNull("the nearest base, DogForm's map, does not skip");
        result.Toy.Should().BeNull();
    }

    public class Left { public string? Name { get; set; } = "left"; }
    public class Right { public string? Name { get; set; } = "right"; }

    [Theory]
    [InlineData(false, null)]
    [InlineData(true, "left")]
    public void Map_ConventionReverseMap_TakesOnlyTheGlobalSetting(bool global, string? expected)
    {
        var mapper = ConfigurationFor(
            p => p.Add<Left, Right>().SkipNullSourceMembers().ReverseMap(),
            global ? cfg => cfg.SkipNullSourceMembers() : null).CreateMapper();

        var forward = mapper.Map(new Left { Name = null }, new Right());
        var reversed = mapper.Map(new Right { Name = null }, new Left());

        forward.Name.Should().Be("right", "the forward map set it");
        reversed.Name.Should().Be(expected);
    }
}
