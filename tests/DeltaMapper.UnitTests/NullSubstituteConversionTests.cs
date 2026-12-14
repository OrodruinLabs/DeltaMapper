using FluentAssertions;
using Xunit;

namespace DeltaMapper.UnitTests;

/// <summary>A NullSubstitute member converts a non-null source value as a member without one does.</summary>
public class NullSubstituteConversionTests
{
    public class Inner { public string Name { get; set; } = ""; }
    public class InnerDto { public string Name { get; set; } = ""; }
    public class Outer { public Inner? Inner { get; set; } }
    public class OuterDto { public InnerDto? Inner { get; set; } }
    public class ListOuter { public List<Inner>? Items { get; set; } }
    public class ListOuterDto { public List<InnerDto>? Items { get; set; } }
    public class DictionaryOuter { public Dictionary<string, Inner>? Items { get; set; } }
    public class DictionaryOuterDto { public Dictionary<string, InnerDto>? Items { get; set; } }

    public enum Color { Red, Green }
    public enum SmallColor : byte { Red, Green }
    public enum Shade { Green = 10, Red = 20 }
    public enum Hue { Crimson, Lime }
    public class ColorSource { public Color? Tint { get; set; } }
    public class PlainColorSource { public Color Tint { get; set; } }
    public class SmallColorSource { public SmallColor Tint { get; set; } }
    public class HueDest { public Hue Tint { get; set; } }
    public class HueNullableDest { public Hue? Tint { get; set; } }
    public class ShadeDest { public Shade? Tint { get; set; } }
    public class ShadeValueDest { public Shade Tint { get; set; } }

    public class Animal { public string Name { get; set; } = ""; }
    public class Dog : Animal { }
    public class AnimalHolder { public Animal? Pet { get; set; } }
    public class DogHolder { public Dog? Pet { get; set; } }
    public class ObjectHolder { public object? Pet { get; set; } }

    public class BaseItem { }
    public class DerivedItem : BaseItem { }
    public class BaseItemsSource { public IEnumerable<BaseItem>? Items { get; set; } }
    public class DerivedItemsDest { public List<DerivedItem>? Items { get; set; } }
    public class TextListSource { public IList<string>? Items { get; set; } }
    public class TextListDest { public List<string>? Items { get; set; } }
    public class TextMapSource { public IDictionary<string, string>? Items { get; set; } }
    public class TextMapDest { public Dictionary<string, string>? Items { get; set; } }

    public class ObjectLabelSource { public object? Label { get; set; } }
    public class LabelDest { public string? Label { get; set; } }

    public class CodeSource { public string? Code { get; set; } }
    public class CodeDest { public int Code { get; set; } }

    /// <summary>A profile whose maps the test declares inline.</summary>
    private sealed class InlineProfile : Profile
    {
        public InlineProfile(Action<InlineProfile> declare) => declare(this);

        public IMappingExpression<TSrc, TDst> Pair<TSrc, TDst>() => CreateMap<TSrc, TDst>();
    }

    private static IMapper MapperFor(Action<InlineProfile> declare)
        => MapperConfiguration.Create(cfg => cfg.AddProfile(new InlineProfile(declare))).CreateMapper();

    [Fact]
    public void A_non_null_nested_value_maps_through_the_registered_pair()
    {
        var mapper = MapperFor(p =>
        {
            p.Pair<Inner, InnerDto>();
            p.Pair<Outer, OuterDto>().ForMember(d => d.Inner, o => o.NullSubstitute(new InnerDto { Name = "none" }));
        });

        var result = mapper.Map<Outer, OuterDto>(new Outer { Inner = new Inner { Name = "x" } });

        result.Inner.Should().BeOfType<InnerDto>().Which.Name.Should().Be("x");
    }

    [Fact]
    public void A_null_nested_value_gives_the_substitute()
    {
        var substitute = new InnerDto { Name = "none" };
        var mapper = MapperFor(p =>
        {
            p.Pair<Inner, InnerDto>();
            p.Pair<Outer, OuterDto>().ForMember(d => d.Inner, o => o.NullSubstitute(substitute));
        });

        mapper.Map<Outer, OuterDto>(new Outer { Inner = null }).Inner.Should().BeSameAs(substitute);
    }

