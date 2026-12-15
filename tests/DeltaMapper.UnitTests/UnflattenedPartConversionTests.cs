using DeltaMapper.Configuration;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using Xunit;
using static DeltaMapper.UnitTests.TestMappers;

namespace DeltaMapper.UnitTests;

/// <summary>With ConvertSimpleTypes on, the parts of an unflattened object convert as own properties do.</summary>
public class UnflattenedPartConversionTests
{
    public enum Level { Low, High }

    public enum Grade { High, Low }

    public class Address
    {
        public int Zip { get; set; }
        public string? Tier { get; set; }
        public Grade Grade { get; set; }
        public long Rank { get; set; }
        public string? Name { get; set; }
    }

    public class Placed { public Address? Address { get; set; } }

    public class Form
    {
        public string? AddressZip { get; set; } = "123";
        public Level AddressTier { get; set; } = Level.High;
        public Level AddressGrade { get; set; } = Level.High;
        public int AddressRank { get; set; } = 5;
        public string? AddressName { get; set; } = "home";
    }

    public class Typed
    {
        public int AddressZip { get; set; } = 123;
        public Level AddressTier { get; set; } = Level.High;
        public Level AddressGrade { get; set; } = Level.High;
        public int AddressRank { get; set; } = 5;
        public string? AddressName { get; set; } = "home";
    }

    public class NullableForm
    {
        public string? AddressZip { get; set; }
        public Level? AddressGrade { get; set; }
        public int AddressRank { get; set; } = 5;
    }

    private sealed class LevelText(ITagger tagger) : ITypeConverter<Level, string>
    {
        public string Convert(Level source) => tagger.Tag(source.ToString());
    }

    private static MapperConfiguration ConfigWith<TSource, TDestination>(
        bool convertSimpleTypes = true, Action<MapperConfigurationBuilder>? configure = null)
        => ConfigurationFor(maps => maps.Add<TSource, TDestination>(), cfg =>
        {
            if (convertSimpleTypes)
                cfg.ConvertSimpleTypes();
            configure?.Invoke(cfg);
        });

    private static IMapper MapperWith<TSource, TDestination>(
        bool convertSimpleTypes = true, Action<MapperConfigurationBuilder>? configure = null)
        => ConfigWith<TSource, TDestination>(convertSimpleTypes, configure).CreateMapper();

    private static Placed PlacedAt(int zip) => new() { Address = new Address { Zip = zip, Tier = "old", Rank = 1, Name = "old" } };

    [Fact]
    public void Map_converts_text_enums_and_widening_parts()
    {
        var placed = MapperWith<Form, Placed>().Map<Form, Placed>(new Form());

        placed.Address.Should().BeEquivalentTo(new Address { Zip = 123, Tier = "High", Grade = Grade.High, Rank = 5, Name = "home" });
    }

    [Fact]
    public void Map_onto_an_existing_destination_converts_the_parts()
    {
        var existing = PlacedAt(9);

        var result = MapperWith<Form, Placed>().Map(new Form(), existing);

        result.Address.Should().BeEquivalentTo(new Address { Zip = 123, Tier = "High", Grade = Grade.High, Rank = 5, Name = "home" });
    }

    [Fact]
    public void Patch_writes_the_converted_parts_and_reports_the_change()
    {
        var destination = PlacedAt(9);

        var diff = MapperWith<Form, Placed>().Patch(new Form(), destination);

        destination.Address!.Zip.Should().Be(123);
        destination.Address.Tier.Should().Be("High");
        diff.HasChanges.Should().BeTrue();
    }

    [Fact]
    public void A_text_that_does_not_fit_throws_naming_the_part_and_not_the_value()
    {
        var act = () => MapperWith<Form, Placed>().Map<Form, Placed>(new Form { AddressZip = "secret-zip" });

        act.Should().Throw<DeltaMapperException>().Which.Message
            .Should().Contain("'Address.Zip'").And.Contain("Int32").And.NotContain("secret-zip");
    }

    [Fact]
    public void A_null_text_gives_zero_for_a_number_part()
    {
        var placed = MapperWith<NullableForm, Placed>().Map<NullableForm, Placed>(new NullableForm { AddressGrade = Level.Low });

        placed.Address!.Zip.Should().Be(0);
        placed.Address.Rank.Should().Be(5);
    }

    [Fact]
    public void A_null_enum_into_a_non_nullable_enum_part_throws_naming_the_part()
    {
        var act = () => MapperWith<NullableForm, Placed>().Map<NullableForm, Placed>(new NullableForm());

        act.Should().Throw<DeltaMapperException>().WithMessage("*'Address.Grade'*");
    }

    [Fact]
    public void SkipNullSourceMembers_keeps_the_old_part_for_a_null_and_converts_a_filled_one()
    {
        var mapper = MapperWith<NullableForm, Placed>(configure: cfg => cfg.SkipNullSourceMembers());
        var existing = new Placed { Address = new Address { Zip = 9, Grade = Grade.Low, Rank = 1 } };

        var result = mapper.Map(new NullableForm { AddressRank = 7 }, existing);

        result.Address.Should().BeEquivalentTo(new Address { Zip = 9, Grade = Grade.Low, Rank = 7 });
    }

    [Fact]
    public void Patch_with_SkipNullSourceMembers_keeps_the_old_part_for_a_null()
    {
        var destination = new Placed { Address = new Address { Zip = 9, Grade = Grade.Low, Rank = 1 } };

        MapperWith<NullableForm, Placed>(configure: cfg => cfg.SkipNullSourceMembers())
            .Patch(new NullableForm { AddressRank = 7 }, destination);

        destination.Address.Should().BeEquivalentTo(new Address { Zip = 9, Grade = Grade.Low, Rank = 7 });
    }

