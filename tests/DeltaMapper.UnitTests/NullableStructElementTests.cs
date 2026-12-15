using FluentAssertions;
using Xunit;
using static DeltaMapper.UnitTests.TestMappers;

namespace DeltaMapper.UnitTests;

/// <summary>A Nullable struct destination element maps through the registered pair.</summary>
public class NullableStructElementTests
{
    public struct Pt { public int X { get; set; } }

    public struct PtDto { public int X { get; set; } }

    public class PointsSource { public List<Pt> Points { get; set; } = []; }

    public class NullablePointsSource { public List<Pt?> Points { get; set; } = []; }

    public class ArrayDestination { public PtDto?[] Points { get; set; } = []; }

    public class ListDestination { public List<PtDto?> Points { get; set; } = []; }

    public class NonNullableListDestination { public List<PtDto> Points { get; set; } = []; }

    public class DictionarySource { public Dictionary<string, Pt> Points { get; set; } = []; }

    public class NullableDictionarySource { public Dictionary<string, Pt?> Points { get; set; } = []; }

    public class DictionaryDestination { public Dictionary<string, PtDto?> Points { get; set; } = []; }

    private static IMapper PointMapper() => MapperFor(p =>
    {
        p.Add<Pt, PtDto>();
        p.Add<PointsSource, ArrayDestination>();
        p.Add<PointsSource, ListDestination>();
        p.Add<NullablePointsSource, ArrayDestination>();
        p.Add<NullablePointsSource, ListDestination>();
        p.Add<NullablePointsSource, NonNullableListDestination>();
        p.Add<DictionarySource, DictionaryDestination>();
        p.Add<NullableDictionarySource, DictionaryDestination>();
    });

    [Fact]
    public void Map_fills_an_array_of_a_nullable_struct_from_the_registered_pair()
    {
        var result = PointMapper().Map<PointsSource, ArrayDestination>(
            new PointsSource { Points = [new Pt { X = 1 }, new Pt { X = 2 }] });

        result.Points.Should().Equal(new PtDto { X = 1 }, new PtDto { X = 2 });
    }

    [Fact]
    public void Map_fills_a_list_of_a_nullable_struct_from_the_registered_pair()
    {
        var result = PointMapper().Map<PointsSource, ListDestination>(
            new PointsSource { Points = [new Pt { X = 1 }, new Pt { X = 2 }] });

        result.Points.Should().Equal(new PtDto { X = 1 }, new PtDto { X = 2 });
    }

    [Fact]
    public void A_null_element_of_a_nullable_struct_source_maps_to_null_in_an_array_and_a_list()
    {
        var source = new NullablePointsSource { Points = [new Pt { X = 1 }, null] };
        var mapper = PointMapper();

        var array = mapper.Map<NullablePointsSource, ArrayDestination>(source);
        var list = mapper.Map<NullablePointsSource, ListDestination>(source);

        array.Points.Should().Equal(new PtDto { X = 1 }, null);
        list.Points.Should().Equal(new PtDto { X = 1 }, null);
    }

    [Fact]
    public void A_collection_mapped_on_its_own_maps_each_element_through_the_registered_pair()
    {
        var result = PointMapper().Map<List<PtDto?>>(new List<Pt> { new() { X = 3 } });

        result.Should().Equal(new PtDto { X = 3 });
    }

    [Fact]
    public void A_collection_of_nullable_structs_mapped_on_its_own_maps_a_null_element_to_null()
    {
        var mapper = PointMapper();
        var source = new List<Pt?> { new Pt { X = 3 }, null };

        mapper.Map<List<PtDto?>>(source).Should().Equal(new PtDto { X = 3 }, null);
        mapper.Map<Pt?, PtDto?>(source).Should().Equal(new PtDto { X = 3 }, null);
    }

    [Fact]
    public void A_dictionary_value_maps_to_a_nullable_struct_and_a_null_value_stays_null()
    {
        var mapper = PointMapper();

        var fromStructs = mapper.Map<DictionarySource, DictionaryDestination>(
            new DictionarySource { Points = { ["a"] = new Pt { X = 1 } } });
        var fromNullableStructs = mapper.Map<NullableDictionarySource, DictionaryDestination>(
            new NullableDictionarySource { Points = { ["a"] = new Pt { X = 1 }, ["b"] = null } });

        fromStructs.Points.Should().Equal(new Dictionary<string, PtDto?> { ["a"] = new PtDto { X = 1 } });
        fromNullableStructs.Points.Should().Equal(new Dictionary<string, PtDto?> { ["a"] = new PtDto { X = 1 }, ["b"] = null });
    }

    [Fact]
    public void A_non_nullable_struct_destination_element_has_no_map_from_a_nullable_struct_source_element()
    {
        var act = () => PointMapper().Map<NullablePointsSource, NonNullableListDestination>(
            new NullablePointsSource { Points = [new Pt { X = 1 }] });

        act.Should().Throw<DeltaMapperException>().WithMessage("*No mapping registered from 'Pt?' to 'PtDto'*");
    }

    [Fact]
    public void A_non_nullable_struct_destination_element_still_rejects_a_null_source_element()
    {
        var act = () => PointMapper().Map<NullablePointsSource, NonNullableListDestination>(
            new NullablePointsSource { Points = [null] });

        act.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void ProjectTo_builds_a_list_of_a_nullable_struct_from_the_registered_pair_and_keeps_a_null_element()
    {
        var config = ConfigurationFor(p =>
        {
            p.Add<Pt, PtDto>();
            p.Add<PointsSource, ListDestination>();
            p.Add<NullablePointsSource, ListDestination>();
        });

        var fromStructs = config.GetProjection<PointsSource, ListDestination>().Compile()(
            new PointsSource { Points = [new Pt { X = 1 }] });
        var fromNullableStructs = config.GetProjection<NullablePointsSource, ListDestination>().Compile()(
            new NullablePointsSource { Points = [new Pt { X = 1 }, null] });

        fromStructs.Points.Should().Equal(new PtDto { X = 1 });
        fromNullableStructs.Points.Should().Equal(new PtDto { X = 1 }, null);
    }

    [Fact]
    public void ProjectTo_builds_an_array_of_a_nullable_struct_and_keeps_a_null_element()
    {
        var config = ConfigurationFor(p =>
        {
            p.Add<Pt, PtDto>();
            p.Add<NullablePointsSource, ArrayDestination>();
        });

        var projected = config.GetProjection<NullablePointsSource, ArrayDestination>().Compile()(
            new NullablePointsSource { Points = [new Pt { X = 1 }, null] });

        projected.Points.Should().Equal(new PtDto { X = 1 }, null);
    }
}
