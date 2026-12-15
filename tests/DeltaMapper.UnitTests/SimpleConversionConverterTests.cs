using DeltaMapper.Configuration;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using Xunit;
using static DeltaMapper.UnitTests.TestMappers;

namespace DeltaMapper.UnitTests;

/// <summary>Which converter serves a pair with ConvertSimpleTypes on, and one built from a service provider.</summary>
public class SimpleConversionConverterTests
{
    private const string Prefix = "tag";

    public enum Level { Low, High }

    public class Holder<T> { public T? Value { get; set; } }

    public class Items<T> { public List<T>? Values { get; set; } }

    public class Lookup<T> { public Dictionary<string, T>? Values { get; set; } }

    public class Source { public string Id { get; set; } = ""; }

    private sealed class LevelResolver : IMemberResolver<Source, Level>
    {
        public Level Resolve(Source source) => Level.High;
    }

    private sealed class LevelText(ITagger tagger) : ITypeConverter<Level, string>
    {
        public string Convert(Level source) => tagger.Tag(source.ToString());
    }

    private static TDestination? Convert<TSource, TDestination>(
        TSource? value, Action<MapperConfigurationBuilder> configure, bool convertSimpleTypes = true)
        => MapperWith<Holder<TSource>, Holder<TDestination>>(configure, convertSimpleTypes)
            .Map<Holder<TSource>, Holder<TDestination>>(new Holder<TSource> { Value = value }).Value;

    private static List<TDestination>? ConvertList<TSource, TDestination>(
        List<TSource> values, Action<MapperConfigurationBuilder> configure, bool convertSimpleTypes = true)
        => MapperWith<Items<TSource>, Items<TDestination>>(configure, convertSimpleTypes)
            .Map<Items<TSource>, Items<TDestination>>(new Items<TSource> { Values = values }).Values;

    private static IMapper MapperWith<TSource, TDestination>(Action<MapperConfigurationBuilder> configure, bool convertSimpleTypes)
        => ConfigurationFor(maps => maps.Add<TSource, TDestination>(), cfg =>
        {
            if (convertSimpleTypes)
                cfg.ConvertSimpleTypes();
            configure(cfg);
        }).CreateMapper();

    [Fact]
    public void A_converter_written_with_a_nullable_serves_the_pair_of_a_member()
    {
        Convert<Level, string>(Level.High, cfg => cfg.CreateTypeConverter<Level?, string>(level => $"c-{level}"))
            .Should().Be("c-High");
        Convert<string, int>("4", cfg => cfg.CreateTypeConverter<string, int?>(_ => -1)).Should().Be(-1);
        Convert<Level?, int?>(Level.High, cfg => cfg.CreateTypeConverter<Level?, int>(_ => -1)).Should().Be(-1);
    }

    [Fact]
    public void A_converter_written_with_a_nullable_serves_the_pair_of_an_item_and_a_dictionary_value()
    {
        ConvertList<Level, string>([Level.High], cfg => cfg.CreateTypeConverter<Level?, string>(level => $"c-{level}"))
            .Should().Equal("c-High");
        ConvertList<string, int>(["4"], cfg => cfg.CreateTypeConverter<string, int?>(_ => -1)).Should().Equal(-1);
        ConvertList<Level, int>([Level.High], cfg => cfg.CreateTypeConverter<Level?, int>(_ => -1)).Should().Equal(-1);

        var values = MapperWith<Lookup<Level>, Lookup<string>>(cfg => cfg.CreateTypeConverter<Level?, string>(level => $"c-{level}"), true)
            .Map<Lookup<string>>(new Lookup<Level> { Values = new() { ["a"] = Level.Low } }).Values;
        values.Should().Equal(new Dictionary<string, string> { ["a"] = "c-Low" });
    }

    [Fact]
    public void The_exact_pair_wins_over_a_converter_for_a_nullable_form()
    {
        void Register(MapperConfigurationBuilder cfg)
        {
            cfg.CreateTypeConverter<Level?, string>(_ => "nullable");
            cfg.CreateTypeConverter<Level, string>(_ => "exact");
        }

        Convert<Level, string>(Level.High, Register).Should().Be("exact");
        Convert<Level?, string>(Level.High, Register).Should().Be("nullable");
    }

    [Fact]
    public void A_null_a_converter_returns_gives_default_in_a_non_nullable_member_and_item()
    {
        void Register(MapperConfigurationBuilder cfg) => cfg.CreateTypeConverter<string, int?>(_ => null);

        Convert<string, int>("4", Register).Should().Be(0);
        ConvertList<string, int>(["4"], Register).Should().Equal(0);
    }

    [Fact]
    public void Without_the_option_only_the_exact_pair_has_a_converter()
    {
        void Register(MapperConfigurationBuilder cfg) => cfg.CreateTypeConverter<Level?, string>(level => $"c-{level}");

        Convert<Level, string>(Level.High, Register, convertSimpleTypes: false).Should().BeNull();
        Convert<Level?, string>(Level.High, Register, convertSimpleTypes: false).Should().Be("c-High");
    }

    [Fact]
    public void A_resolver_class_and_a_converter_class_on_one_member_both_run()
    {
        using var provider = new ServiceCollection()
            .AddSingleton<ITagger>(new PrefixTagger(Prefix)).AddTransient<LevelResolver>().AddTransient<LevelText>()
            .BuildServiceProvider();
        var config = ConfigurationFor(
            maps => maps.Add<Source, Holder<string>>().ForMember(d => d.Value, o => o.MapFrom<LevelResolver, Level>()),
            cfg => cfg.ConvertSimpleTypes().CreateTypeConverter<Level, string, LevelText>());

        config.CreateMapper(provider).Map<Holder<string>>(new Source()).Value.Should().Be($"{Prefix}:High");
    }

    [Fact]
    public void A_converter_class_serves_a_list_item_and_a_dictionary_value()
    {
        using var provider = new ServiceCollection()
            .AddSingleton<ITagger>(new PrefixTagger(Prefix)).AddTransient<LevelText>().BuildServiceProvider();
        var config = ConfigurationFor(
            maps =>
            {
                maps.Add<Items<Level>, Items<string>>();
                maps.Add<Lookup<Level>, Lookup<string>>();
            },
            cfg => cfg.ConvertSimpleTypes().CreateTypeConverter<Level, string, LevelText>());
        var mapper = config.CreateMapper(provider);

        mapper.Map<Items<string>>(new Items<Level> { Values = [Level.Low] }).Values.Should().Equal($"{Prefix}:Low");
        mapper.Map<Lookup<string>>(new Lookup<Level> { Values = new() { ["a"] = Level.High } }).Values
            .Should().Equal(new Dictionary<string, string> { ["a"] = $"{Prefix}:High" });
    }
}