    [Fact]
    public void A_non_null_collection_maps_each_element_through_the_registered_pair()
    {
        var mapper = MapperFor(p =>
        {
            p.Pair<Inner, InnerDto>();
            p.Pair<ListOuter, ListOuterDto>().ForMember(d => d.Items, o => o.NullSubstitute(new List<InnerDto>()));
        });

        var result = mapper.Map<ListOuter, ListOuterDto>(new ListOuter { Items = [new Inner { Name = "x" }] });

        result.Items.Should().ContainSingle().Which.Name.Should().Be("x");
    }

    [Fact]
    public void A_non_null_dictionary_maps_each_value_through_the_registered_pair()
    {
        var mapper = MapperFor(p =>
        {
            p.Pair<Inner, InnerDto>();
            p.Pair<DictionaryOuter, DictionaryOuterDto>()
                .ForMember(d => d.Items, o => o.NullSubstitute(new Dictionary<string, InnerDto>()));
        });

        var result = mapper.Map<DictionaryOuter, DictionaryOuterDto>(
            new DictionaryOuter { Items = new() { ["a"] = new Inner { Name = "x" } } });

        result.Items.Should().ContainKey("a").WhoseValue.Name.Should().Be("x");
    }

    [Fact]
    public void A_non_null_enum_maps_by_name_to_the_other_enum()
    {
        var mapper = MapperFor(p =>
            p.Pair<ColorSource, ShadeDest>().ForMember(d => d.Tint, o => o.NullSubstitute(Shade.Red)));

        mapper.Map<ColorSource, ShadeDest>(new ColorSource { Tint = Color.Green }).Tint.Should().Be(Shade.Green);
    }

    [Fact]
    public void A_plain_enum_into_a_nullable_enum_maps_by_name()
    {
        var mapper = MapperFor(p =>
            p.Pair<PlainColorSource, ShadeDest>().ForMember(d => d.Tint, o => o.NullSubstitute(Shade.Red)));

        mapper.Map<PlainColorSource, ShadeDest>(new PlainColorSource { Tint = Color.Green }).Tint
            .Should().Be(Shade.Green);
    }

    [Fact]
    public void An_enum_with_another_underlying_type_maps_by_name()
    {
        var mapper = MapperFor(p =>
            p.Pair<SmallColorSource, ShadeValueDest>().ForMember(d => d.Tint, o => o.NullSubstitute(Shade.Red)));

        mapper.Map<SmallColorSource, ShadeValueDest>(new SmallColorSource { Tint = SmallColor.Green }).Tint
            .Should().Be(Shade.Green);
    }

    [Fact]
    public void Released_1_3_1_result_an_enum_into_a_value_enum_keeps_its_number()
    {
        var mapper = MapperFor(p =>
            p.Pair<ColorSource, ShadeValueDest>().ForMember(d => d.Tint, o => o.NullSubstitute(Shade.Red)));

        var mapped = mapper.Map<ColorSource, ShadeValueDest>(new ColorSource { Tint = Color.Green }).Tint;

        ((int)mapped).Should().Be((int)Color.Green);
        mapper.Map<ColorSource, ShadeValueDest>(new ColorSource { Tint = null }).Tint.Should().Be(Shade.Red);
    }

    [Fact]
    public void Released_1_3_1_result_an_enum_with_other_names_and_equal_values_keeps_its_number()
    {
        var mapper = MapperFor(p =>
            p.Pair<PlainColorSource, HueDest>().ForMember(d => d.Tint, o => o.NullSubstitute(Hue.Crimson)));

        mapper.Map<PlainColorSource, HueDest>(new PlainColorSource { Tint = Color.Green }).Tint.Should().Be(Hue.Lime);
    }

    [Fact]
    public void An_enum_with_other_names_into_a_nullable_enum_fails_as_the_plain_member_does()
    {
        var plain = MapperFor(p => p.Pair<PlainColorSource, HueNullableDest>());
        var substituted = MapperFor(p => p.Pair<PlainColorSource, HueNullableDest>()
            .ForMember(d => d.Tint, o => o.NullSubstitute(Hue.Crimson)));
        var source = new PlainColorSource { Tint = Color.Green };

        var plainFailure = Record.Exception(() => plain.Map<PlainColorSource, HueNullableDest>(source));
        var substitutedFailure = Record.Exception(() => substituted.Map<PlainColorSource, HueNullableDest>(source));

        plainFailure.Should().BeOfType<DeltaMapperException>();
        substitutedFailure.Should().BeOfType<DeltaMapperException>();
    }

