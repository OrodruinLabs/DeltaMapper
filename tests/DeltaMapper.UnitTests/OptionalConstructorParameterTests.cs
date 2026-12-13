using System.Runtime.InteropServices;
using DeltaMapper.Configuration;
using FluentAssertions;
using Xunit;
using static DeltaMapper.UnitTests.TestMappers;

namespace DeltaMapper.UnitTests;

/// <summary>A destination constructor parameter no source member matches takes its default when it has one.</summary>
public class OptionalConstructorParameterTests
{
    private const int DeclaredSeed = 7;

    public class Source { public int Id { get; set; } }

    public class OptionalDestination(int seed = DeclaredSeed)
    {
        public int Seed { get; } = seed;
    }

    public class ParamsDestination(params int[] values)
    {
        public int[] Values { get; } = values;
    }

    public class MixedDestination(int id, int seed = DeclaredSeed)
    {
        public int Id { get; } = id;
        public int Seed { get; } = seed;
    }

    public class SeedSource { public int Seed { get; set; } }

    public class RequiredDestination(int missing)
    {
        public int Missing { get; } = missing;
    }

    public class ShorterWinsDestination
    {
        public ShorterWinsDestination(int id, int seed = DeclaredSeed) => Constructor = "two";
        public ShorterWinsDestination(int id) => Constructor = "one";
        public string Constructor { get; }
    }

    public class CompetingDestination
    {
        public CompetingDestination(int first = 1) { }
        public CompetingDestination(string second = "") { }
    }

    public record RecordDestination(int Id, string Name = "x");

    public class ConstantsDestination(decimal price = 9.5m, DayOfWeek day = DayOfWeek.Friday)
    {
        public decimal Price { get; } = price;
        public DayOfWeek Day { get; } = day;
    }

    public class OptionalAttributeDestination([Optional] int seed)
    {
        public int Seed { get; } = seed;
    }

    public class RankedDestination
    {
        public RankedDestination(int id, string name = "") => Id = id;
        public RankedDestination(int a = 1, int b = 2, int c = 3) => Id = -1;
        public int Id { get; }
    }

    public class Customer { public string Name { get; set; } = ""; }
    public class FlatSource { public Customer Customer { get; set; } = new() { Name = "Ada" }; }

    public class IncompatibleDestination(int customerName = DeclaredSeed)
    {
        public int CustomerName { get; } = customerName;
    }

    public class ParamsTieDestination
    {
        public ParamsTieDestination(int seed = 1) => Constructor = "seed";
        public ParamsTieDestination(params int[] values) => Constructor = "params";
        public string Constructor { get; }
    }

    public struct SeededStruct
    {
        public SeededStruct(int seed = DeclaredSeed) => Seed = seed;
        public int Seed { get; init; }
    }

    public readonly record struct FedRecordStruct(int Id, string Name = "x");

    public readonly struct FedStruct
    {
        public FedStruct(int id, string tag = "t")
        {
            Id = id;
            Tag = tag;
        }

        public int Id { get; }
        public string Tag { get; }
        public int Extra { get; init; }
    }

    public abstract class AbstractDestination
    {
        public AbstractDestination(int seed = DeclaredSeed) => Seed = seed;
        public int Seed { get; }
    }

    [Fact]
    public void Map_a_constructor_whose_only_parameter_is_optional_uses_its_default()
    {
        var mapper = MapperFor(p => p.Add<Source, OptionalDestination>());

        mapper.Map<Source, OptionalDestination>(new Source()).Seed.Should().Be(DeclaredSeed);
    }

    [Fact]
    public void Map_a_params_constructor_gets_an_empty_array()
    {
        var mapper = MapperFor(p => p.Add<Source, ParamsDestination>());

        mapper.Map<Source, ParamsDestination>(new Source()).Values.Should().BeEmpty();
    }

    [Fact]
    public void Map_fills_the_matched_parameter_from_the_source_and_the_unmatched_optional_one_from_its_default()
    {
        var mapper = MapperFor(p => p.Add<Source, MixedDestination>());

        var result = mapper.Map<Source, MixedDestination>(new Source { Id = 3 });

        result.Id.Should().Be(3);
        result.Seed.Should().Be(DeclaredSeed);
    }

    [Fact]
    public void Map_an_optional_parameter_a_source_member_matches_takes_the_source_value()
    {
        var mapper = MapperFor(p => p.Add<SeedSource, OptionalDestination>());

        mapper.Map<SeedSource, OptionalDestination>(new SeedSource { Seed = 3 }).Seed.Should().Be(3);
    }

    [Fact]
    public void ProjectTo_a_constructor_whose_only_parameter_is_optional_uses_its_default()
    {
        var mapper = MapperFor(p => p.Add<Source, OptionalDestination>());

        var result = mapper.ProjectTo<Source, OptionalDestination>(new[] { new Source() }.AsQueryable()).Single();

        result.Seed.Should().Be(DeclaredSeed);
    }

    [Fact]
    public void Guard_a_required_parameter_no_source_member_matches_still_fails_the_build()
    {
        var build = () => ConfigurationFor(p => p.Add<Source, RequiredDestination>());

        build.Should().Throw<DeltaMapperException>().WithMessage("*Unresolved parameters*missing*");
    }

