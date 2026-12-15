using DeltaMapper.Configuration;
using FluentAssertions;
using Xunit;
using static DeltaMapper.UnitTests.TestMappers;

namespace DeltaMapper.UnitTests;

/// <summary>ProjectTo runs enum to text as a CASE, keeps its casts, and refuses the rest naming the pair.</summary>
public class SimpleConversionProjectionTests
{
    public enum Level { Low, High }

    [Flags]
    public enum Perm { None = 0, Read = 1, Write = 2 }

    public class Holder<T> { public T? Value { get; set; } }

    public class Tags<T> { public List<T> Values { get; set; } = []; }

    public class Lookup<T> { public Dictionary<string, T> Values { get; set; } = []; }

    public class Inner { public int X { get; set; } }

    public class InnerDto { public int X { get; set; } }

    private static MapperConfiguration ConfigWith<TSource, TDestination>(bool convertSimpleTypes = true)
        => ConfigurationFor(maps => maps.Add<TSource, TDestination>(), cfg =>
        {
            if (convertSimpleTypes)
                cfg.ConvertSimpleTypes();
        });

    private static List<TDestination> Project<TSource, TDestination>(TSource value, bool convertSimpleTypes = true)
        => ConfigWith<TSource, TDestination>(convertSimpleTypes).CreateMapper()
            .ProjectTo<TDestination>(new[] { value }.AsQueryable()).ToList();

    [Fact]
    public void ProjectTo_writes_an_enum_as_the_name_Map_writes()
    {
        Project<Holder<Level>, Holder<string>>(new Holder<Level> { Value = Level.High }).Single().Value.Should().Be("High");
        Project<Holder<Level?>, Holder<string>>(new Holder<Level?> { Value = Level.Low }).Single().Value.Should().Be("Low");
    }

    [Fact]
    public void ProjectTo_gives_null_for_a_null_enum_and_for_a_value_with_no_name()
    {
        Project<Holder<Level?>, Holder<string>>(new Holder<Level?>()).Single().Value.Should().BeNull();
        Project<Holder<Level>, Holder<string>>(new Holder<Level> { Value = (Level)99 }).Single().Value.Should().BeNull();
    }

    [Fact]
    public void ProjectTo_builds_the_text_from_constants_a_query_provider_can_translate()
    {
        var projection = ConfigWith<Holder<Level>, Holder<string>>().GetProjection<Holder<Level>, Holder<string>>();

        projection.ToString().Should().Contain("\"High\"").And.NotContain("ToString");
    }

    [Fact]
    public void ProjectTo_refuses_a_flags_enum_into_text_because_a_name_list_is_no_constant()
    {
        var act = () => Project<Holder<Perm>, Holder<string>>(new Holder<Perm> { Value = Perm.Read });

        act.Should().Throw<DeltaMapperException>()
            .WithMessage("Cannot project Holder<Perm> → Holder<String>: member 'Value' has no conversion from Perm to String.");
    }

    [Fact]
    public void ProjectTo_refuses_the_pairs_it_never_ran_and_names_them()
    {
        var act = () => Project<Holder<string>, Holder<int>>(new Holder<string> { Value = "1" });

        act.Should().Throw<DeltaMapperException>()
            .WithMessage("Cannot project Holder<String> → Holder<Int32>: member 'Value' has no conversion from String to Int32.");
    }

    [Fact]
    public void ProjectTo_keeps_the_unchecked_cast_it_had_for_a_number_the_table_range_checks_in_Map()
    {
        Project<Holder<long>, Holder<int>>(new Holder<long> { Value = 5_000_000_001 }).Single().Value.Should().Be(705032705);
        Project<Holder<long>, Holder<int>>(new Holder<long> { Value = 5_000_000_001 }, convertSimpleTypes: false).Single().Value
            .Should().Be(705032705);
    }

    [Fact]
    public void ProjectTo_refuses_enum_into_text_without_the_option()
    {
        var act = () => Project<Holder<Level>, Holder<string>>(new Holder<Level> { Value = Level.Low }, convertSimpleTypes: false);

        act.Should().Throw<DeltaMapperException>().WithMessage("*has no conversion from Level to String.");
    }