    [Fact]
    public void A_non_null_value_converts_through_a_registered_type_converter()
    {
        var mapper = MapperConfiguration.Create(cfg => cfg
            .CreateTypeConverter<string, int>(int.Parse)
            .AddProfile(new InlineProfile(p =>
                p.Pair<CodeSource, CodeDest>().ForMember(d => d.Code, o => o.NullSubstitute(-1))))).CreateMapper();

        mapper.Map<CodeSource, CodeDest>(new CodeSource { Code = "42" }).Code.Should().Be(42);
        mapper.Map<CodeSource, CodeDest>(new CodeSource { Code = null }).Code.Should().Be(-1);
    }

    [Fact]
    public void Released_1_3_1_result_a_collection_held_as_its_destination_type_is_assigned_without_an_element_map()
    {
        var mapper = MapperFor(p => p.Pair<BaseItemsSource, DerivedItemsDest>()
            .ForMember(d => d.Items, o => o.NullSubstitute(new List<DerivedItem>())));
        var held = new List<DerivedItem> { new() };

        mapper.Map<BaseItemsSource, DerivedItemsDest>(new BaseItemsSource { Items = held }).Items
            .Should().BeSameAs(held);
    }

    [Fact]
    public void Released_1_3_1_result_a_list_of_equal_element_types_is_the_same_instance()
    {
        var mapper = MapperFor(p => p.Pair<TextListSource, TextListDest>()
            .ForMember(d => d.Items, o => o.NullSubstitute(new List<string>())));
        var held = new List<string> { "a" };

        mapper.Map<TextListSource, TextListDest>(new TextListSource { Items = held }).Items.Should().BeSameAs(held);
    }

    [Fact]
    public void Released_1_3_1_result_a_dictionary_of_equal_types_is_the_same_instance()
    {
        var mapper = MapperFor(p => p.Pair<TextMapSource, TextMapDest>()
            .ForMember(d => d.Items, o => o.NullSubstitute(new Dictionary<string, string>())));
        var held = new Dictionary<string, string> { ["a"] = "b" };

        mapper.Map<TextMapSource, TextMapDest>(new TextMapSource { Items = held }).Items.Should().BeSameAs(held);
    }

    [Fact]
    public void Released_1_3_1_result_a_value_of_the_member_type_skips_a_registered_type_converter()
    {
        var converted = 0;
        var mapper = MapperConfiguration.Create(cfg => cfg
            .CreateTypeConverter<object, string>(value => { converted++; return "converted"; })
            .AddProfile(new InlineProfile(p => p.Pair<ObjectLabelSource, LabelDest>()
                .ForMember(d => d.Label, o => o.NullSubstitute("n/a"))))).CreateMapper();

        mapper.Map<ObjectLabelSource, LabelDest>(new ObjectLabelSource { Label = "held" }).Label.Should().Be("held");
        converted.Should().Be(0);
    }

    [Fact]
    public void Released_1_3_1_result_a_value_of_the_member_type_skips_a_registered_pair()
    {
        var mapper = MapperFor(p =>
        {
            p.Pair<Animal, Dog>();
            p.Pair<AnimalHolder, DogHolder>().ForMember(d => d.Pet, o => o.NullSubstitute(new Dog()));
        });
        var held = new Dog { Name = "Rex" };

        mapper.Map<AnimalHolder, DogHolder>(new AnimalHolder { Pet = held }).Pet.Should().BeSameAs(held);
    }

    [Fact]
    public void Released_1_3_1_result_an_object_holding_the_member_type_needs_no_registered_pair()
    {
        var mapper = MapperFor(p =>
            p.Pair<ObjectHolder, DogHolder>().ForMember(d => d.Pet, o => o.NullSubstitute(new Dog())));
        var held = new Dog { Name = "Rex" };

        mapper.Map<ObjectHolder, DogHolder>(new ObjectHolder { Pet = held }).Pet.Should().BeSameAs(held);
    }
}
