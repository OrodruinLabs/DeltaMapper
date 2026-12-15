using DeltaMapper.Runtime;
using FluentAssertions;
using Xunit;

namespace DeltaMapper.UnitTests;

/// <summary>MissingNestedMaps reports a configuration exactly when Map throws for the source it names.</summary>
[Collection(TestCollections.SharedStatics)]
public class StrictMissingNestedMapsParityTests : IDisposable
{
    public class Leaf { public int Value { get; set; } }
    public class LeafDto { public int Value { get; set; } }
    public class Holder { public Leaf Leaf { get; set; } = new(); }
    public class HolderDto { public LeafDto Leaf { get; set; } = new(); }
    public class Bag { public List<Leaf> Leaves { get; set; } = []; }
    public class BagDto { public List<LeafDto> Leaves { get; set; } = []; }
    public class Words { public List<string> Items { get; set; } = []; }
    public class WordsDto { public List<string> Items { get; set; } = []; }
    public class Numbers { public List<int> Items { get; set; } = []; }
    public class LongNumbers { public List<long> Items { get; set; } = []; }
    public class ByLeaf { public Dictionary<Leaf, string> Entries { get; set; } = []; }
    public class ByLeafDto { public Dictionary<LeafDto, string> Entries { get; set; } = []; }
    public class OfLeaf { public Dictionary<string, Leaf> Entries { get; set; } = []; }
    public class OfLeafDto { public Dictionary<string, LeafDto> Entries { get; set; } = []; }

    public class Pet { public string Title { get; set; } = ""; }
    public class Terrier : Pet { }
    public class PetDto { public string Name { get; set; } = ""; }
    public class Kennel { public Terrier Resident { get; set; } = new(); public List<Terrier> Residents { get; set; } = []; }
    public class KennelDto { public PetDto Resident { get; set; } = new(); public List<PetDto> Residents { get; set; } = []; }

    public interface IShape { double Area { get; } }
    public class Circle : IShape { public double Area { get; set; } }
    public class ShapeDto { public double Area { get; set; } }
    public class Canvas { public IShape Shape { get; set; } = new Circle(); public List<IShape> Shapes { get; set; } = []; }
    public class CanvasDto { public ShapeDto Shape { get; set; } = new(); public List<ShapeDto> Shapes { get; set; } = []; }
    public class ShapeKeys { public Dictionary<IShape, string> Entries { get; set; } = []; }
    public class ShapeKeysDto { public Dictionary<ShapeDto, string> Entries { get; set; } = []; }
    public class Gallery { public List<Circle> Items { get; set; } = []; }
    public class GalleryView { public List<IShape> Items { get; set; } = []; }

    private sealed record ParityCase(bool Reported, Func<MapperConfiguration> Build, Func<IMapper, object?> Run);

    private static Func<IMapper, object?> MapTo(object source, Type destination)
        => mapper => mapper.Map(source, source.GetType(), destination);

