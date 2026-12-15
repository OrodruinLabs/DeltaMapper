using DeltaMapper.Configuration;
using FluentAssertions;
using Xunit;
using static DeltaMapper.UnitTests.TestMappers;

namespace DeltaMapper.UnitTests;

/// <summary>An enum pair, a conversion under MapFrom and one under NullSubstitute, in Map and in ProjectTo.</summary>
public class SimpleConversionEnumPairTests
{
    public enum Src { X = 1, Y = 2 }

    public enum Dst { Y = 1, X = 2 }

    public class Holder<T> { public T? Value { get; set; } }

    public class Part { public Src Kind { get; set; } }

    public class Whole { public Part? Part { get; set; } }

    public class Flat { public Dst PartKind { get; set; } }

    private static MapperConfiguration ConfigWith<TSource, TDestination>(
        bool convertSimpleTypes = true, Action<IMappingExpression<TSource, TDestination>>? members = null)
        => ConfigurationFor(maps =>
        {
            var map = maps.Add<TSource, TDestination>();
            members?.Invoke(map);
        }, cfg =>
        {
            if (convertSimpleTypes)
                cfg.ConvertSimpleTypes();
        });

    private static TDestination Projected<TSource, TDestination>(MapperConfiguration config, TSource value)
        => config.CreateMapper().ProjectTo<TDestination>(new[] { value }.AsQueryable()).ToList().Single();

    [Fact]
    public void A_flattened_enum_pair_maps_by_name_in_Map_and_in_ProjectTo_and_Strict_passes()
    {
        var config = ConfigWith<Whole, Flat>();
        var source = new Whole { Part = new Part { Kind = Src.X } };

        config.CreateMapper().Map<Flat>(source).PartKind.Should().Be(Dst.X);
        Projected<Whole, Flat>(config, source).PartKind.Should().Be(Dst.X);
        var strict = () => config.AssertConfigurationIsValid(ValidationRules.Strict);
        strict.Should().NotThrow();
    }

    [Fact]
    public void A_MapFrom_enum_pair_maps_by_name_in_Map_and_in_ProjectTo_and_Strict_passes()
    {
        var config = ConfigWith<Holder<Src>, Holder<Dst>>(members: map => map.ForMember(d => d.Value, o => o.MapFrom(s => s.Value)));
        var source = new Holder<Src> { Value = Src.X };

        config.CreateMapper().Map<Holder<Dst>>(source).Value.Should().Be(Dst.X);
        Projected<Holder<Src>, Holder<Dst>>(config, source).Value.Should().Be(Dst.X);
        var strict = () => config.AssertConfigurationIsValid(ValidationRules.Strict);
        strict.Should().NotThrow();
    }

    [Fact]
    public void A_MapFrom_enum_pair_keeps_the_number_in_both_paths_without_the_option()
    {
        var config = ConfigWith<Holder<Src>, Holder<Dst>>(
            convertSimpleTypes: false, members: map => map.ForMember(d => d.Value, o => o.MapFrom(s => s.Value)));
        var source = new Holder<Src> { Value = Src.X };

        config.CreateMapper().Map<Holder<Dst>>(source).Value.Should().Be(Dst.Y);
        Projected<Holder<Src>, Holder<Dst>>(config, source).Value.Should().Be(Dst.Y);
    }

    [Fact]
    public void A_NullSubstitute_does_not_change_the_name_a_flattened_enum_pair_maps_by()
    {
        var config = ConfigWith<Whole, Flat>(members: map => map.ForMember(d => d.PartKind, o => o.NullSubstitute(Dst.Y)));

        config.CreateMapper().Map<Flat>(new Whole { Part = new Part { Kind = Src.X } }).PartKind.Should().Be(Dst.X);
    }

    [Fact]
    public void ProjectTo_writes_the_enum_name_for_a_MapFrom_and_for_a_NullSubstitute()
    {
        var fromMapFrom = ConfigWith<Holder<Src>, Holder<string>>(members: map => map.ForMember(d => d.Value, o => o.MapFrom(s => s.Value)));
        var substituted = ConfigWith<Holder<Src?>, Holder<string>>(members: map => map.ForMember(d => d.Value, o => o.NullSubstitute("n/a")));
        var substitutedValue = ConfigWith<Holder<Src>, Holder<string>>(members: map => map.ForMember(d => d.Value, o => o.NullSubstitute("n/a")));

        Projected<Holder<Src>, Holder<string>>(fromMapFrom, new Holder<Src> { Value = Src.Y }).Value.Should().Be("Y");
        Projected<Holder<Src?>, Holder<string>>(substituted, new Holder<Src?> { Value = Src.X }).Value.Should().Be("X");
        Projected<Holder<Src?>, Holder<string>>(substituted, new Holder<Src?>()).Value.Should().Be("n/a");
        Projected<Holder<Src>, Holder<string>>(substitutedValue, new Holder<Src> { Value = Src.X }).Value.Should().Be("X");
    }

