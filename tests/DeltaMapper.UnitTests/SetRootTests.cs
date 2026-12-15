using DeltaMapper.Runtime;
using FluentAssertions;
using Xunit;
using static DeltaMapper.UnitTests.TestMappers;

namespace DeltaMapper.UnitTests;

/// <summary>A root collection maps into a HashSet, an ISet or an IReadOnlySet by the element pair's map.</summary>
[Collection(TestCollections.SharedStatics)]
public class SetRootTests : IDisposable
{
    public class Crate { public int Id { get; set; } }

    public class CrateDto { public int Id { get; set; } }

    public record CrateTag(int Id);

    public class Pallet { public int Id { get; set; } }

    public class Unmapped { public int Id { get; set; } }

    public struct PalletTag { public int Id { get; set; } }

    public SetRootTests()
    {
        GeneratedMapRegistry.Clear();
        GeneratedMapRegistry.RegisterFactory<Pallet, PalletTag>(pallet => new PalletTag { Id = pallet.Id });
    }

    public void Dispose() => GeneratedMapRegistry.Clear();

    private static IMapper RuntimeMapper(Action<MapsProfile>? more = null)
        => MapperFor(maps =>
        {
            maps.Add<Crate, CrateDto>();
            maps.Add<Crate, CrateTag>();
            more?.Invoke(maps);
        });

    private static List<Crate> Crates(params int[] ids) => [.. ids.Select(id => new Crate { Id = id })];

    [Fact]
    public void Map_builds_each_set_type_from_a_list_an_array_and_another_set()
    {
        var mapper = RuntimeMapper();
        object list = Crates(1, 2);

        mapper.Map<HashSet<CrateDto>>(list).Select(c => c.Id).Should().BeEquivalentTo([1, 2]);
        mapper.Map<ISet<CrateDto>>(list).Should().BeOfType<HashSet<CrateDto>>().Which.Should().HaveCount(2);
        mapper.Map<IReadOnlySet<CrateDto>>(Crates(1, 2).ToArray()).Should().BeOfType<HashSet<CrateDto>>().Which.Should().HaveCount(2);
        mapper.Map<HashSet<CrateDto>>(new HashSet<Crate>(Crates(3))).Select(c => c.Id).Should().Equal(3);
    }

    [Fact]
    public void Map_collapses_mapped_elements_that_are_equal()
    {
        RuntimeMapper().Map<HashSet<CrateTag>>(Crates(1, 1, 2)).Should().BeEquivalentTo([new CrateTag(1), new CrateTag(2)]);
    }

    [Fact]
    public void Map_gives_an_empty_set_for_an_empty_collection()
    {
        RuntimeMapper().Map<HashSet<CrateDto>>(new List<Crate>()).Should().BeEmpty();
    }

    [Fact]
    public void Map_rejects_a_null_element_by_the_name_of_the_source()
    {
        var act = () => RuntimeMapper().Map<HashSet<CrateDto>>(new List<Crate?> { null });

        act.Should().Throw<ArgumentNullException>().Which.ParamName.Should().Be("source");
    }

    [Fact]
    public void Map_gives_a_registered_map_of_the_root_pair_priority_over_the_elements()
    {
        var mapper = RuntimeMapper(maps => maps.Add<List<Crate>, HashSet<CrateDto>>()
            .ConstructUsing(_ => [new CrateDto { Id = -1 }]));

        mapper.Map<HashSet<CrateDto>>(Crates(1, 2)).Select(c => c.Id).Should().Equal(-1);
    }

    public class CrateList : List<Crate>;

    [Fact]
    public void Map_gives_the_map_of_the_roots_base_class_priority_over_the_elements()
    {
        var mapper = RuntimeMapper(maps => maps.Add<List<Crate>, HashSet<CrateDto>>()
            .ConstructUsing(_ => [new CrateDto { Id = -1 }]));

        mapper.Map<HashSet<CrateDto>>(new CrateList { new() { Id = 1 } }).Select(c => c.Id).Should().Equal(-1);
    }

    public class Dock { public List<Crate>? Crates { get; set; } }

    public class DockDto { public HashSet<CrateDto>? Crates { get; set; } }

    [Fact]
    public void Map_gives_a_generated_map_of_a_members_set_pair_priority_over_the_elements()
    {
        GeneratedMapRegistry.RegisterFactory<List<Crate>, HashSet<CrateDto>>(_ => [new CrateDto { Id = -1 }]);
        var mapper = RuntimeMapper(maps => maps.Add<Dock, DockDto>());

        mapper.Map<DockDto>(new Dock { Crates = Crates(1) }).Crates!.Select(c => c.Id).Should().Equal(-1);
    }

    [Fact]
    public void Map_a_set_root_with_no_map_for_its_elements_names_the_pair()
    {
        var act = () => RuntimeMapper().Map<HashSet<Unmapped>>(new List<Crate> { new() });

        act.Should().Throw<DeltaMapperException>().WithMessage("*No mapping registered from 'List<Crate>' to 'HashSet<Unmapped>'*");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Map_builds_a_set_from_a_generated_pair_with_or_without_a_runtime_map(bool withRuntimeMap)
    {
        var mapper = MapperConfiguration.Create(builder =>
        {
            if (withRuntimeMap)
                builder.AddProfile(new MapsProfile(maps => maps.Add<Crate, CrateDto>()));
            else
                builder.UseGeneratedMaps();
        }).CreateMapper();
        object pallets = new List<Pallet> { new() { Id = 5 }, new() { Id = 5 }, new() { Id = 6 } };

        mapper.Map<HashSet<PalletTag>>(pallets).Select(t => t.Id).Should().BeEquivalentTo([5, 6]);
        mapper.Map<IReadOnlySet<PalletTag>>(pallets).Should().BeOfType<HashSet<PalletTag>>();
    }
}