    private static readonly Dictionary<string, ParityCase> Cases = new()
    {
        ["nested class, no map"] = new(true,
            () => TestMappers.ConfigurationFor(maps => maps.Add<Holder, HolderDto>()), MapTo(new Holder(), typeof(HolderDto))),
        ["nested class, compiled map"] = new(false,
            () => TestMappers.ConfigurationFor(maps =>
            {
                maps.Add<Holder, HolderDto>();
                maps.Add<Leaf, LeafDto>();
            }),
            MapTo(new Holder(), typeof(HolderDto))),
        ["nested class, generated map only"] = new(false,
            () =>
            {
                GeneratedMapRegistry.Register<Leaf, LeafDto>((source, destination) => destination.Value = source.Value);
                return TestMappers.ConfigurationFor(maps => maps.Add<Holder, HolderDto>());
            },
            MapTo(new Holder(), typeof(HolderDto))),
        ["collection element, no map"] = new(true,
            () => TestMappers.ConfigurationFor(maps => maps.Add<Bag, BagDto>()), MapTo(new Bag { Leaves = [new Leaf()] }, typeof(BagDto))),
        ["collection element, compiled map"] = new(false,
            () => TestMappers.ConfigurationFor(maps =>
            {
                maps.Add<Bag, BagDto>();
                maps.Add<Leaf, LeafDto>();
            }),
            MapTo(new Bag { Leaves = [new Leaf()] }, typeof(BagDto))),
        ["collection of copied strings"] = new(false,
            () => TestMappers.ConfigurationFor(maps => maps.Add<Words, WordsDto>()), MapTo(new Words { Items = ["a"] }, typeof(WordsDto))),
        ["collection of derived to base elements"] = new(false,
            () => TestMappers.ConfigurationFor(maps => maps.Add<Gallery, GalleryView>()),
            MapTo(new Gallery { Items = [new Circle()] }, typeof(GalleryView))),
        ["nested derived class, map of its base"] = new(false,
            () => TestMappers.ConfigurationFor(maps =>
            {
                maps.Add<Kennel, KennelDto>().ForMember(d => d.Residents, o => o.Ignore());
                maps.Add<Pet, PetDto>().ForMember(d => d.Name, o => o.MapFrom(s => s.Title));
            }),
            MapTo(new Kennel(), typeof(KennelDto))),
        ["collection of derived elements, map of their base"] = new(false,
            () => TestMappers.ConfigurationFor(maps =>
            {
                maps.Add<Kennel, KennelDto>().ForMember(d => d.Resident, o => o.Ignore());
                maps.Add<Pet, PetDto>().ForMember(d => d.Name, o => o.MapFrom(s => s.Title));
            }),
            MapTo(new Kennel { Residents = [new Terrier()] }, typeof(KennelDto))),
        ["collection of ints to longs"] = new(true,
            () => TestMappers.ConfigurationFor(maps => maps.Add<Numbers, LongNumbers>()),
            MapTo(new Numbers { Items = [1] }, typeof(LongNumbers))),
        ["dictionary value, no map"] = new(true,
            () => TestMappers.ConfigurationFor(maps => maps.Add<OfLeaf, OfLeafDto>()),
            MapTo(new OfLeaf { Entries = { ["a"] = new Leaf() } }, typeof(OfLeafDto))),
        ["dictionary key, no map"] = new(true,
            () => TestMappers.ConfigurationFor(maps => maps.Add<ByLeaf, ByLeafDto>()),
            MapTo(new ByLeaf { Entries = { [new Leaf()] = "a" } }, typeof(ByLeafDto))),
        ["dictionary key, compiled map"] = new(false,
            () => TestMappers.ConfigurationFor(maps =>
            {
                maps.Add<ByLeaf, ByLeafDto>();
                maps.Add<Leaf, LeafDto>();
            }),
            MapTo(new ByLeaf { Entries = { [new Leaf()] = "a" } }, typeof(ByLeafDto))),
        ["dictionary key, generated map only"] = new(false,
            () =>
            {
                GeneratedMapRegistry.Register<Leaf, LeafDto>((source, destination) => destination.Value = source.Value);
                return TestMappers.ConfigurationFor(maps => maps.Add<ByLeaf, ByLeafDto>());
            },
            MapTo(new ByLeaf { Entries = { [new Leaf()] = "a" } }, typeof(ByLeafDto))),
        ["dictionary interface key, instance map only"] = new(true,
            () => TestMappers.ConfigurationFor(maps =>
            {
                maps.Add<ShapeKeys, ShapeKeysDto>();
                maps.Add<Circle, ShapeDto>();
            }),
            MapTo(new ShapeKeys { Entries = { [new Circle()] = "a" } }, typeof(ShapeKeysDto))),
        ["interface members, instance maps"] = new(false,
            () => TestMappers.ConfigurationFor(maps =>
            {
                maps.Add<Canvas, CanvasDto>();
                maps.Add<Circle, ShapeDto>();
            }),
            MapTo(new Canvas { Shapes = [new Circle()] }, typeof(CanvasDto))),
        ["interface members, map of the interface"] = new(false,
            () => TestMappers.ConfigurationFor(maps =>
            {
                maps.Add<Canvas, CanvasDto>();
                maps.Add<IShape, ShapeDto>();
            }),
            MapTo(new Canvas { Shapes = [new Circle()] }, typeof(CanvasDto))),
        ["interface member, no instance map"] = new(false,
            () => TestMappers.ConfigurationFor(maps => maps.Add<Canvas, CanvasDto>(MemberList.None).ForMember(d => d.Shapes, o => o.Ignore())),
            MapTo(new Canvas(), typeof(CanvasDto))),
        ["top-level list, compiled element map"] = new(false,
            () => TestMappers.ConfigurationFor(maps => maps.Add<Leaf, LeafDto>()),
            mapper => mapper.Map<List<LeafDto>>(new List<Leaf> { new() })),
        ["interface elements, no class map"] = new(true,
            () => TestMappers.ConfigurationFor(maps => maps.Add<Canvas, CanvasDto>().ForMember(d => d.Shape, o => o.Ignore())),
            MapTo(new Canvas { Shapes = [new Circle()] }, typeof(CanvasDto))),
        ["interface elements, generated interface map"] = new(false,
            () =>
            {
                GeneratedMapRegistry.Register<IShape, ShapeDto>((source, destination) => destination.Area = source.Area);
                return TestMappers.ConfigurationFor(maps => maps.Add<Canvas, CanvasDto>().ForMember(d => d.Shape, o => o.Ignore()));
            },
            MapTo(new Canvas { Shapes = [new Circle()] }, typeof(CanvasDto))),
    };

    public static TheoryData<string> CaseNames => new(Cases.Keys);

    public StrictMissingNestedMapsParityTests() => GeneratedMapRegistry.Clear();

    public void Dispose() => GeneratedMapRegistry.Clear();

    [Theory]
    [MemberData(nameof(CaseNames))]
    public void MissingNestedMaps_ReportsAConfigurationExactlyWhenMapThrowsForIt(string name)
    {
        var parity = Cases[name];
        var config = parity.Build();

        var rule = () => config.AssertConfigurationIsValid(ValidationRules.MissingNestedMaps);
        var map = () => parity.Run(config.CreateMapper());

        if (parity.Reported)
        {
            rule.Should().Throw<DeltaMapperException>();
            map.Should().Throw<DeltaMapperException>().WithMessage("No mapping registered*");
        }
        else
        {
            rule.Should().NotThrow();
            map.Should().NotThrow();
        }
    }
}
