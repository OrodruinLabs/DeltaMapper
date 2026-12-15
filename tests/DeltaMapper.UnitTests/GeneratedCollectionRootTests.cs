using DeltaMapper.Runtime;
using FluentAssertions;
using Xunit;

namespace DeltaMapper.UnitTests;

/// <summary>A generated-pair collection root maps the same with or without a runtime map configured.</summary>
[Collection(TestCollections.SharedStatics)]
public class GeneratedCollectionRootTests : IDisposable
{
    public class Crate { public int Id { get; set; } }

    public class CrateDto { public int Id { get; set; } }

    public class Pallet { public int Id { get; set; } }

    public struct PalletTag { public int Id { get; set; } }

    public class Unmapped { public int Id { get; set; } }

    public class Animal;

    public class Dog : Animal;

    public class AnimalDto { public string Kind { get; set; } = ""; }

    public interface IShape;

    public class Circle : IShape;

    public class ShapeDto { public string Kind { get; set; } = ""; }

    public interface IMarker;

    public class Marked : IMarker;

    public class MarkerDto { public string Kind { get; set; } = ""; }

    public GeneratedCollectionRootTests()
    {
        GeneratedMapRegistry.Clear();
        GeneratedMapRegistry.RegisterFactory<Crate, CrateDto>(crate => new CrateDto { Id = crate.Id });
        GeneratedMapRegistry.RegisterFactory<Pallet, PalletTag>(pallet => new PalletTag { Id = pallet.Id });
        GeneratedMapRegistry.RegisterFactory<Animal, AnimalDto>(_ => new AnimalDto { Kind = "animal" });
        GeneratedMapRegistry.RegisterFactory<Dog, AnimalDto>(_ => new AnimalDto { Kind = "dog" });
        GeneratedMapRegistry.RegisterFactory<IShape, ShapeDto>(_ => new ShapeDto { Kind = "shape" });
        GeneratedMapRegistry.RegisterFactory<Marked, MarkerDto>(_ => new MarkerDto { Kind = "marked" });
    }

    public void Dispose() => GeneratedMapRegistry.Clear();

    private static IMapper MapperWith(bool unrelatedProfile)
        => MapperConfiguration.Create(builder =>
        {
            if (unrelatedProfile)
                builder.AddProfile<UnrelatedProfile>();
            else
                builder.UseGeneratedMaps();
        }).CreateMapper();

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ListArrayAndInterfaceRoots_MapEveryElementInOrder(bool unrelatedProfile)
    {
        var mapper = MapperWith(unrelatedProfile);
        object crates = new List<Crate> { new() { Id = 1 }, new() { Id = 2 } };

        mapper.Map<List<CrateDto>>(crates).Select(c => c.Id).Should().Equal(1, 2);
        mapper.Map<CrateDto[]>(crates).Select(c => c.Id).Should().Equal(1, 2);
        mapper.Map<IReadOnlyList<CrateDto>>(crates).Select(c => c.Id).Should().Equal(1, 2);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AStructDestinationElement_IsBuiltIntoAListAndAnArray(bool unrelatedProfile)
    {
        var mapper = MapperWith(unrelatedProfile);
        object pallets = new[] { new Pallet { Id = 5 }, new Pallet { Id = 6 } };

        mapper.Map<List<PalletTag>>(pallets).Select(t => t.Id).Should().Equal(5, 6);
        mapper.Map<PalletTag[]>(pallets).Select(t => t.Id).Should().Equal(5, 6);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ADerivedElementInABaseList_RunsTheBaseMap(bool unrelatedProfile)
    {
        var mapper = MapperWith(unrelatedProfile);
        object animals = new List<Animal> { new Dog() };

        mapper.Map<List<AnimalDto>>(animals).Select(a => a.Kind).Should().Equal("animal");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AnInterfaceElementWithItsOwnPair_RunsThatPair(bool unrelatedProfile)
    {
        var mapper = MapperWith(unrelatedProfile);
        object shapes = new List<IShape> { new Circle() };

        mapper.Map<List<ShapeDto>>(shapes).Select(s => s.Kind).Should().Equal("shape");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AnInterfaceElementWithNoPairOfItsOwn_LeavesTheRootUnmapped(bool unrelatedProfile)
    {
        var mapper = MapperWith(unrelatedProfile);
        object markers = new List<IMarker> { new Marked() };

        var act = () => mapper.Map<List<MarkerDto>>(markers);

        act.Should().Throw<DeltaMapperException>();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AnObjectElementList_LeavesTheRootUnmapped(bool unrelatedProfile)
    {
        var mapper = MapperWith(unrelatedProfile);
        object mixed = new List<object> { new Crate { Id = 1 } };

        var act = () => mapper.Map<List<CrateDto>>(mixed);

        act.Should().Throw<DeltaMapperException>();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ANullElement_IsRejected_ForADestinationThatCannotBeNull(bool unrelatedProfile)
    {
        var mapper = MapperWith(unrelatedProfile);
        object crates = new List<Crate?> { new() { Id = 1 }, null };

        var act = () => mapper.Map<List<CrateDto>>(crates);

        act.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void ANullableStructDestinationElement_NeedsARuntimeMapInTheConfiguration()
    {
        object pallets = new List<Pallet> { new() { Id = 5 } };

        var generatedOnly = () => MapperWith(unrelatedProfile: false).Map<List<PalletTag?>>(pallets);

        generatedOnly.Should().Throw<DeltaMapperException>();
        MapperWith(unrelatedProfile: true).Map<List<PalletTag?>>(pallets).Select(t => t!.Value.Id).Should().Equal(5);
    }

    [Fact]
    public void AnIteratorSource_NeedsARuntimeMapInTheConfiguration()
    {
        object crates = new List<Crate> { new() { Id = 3 } }.Select(c => new Crate { Id = c.Id });

        var generatedOnly = () => MapperWith(unrelatedProfile: false).Map<List<CrateDto>>(crates);

        generatedOnly.Should().Throw<DeltaMapperException>();
        MapperWith(unrelatedProfile: true).Map<List<CrateDto>>(crates).Select(c => c.Id).Should().Equal(3);
    }

    [Fact]
    public void AFilteredIteratorSource_MapsFromGeneratedPairsAlone()
    {
        object crates = new List<Crate> { new() { Id = 3 }, new() { Id = 4 } }.Where(c => c.Id == 3);

        MapperWith(unrelatedProfile: false).Map<List<CrateDto>>(crates).Select(c => c.Id).Should().Equal(3);
    }

    private sealed class UnrelatedProfile : Profile
    {
        public UnrelatedProfile() => CreateMap<Unmapped, Unmapped>();
    }
}