    [Fact]
    public void ProjectTo_writes_each_enum_of_a_list_as_text()
    {
        var projected = Project<Tags<Level>, Tags<string>>(new Tags<Level> { Values = [Level.High, Level.Low] });

        projected.Single().Values.Should().Equal("High", "Low");
    }

    [Fact]
    public void Validation_reports_a_pair_ProjectTo_refuses_and_none_it_runs()
    {
        var runs = ConfigWith<Holder<Level>, Holder<string>>();
        var refuses = ConfigWith<Holder<string>, Holder<int>>();

        var passes = () => runs.AssertConfigurationIsValid(ValidationRules.ProjectionDiffersFromMap);
        var reports = () => refuses.AssertConfigurationIsValid(ValidationRules.ProjectionDiffersFromMap);

        passes.Should().NotThrow();
        reports.Should().Throw<DeltaMapperException>().WithMessage("*converts 'String' to 'Int32' with ConvertSimpleTypes*");
    }

    private static void ReportsItemConversion<TSource, TDestination>(
        string from, string to, bool convertSimpleTypes = true, Action<MapperConfigurationBuilder>? configure = null)
    {
        var config = ConfigurationFor(maps => maps.Add<TSource, TDestination>(), cfg =>
        {
            if (convertSimpleTypes)
                cfg.ConvertSimpleTypes();
            configure?.Invoke(cfg);
        });

        var act = () => config.AssertConfigurationIsValid(ValidationRules.ProjectionDiffersFromMap);

        act.Should().Throw<DeltaMapperException>()
            .WithMessage($"*converts its items from '{from}' to '{to}' in Map, which ProjectTo refuses. " +
                         "Use MapFrom with an expression, or map in memory.*");
    }

    [Fact]
    public void Validation_reports_items_that_Map_converts_and_ProjectTo_refuses()
    {
        ReportsItemConversion<Tags<string>, Tags<int>>("String", "Int32");
        ReportsItemConversion<Tags<int>, Tags<long>>("Int32", "Int64");
        ReportsItemConversion<Lookup<string>, Lookup<int>>("String", "Int32");
        ReportsItemConversion<Lookup<Level>, Lookup<string>>("Level", "String");
        ReportsItemConversion<Tags<Level>, Tags<string>>(
            "Level", "String", convertSimpleTypes: false, cfg => cfg.CreateTypeConverter<Level, string>(level => level.ToString()));
    }

    [Fact]
    public void Validation_does_not_report_enum_items_ProjectTo_writes_as_text()
    {
        var config = ConfigWith<Tags<Level>, Tags<string>>();

        var act = () => config.AssertConfigurationIsValid(ValidationRules.ProjectionDiffersFromMap);

        act.Should().NotThrow();
    }

    [Fact]
    public void ProjectTo_refuses_items_Map_converts_and_names_the_items()
    {
        var act = () => Project<Tags<string>, Tags<int>>(new Tags<string> { Values = ["1"] });

        act.Should().Throw<DeltaMapperException>().WithMessage(
            "Cannot project Tags<String> → Tags<Int32>: member 'Values' converts its items from String to Int32 in Map, " +
            "which cannot run inside a query. Use MapFrom with an expression, or map in memory.");
    }

    [Fact]
    public void ProjectTo_maps_items_by_their_registered_map_before_a_converter_as_Map_does()
    {
        var config = ConfigurationFor(
            maps =>
            {
                maps.Add<Inner, InnerDto>();
                maps.Add<Tags<Inner>, Tags<InnerDto>>();
            },
            cfg => cfg.CreateTypeConverter<Inner, InnerDto>(_ => new InnerDto { X = -1 }));
        var source = new Tags<Inner> { Values = [new Inner { X = 4 }] };

        var projected = config.CreateMapper().ProjectTo<Tags<InnerDto>>(new[] { source }.AsQueryable()).Single();
        var mapped = config.CreateMapper().Map<Tags<InnerDto>>(source);

        projected.Values.Select(v => v.X).Should().Equal(4);
        mapped.Values.Select(v => v.X).Should().Equal(4);
    }
}