    [Fact]
    public void ProjectTo_refuses_a_number_into_text_from_a_MapFrom_and_names_the_member()
    {
        var config = ConfigWith<Holder<int>, Holder<string>>(members: map => map.ForMember(d => d.Value, o => o.MapFrom(s => s.Value)));

        var act = () => Projected<Holder<int>, Holder<string>>(config, new Holder<int> { Value = 5 });

        act.Should().Throw<DeltaMapperException>()
            .WithMessage("Cannot project Holder<Int32> → Holder<String>: member 'Value' has no conversion from Int32 to String.");
    }

    [Fact]
    public void ProjectTo_refuses_text_into_a_number_under_a_NullSubstitute_and_names_the_member()
    {
        var config = ConfigWith<Holder<string>, Holder<int>>(members: map => map.ForMember(d => d.Value, o => o.NullSubstitute(7)));

        var act = () => Projected<Holder<string>, Holder<int>>(config, new Holder<string> { Value = "1" });

        act.Should().Throw<DeltaMapperException>()
            .WithMessage("Cannot project Holder<String> → Holder<Int32>: member 'Value' has no conversion from String to Int32.");
    }

    public enum Level { Low, High }

    public struct Reading
    {
        public Level Level { get; set; }
        public Src Kind { get; set; }
        public int Count { get; set; }
    }

    public class Device { public Reading? Last { get; set; } }

    public class LevelRow { public string? LastLevel { get; set; } }

    public class KindRow { public Dst LastKind { get; set; } }

    public class CountRow { public long? LastCount { get; set; } }

    public record DefaultedRow(long LastCount = 9, Dst LastKind = Dst.X);

    private static readonly Device Unread = new();

    private static readonly Device Read = new() { Last = new Reading { Level = Level.High, Kind = Src.X, Count = 3 } };

    private static void MapAndProjectToAgree<TRow>(Device device, Action<TRow> expected)
        where TRow : class
    {
        var config = ConfigWith<Device, TRow>();

        expected(config.CreateMapper().Map<TRow>(device));
        expected(Projected<Device, TRow>(config, device));
    }

    [Fact]
    public void A_null_struct_on_a_flattened_path_gives_null_enum_text_in_Map_and_in_ProjectTo()
    {
        MapAndProjectToAgree<LevelRow>(Unread, row => row.LastLevel.Should().BeNull());
        MapAndProjectToAgree<LevelRow>(Read, row => row.LastLevel.Should().Be("High"));
    }

    [Fact]
    public void A_null_struct_on_a_flattened_path_gives_the_default_enum_in_Map_and_in_ProjectTo()
    {
        MapAndProjectToAgree<KindRow>(Unread, row => row.LastKind.Should().Be((Dst)0));
        MapAndProjectToAgree<KindRow>(Read, row => row.LastKind.Should().Be(Dst.X));
    }

    [Fact]
    public void A_null_struct_on_a_flattened_path_gives_a_null_long_in_Map_and_in_ProjectTo()
    {
        MapAndProjectToAgree<CountRow>(Unread, row => row.LastCount.Should().BeNull());
        MapAndProjectToAgree<CountRow>(Read, row => row.LastCount.Should().Be(3));
    }

    [Fact]
    public void A_null_struct_on_a_flattened_path_gives_a_constructor_parameters_default_in_Map_and_in_ProjectTo()
    {
        MapAndProjectToAgree<DefaultedRow>(Unread, row => (row.LastCount, row.LastKind).Should().Be((9L, Dst.X)));
        MapAndProjectToAgree<DefaultedRow>(Read, row => (row.LastCount, row.LastKind).Should().Be((3L, Dst.X)));
    }

    private static void MapFromAgrees<TNumber>(int? value, TNumber expected)
        where TNumber : struct
    {
        var config = ConfigWith<Holder<int?>, Holder<TNumber>>(
            members: map => map.ForMember(d => d.Value, o => o.MapFrom(s => s.Value)));
        var source = new Holder<int?> { Value = value };

        config.CreateMapper().Map<Holder<TNumber>>(source).Value.Should().Be(expected);
        Projected<Holder<int?>, Holder<TNumber>>(config, source).Value.Should().Be(expected);
    }

    [Fact]
    public void A_null_from_a_MapFrom_gives_0_into_an_int_in_Map_and_in_ProjectTo()
    {
        MapFromAgrees(null, 0);
        MapFromAgrees(4, 4);
    }

    [Fact]
    public void A_null_from_a_MapFrom_gives_0_into_a_long_in_Map_and_in_ProjectTo()
    {
        MapFromAgrees(null, 0L);
        MapFromAgrees(4, 4L);
    }
}