    [Fact]
    public void Guard_a_constructor_every_parameter_of_which_resolves_wins_over_one_that_needs_a_default()
    {
        var mapper = MapperFor(p => p.Add<Source, ShorterWinsDestination>());

        mapper.Map<Source, ShorterWinsDestination>(new Source()).Constructor.Should().Be("one");
    }

    [Fact]
    public void Build_two_constructors_that_each_need_defaults_are_ambiguous()
    {
        var build = () => ConfigurationFor(p => p.Add<Source, CompetingDestination>());

        build.Should().Throw<DeltaMapperException>().WithMessage("*CompetingDestination*ambiguous*");
    }

    [Fact]
    public void Map_a_record_primary_constructor_takes_the_source_for_its_matched_member_and_the_default_for_the_rest()
    {
        var mapper = MapperFor(p => p.Add<Source, RecordDestination>());

        mapper.Map<Source, RecordDestination>(new Source { Id = 3 }).Should().Be(new RecordDestination(3, "x"));
    }

    [Fact]
    public void Map_decimal_and_enum_defaults_reach_the_constructor_as_declared()
    {
        var mapper = MapperFor(p => p.Add<Source, ConstantsDestination>());

        var result = mapper.Map<Source, ConstantsDestination>(new Source());

        result.Price.Should().Be(9.5m);
        result.Day.Should().Be(DayOfWeek.Friday);
    }

    [Fact]
    public void ProjectTo_decimal_and_enum_defaults_reach_the_constructor_as_declared()
    {
        var mapper = MapperFor(p => p.Add<Source, ConstantsDestination>());

        var result = mapper.ProjectTo<Source, ConstantsDestination>(new[] { new Source() }.AsQueryable()).Single();

        result.Price.Should().Be(9.5m);
        result.Day.Should().Be(DayOfWeek.Friday);
    }

    [Fact]
    public void ProjectTo_a_params_constructor_gets_an_empty_array()
    {
        var mapper = MapperFor(p => p.Add<Source, ParamsDestination>());

        var result = mapper.ProjectTo<Source, ParamsDestination>(new[] { new Source() }.AsQueryable()).Single();

        result.Values.Should().BeEmpty();
    }

    [Fact]
    public void Guard_an_optional_attribute_without_a_default_value_is_not_optional_for_the_build()
    {
        var build = () => ConfigurationFor(p => p.Add<Source, OptionalAttributeDestination>());

        build.Should().Throw<DeltaMapperException>().WithMessage("*Unresolved parameters*seed*");
    }

    [Fact]
    public void Map_the_constructor_that_uses_a_source_member_wins_over_a_longer_one_that_uses_none()
    {
        var mapper = MapperFor(p => p.Add<Source, RankedDestination>());

        mapper.Map<Source, RankedDestination>(new Source { Id = 3 }).Id.Should().Be(3);
    }

    [Fact]
    public void Map_an_optional_parameter_whose_only_source_is_incompatible_takes_its_default()
    {
        var mapper = MapperFor(p => p.Add<FlatSource, IncompatibleDestination>());

        mapper.Map<FlatSource, IncompatibleDestination>(new FlatSource()).CustomerName.Should().Be(DeclaredSeed);
    }

    [Fact]
    public void ProjectTo_an_optional_parameter_whose_only_source_is_incompatible_takes_its_default()
    {
        var mapper = MapperFor(p => p.Add<FlatSource, IncompatibleDestination>());

        var result = mapper.ProjectTo<FlatSource, IncompatibleDestination>(new[] { new FlatSource() }.AsQueryable()).Single();

        result.CustomerName.Should().Be(DeclaredSeed);
    }

    [Fact]
    public void Map_a_params_constructor_and_an_optional_one_of_the_same_size_take_the_one_without_params()
    {
        var mapper = MapperFor(p => p.Add<Source, ParamsTieDestination>());

        mapper.Map<Source, ParamsTieDestination>(new Source()).Constructor.Should().Be("seed");
    }

    [Fact]
    public void Map_a_struct_with_init_members_and_only_an_optional_constructor_is_default_initialised()
    {
        var mapper = MapperFor(p => p.Add<Source, SeededStruct>());

        mapper.Map<Source, SeededStruct>(new Source()).Seed.Should().Be(0);
    }

    [Fact]
    public void Map_a_record_struct_takes_the_source_for_its_matched_member_and_the_default_for_the_rest()
    {
        var mapper = MapperFor(p => p.Add<Source, FedRecordStruct>());

        mapper.Map<Source, FedRecordStruct>(new Source { Id = 3 }).Should().Be(new FedRecordStruct(3, "x"));
    }

    [Fact]
    public void Map_a_struct_constructor_a_source_member_feeds_keeps_the_value_and_takes_the_default_for_the_rest()
    {
        var mapper = MapperFor(p => p.Add<Source, FedStruct>());

        var result = mapper.Map<Source, FedStruct>(new Source { Id = 3 });

        result.Id.Should().Be(3);
        result.Tag.Should().Be("t");
    }

    [Fact]
    public void Guard_an_abstract_destination_never_takes_a_constructor_for_its_defaults()
    {
        var build = () => ConfigurationFor(p => p.Add<Source, AbstractDestination>());

        build.Should().Throw<DeltaMapperException>().WithMessage("*Unresolved parameters*seed*");
    }
}