    [Fact]
    public void A_converter_function_serves_a_part_and_ranks_above_the_table()
    {
        var mapper = MapperWith<Form, Placed>(configure: cfg => cfg.CreateTypeConverter<string, int>(text => text.Length));

        mapper.Map<Form, Placed>(new Form { AddressZip = "not a number" }).Address!.Zip.Should().Be("not a number".Length);
    }

    [Fact]
    public void A_converter_written_with_a_nullable_serves_the_part()
    {
        var mapper = MapperWith<Form, Placed>(configure: cfg => cfg.CreateTypeConverter<Level?, string>(level => $"c-{level}"));

        mapper.Map<Form, Placed>(new Form()).Address!.Tier.Should().Be("c-High");
    }

    [Fact]
    public void A_converter_class_from_the_provider_serves_a_part()
    {
        using var provider = new ServiceCollection()
            .AddSingleton<ITagger>(new PrefixTagger("tag")).AddTransient<LevelText>().BuildServiceProvider();
        var config = ConfigWith<Form, Placed>(configure: cfg => cfg.CreateTypeConverter<Level, string, LevelText>());

        config.CreateMapper(provider).Map<Form, Placed>(new Form()).Address!.Tier.Should().Be("tag:High");
    }

    [Fact]
    public void Without_the_option_no_converter_serves_a_part()
    {
        var mapper = MapperWith<Form, Placed>(convertSimpleTypes: false, configure: cfg =>
        {
            cfg.CreateTypeConverter<string, int>(_ => 77);
            cfg.CreateTypeConverter<Level, string>(_ => "converted");
        });

        var address = mapper.Map<Form, Placed>(new Form()).Address!;

        address.Zip.Should().Be(0);
        address.Tier.Should().BeNull();
    }

    [Fact]
    public void Without_the_option_Map_copies_only_the_parts_that_assign()
    {
        var placed = MapperWith<Form, Placed>(convertSimpleTypes: false).Map<Form, Placed>(new Form());

        placed.Address.Should().BeEquivalentTo(new Address { Name = "home" });
    }

    [Fact]
    public void Without_the_option_Patch_leaves_the_unfilled_parts_at_default_as_in_1_5_0()
    {
        var destination = PlacedAt(9);

        MapperWith<Form, Placed>(convertSimpleTypes: false).Patch(new Form(), destination);

        destination.Address.Should().BeEquivalentTo(new Address { Name = "home" });
    }

    [Fact]
    public void Without_the_option_ProjectTo_leaves_the_unfilled_parts_out()
    {
        var projected = MapperWith<Form, Placed>(convertSimpleTypes: false)
            .ProjectTo<Placed>(new[] { new Form() }.AsQueryable()).Single();

        projected.Address.Should().BeEquivalentTo(new Address { Name = "home" });
    }

    [Fact]
    public void ProjectTo_runs_enum_to_text_enum_pairs_and_widening_for_a_part()
    {
        var projected = MapperWith<Typed, Placed>().ProjectTo<Placed>(new[] { new Typed() }.AsQueryable()).Single();

        projected.Address.Should().BeEquivalentTo(new Address { Zip = 123, Tier = "High", Grade = Grade.High, Rank = 5, Name = "home" });
    }

    [Fact]
    public void ProjectTo_refuses_text_into_a_number_part_by_name()
    {
        var act = () => MapperWith<Form, Placed>().ProjectTo<Placed>(new[] { new Form() }.AsQueryable());

        act.Should().Throw<DeltaMapperException>().WithMessage("*member 'Address.Zip'*String*Int32*");
    }

    [Fact]
    public void ProjectTo_refuses_a_converter_for_a_part_by_name()
    {
        var mapper = MapperWith<Typed, Placed>(configure: cfg => cfg.CreateTypeConverter<Level, string>(_ => "converted"));

        var act = () => mapper.ProjectTo<Placed>(new[] { new Typed() }.AsQueryable());

        act.Should().Throw<DeltaMapperException>().WithMessage("*member 'Address.Tier'*type converter*");
    }

    public class Meter { public long GaugeReading { get; set; } = 70_000; }

    public class Gauge { public int Reading { get; set; } }

    public class Metered { public Gauge? Gauge { get; set; } }

    [Fact]
    public void ProjectTo_refuses_a_converter_for_a_part_that_a_cast_could_carry_to_another_value()
    {
        var mapper = MapperWith<Meter, Metered>(configure: cfg => cfg.CreateTypeConverter<long, int>(value => (int)(value / 7)));
        mapper.Map<Meter, Metered>(new Meter()).Gauge!.Reading.Should().Be(10_000);

        var act = () => mapper.ProjectTo<Metered>(new[] { new Meter() }.AsQueryable());

        act.Should().Throw<DeltaMapperException>().WithMessage("*member 'Gauge.Reading'*type converter*Int64 to Int32*");
    }

    public class Branch { public List<Branch>? TwigsItems { get; set; } }

    public class BranchDto { public Twigs? Twigs { get; set; } }

    public class Twigs { public List<BranchDto>? Items { get; set; } }

    [Fact]
    public void ProjectTo_refuses_a_list_converter_for_a_part_by_name()
    {
        var mapper = MapperWith<Branch, BranchDto>(configure: cfg =>
            cfg.CreateTypeConverter<List<Branch>, List<BranchDto>>(items => [.. items.Select(_ => new BranchDto())]));
        mapper.Map<Branch, BranchDto>(new Branch { TwigsItems = [new Branch()] }).Twigs!.Items.Should().ContainSingle();

        var act = () => mapper.ProjectTo<BranchDto>(new[] { new Branch() }.AsQueryable());

        act.Should().Throw<DeltaMapperException>().WithMessage("*member 'Twigs.Items'*type converter*");
    }
}
