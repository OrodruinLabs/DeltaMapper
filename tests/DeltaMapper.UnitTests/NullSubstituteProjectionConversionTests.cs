using FluentAssertions;
using Xunit;

namespace DeltaMapper.UnitTests;

/// <summary>ProjectTo converts a non-null NullSubstitute source as the member without one does.</summary>
public class NullSubstituteProjectionConversionTests
{
    public class Inner { public string Name { get; set; } = ""; }
    public class InnerDto { public string Name { get; set; } = ""; }
    public class Outer { public Inner? Inner { get; set; } }
    public class OuterDto { public InnerDto? Inner { get; set; } }
    public class ListOuter { public List<Inner>? Items { get; set; } }
    public class ListOuterDto { public List<InnerDto>? Items { get; set; } }

    public class ArrayOuterDto { public InnerDto[]? Items { get; set; } }
    public class InterfaceListOuter { public IList<Inner>? Items { get; set; } }
    public class Animal { }
    public class Dog : Animal { }
    public class DogKennel { public IEnumerable<Dog>? Residents { get; set; } }
    public class DogArrayKennel { public Dog[]? Residents { get; set; } }
    public class AnimalListKennel { public IList<Animal>? Residents { get; set; } }
    public class AnimalKennel { public IEnumerable<Animal>? Residents { get; set; } }
    public class Node { public string Name { get; set; } = ""; public Node? Child { get; set; } }
    public class NodeDto { public string Name { get; set; } = ""; public NodeDto? Child { get; set; } }
    public class ConcreteListOuter { public List<Inner>? Items { get; set; } }

    public enum Color { Red, Green }
    public enum SmallColor : byte { Red, Green }
    public enum Shade { Green = 10, Red = 20 }
    public class SmallColorSource { public SmallColor Tint { get; set; } }
    public class ColorSource { public Color? Tint { get; set; } }
    public class ShadeDest { public Shade? Tint { get; set; } }
    public class ShadeValueDest { public Shade Tint { get; set; } }

    public enum RowColor { Red, Green, Blue }
    public enum RowShade { Blue, Green, Red }
    public enum RowHue { Crimson, Lime, Navy }
    public enum RowByteShade : byte { Blue, Green, Red }
    public class RowSource { public RowColor Tint { get; set; } }
    public class RowNullableSource { public RowColor? Tint { get; set; } }
    public class RowShadeDest { public RowShade Tint { get; set; } }
    public class RowNullableShadeDest { public RowShade? Tint { get; set; } }
    public class RowHueDest { public RowHue Tint { get; set; } }
    public class RowNullableHueDest { public RowHue? Tint { get; set; } }
    public class RowByteShadeDest { public RowByteShade Tint { get; set; } }

    private sealed class InlineProfile : Profile
    {
        public InlineProfile(Action<InlineProfile> declare) => declare(this);

        public IMappingExpression<TSrc, TDst> Pair<TSrc, TDst>() => CreateMap<TSrc, TDst>();
    }

    private static TDst Project<TSrc, TDst>(TSrc source, Action<InlineProfile> declare)
        where TSrc : class where TDst : class
    {
        var config = MapperConfiguration.Create(cfg => cfg.AddProfile(new InlineProfile(declare)));
        return new[] { source }.AsQueryable().Select(config.GetProjection<TSrc, TDst>()).Single();
    }

    private static TDst ProjectRow<TSrc, TDst, TMember>(
        TSrc source, System.Linq.Expressions.Expression<Func<TDst, TMember>> member, TMember substitute)
        where TSrc : class where TDst : class
        => Project<TSrc, TDst>(source, p => p.Pair<TSrc, TDst>().ForMember(member, o => o.NullSubstitute(substitute)));

    private static readonly InnerDto Substitute = new() { Name = "none" };

    private static void NestedProfile(InlineProfile p)
    {
        p.Pair<Inner, InnerDto>();
        p.Pair<Outer, OuterDto>().ForMember(d => d.Inner, o => o.NullSubstitute(Substitute));
    }

    private static void ListProfile(InlineProfile p)
    {
        p.Pair<Inner, InnerDto>();
        p.Pair<ListOuter, ListOuterDto>().ForMember(d => d.Items, o => o.NullSubstitute(new List<InnerDto>()));
    }

    [Fact]
    public void A_non_null_nested_value_projects_through_the_registered_pair()
        => Project<Outer, OuterDto>(new Outer { Inner = new Inner { Name = "x" } }, NestedProfile)
            .Inner.Should().BeOfType<InnerDto>().Which.Name.Should().Be("x");

    [Fact]
    public void A_null_nested_value_gives_the_substitute()
        => Project<Outer, OuterDto>(new Outer(), NestedProfile).Inner.Should().BeSameAs(Substitute);

    [Fact]
    public void A_non_null_list_projects_each_element_through_the_registered_pair()
        => Project<ListOuter, ListOuterDto>(new ListOuter { Items = [new Inner { Name = "a" }, new Inner { Name = "b" }] }, ListProfile)
            .Items.Should().Equal(
                new[] { "a", "b" }, (dto, name) => dto.Name == name);

    [Fact]
    public void A_null_list_gives_the_substitute()
    {
        var substitute = new List<InnerDto> { new() { Name = "none" } };
        Project<ListOuter, ListOuterDto>(new ListOuter(), p =>
        {
            p.Pair<Inner, InnerDto>();
            p.Pair<ListOuter, ListOuterDto>().ForMember(d => d.Items, o => o.NullSubstitute(substitute));
        }).Items.Should().BeSameAs(substitute);
    }

    [Fact]
    public void A_nullable_enum_into_a_nullable_enum_projects_by_name()
        => Project<ColorSource, ShadeDest>(new ColorSource { Tint = Color.Green }, p =>
            p.Pair<ColorSource, ShadeDest>().ForMember(d => d.Tint, o => o.NullSubstitute(Shade.Red)))
            .Tint.Should().Be(Shade.Green);

    [Fact]
    public void A_nullable_enum_into_an_enum_projects_its_number()
        => Project<ColorSource, ShadeValueDest>(new ColorSource { Tint = Color.Green }, p =>
            p.Pair<ColorSource, ShadeValueDest>().ForMember(d => d.Tint, o => o.NullSubstitute(Shade.Red)))
            .Tint.Should().Be((Shade)(int)Color.Green);

    [Fact]
    public void An_enum_with_another_underlying_type_keeps_its_number_as_Map_does()
        => Project<SmallColorSource, ShadeValueDest>(new SmallColorSource { Tint = SmallColor.Green }, p =>
            p.Pair<SmallColorSource, ShadeValueDest>().ForMember(d => d.Tint, o => o.NullSubstitute(Shade.Red)))
            .Tint.Should().Be((Shade)(int)SmallColor.Green);

    [Fact]
    public void Released_1_3_1_result_a_list_the_member_type_can_hold_keeps_its_instance()
    {
        var items = new List<Inner> { new() { Name = "a" } };

        Project<InterfaceListOuter, ConcreteListOuter>(new InterfaceListOuter { Items = items }, p =>
            p.Pair<InterfaceListOuter, ConcreteListOuter>().ForMember(d => d.Items, o => o.NullSubstitute(new List<Inner>())))
            .Items.Should().BeSameAs(items);
    }

    [Fact]
    public void A_non_null_list_projects_into_an_array_destination()
        => Project<ListOuter, ArrayOuterDto>(new ListOuter { Items = [new Inner { Name = "a" }] }, p =>
        {
            p.Pair<Inner, InnerDto>();
            p.Pair<ListOuter, ArrayOuterDto>().ForMember(d => d.Items, o => o.NullSubstitute(Array.Empty<InnerDto>()));
        }).Items.Should().ContainSingle().Which.Name.Should().Be("a");

    [Fact]
    public void A_null_list_gives_the_substitute_in_an_array_destination()
    {
        var substitute = new[] { new InnerDto { Name = "none" } };
        Project<ListOuter, ArrayOuterDto>(new ListOuter(), p =>
        {
            p.Pair<Inner, InnerDto>();
            p.Pair<ListOuter, ArrayOuterDto>().ForMember(d => d.Items, o => o.NullSubstitute(substitute));
        }).Items.Should().BeSameAs(substitute);
    }

    [Fact]
    public void A_null_substitute_on_a_nested_member_gives_null_for_a_null_source()
        => Project<Outer, OuterDto>(new Outer(), p =>
        {
            p.Pair<Inner, InnerDto>();
            p.Pair<Outer, OuterDto>().ForMember(d => d.Inner, o => o.NullSubstitute(null));
        }).Inner.Should().BeNull();

    [Fact]
    public void A_null_substitute_on_a_nested_member_still_maps_a_non_null_source()
        => Project<Outer, OuterDto>(new Outer { Inner = new Inner { Name = "x" } }, p =>
        {
            p.Pair<Inner, InnerDto>();
            p.Pair<Outer, OuterDto>().ForMember(d => d.Inner, o => o.NullSubstitute(null));
        }).Inner.Should().BeOfType<InnerDto>().Which.Name.Should().Be("x");

    [Fact]
    public void An_interface_declared_list_projects_each_element_with_a_substitute_of_the_member_type()
        => Project<InterfaceListOuter, ListOuterDto>(
            new InterfaceListOuter { Items = new List<Inner> { new() { Name = "a" } } }, InterfaceListProfile(new List<InnerDto>()))
            .Items.Should().ContainSingle().Which.Name.Should().Be("a");

    [Fact]
    public void An_interface_declared_null_list_gives_the_substitute()
    {
        var substitute = new List<InnerDto> { new() { Name = "none" } };

        Project<InterfaceListOuter, ListOuterDto>(new InterfaceListOuter(), InterfaceListProfile(substitute))
            .Items.Should().BeSameAs(substitute);
    }

    [Fact]
    public void An_interface_declared_list_projects_each_element_with_a_null_substitute()
        => Project<InterfaceListOuter, ListOuterDto>(
            new InterfaceListOuter { Items = new List<Inner> { new() { Name = "a" } } }, InterfaceListProfile(null))
            .Items.Should().ContainSingle().Which.Name.Should().Be("a");

    [Fact]
    public void A_self_referential_member_is_omitted_even_for_a_null_source()
    {
        var dto = Project<Node, NodeDto>(new Node { Name = "root" }, p =>
            p.Pair<Node, NodeDto>().ForMember(d => d.Child, o => o.NullSubstitute(new NodeDto { Name = "none" })));

        dto.Child.Should().BeNull();
    }

    [Fact]
    public void Released_1_3_1_result_a_covariant_sequence_keeps_its_instance()
    {
        var dogs = new List<Dog> { new() };

        Project<DogKennel, AnimalKennel>(new DogKennel { Residents = dogs }, p =>
            p.Pair<DogKennel, AnimalKennel>().ForMember(d => d.Residents, o => o.NullSubstitute(new List<Dog>())))
            .Residents.Should().BeSameAs(dogs);
    }

    [Fact]
    public void Released_1_3_1_result_an_array_source_into_an_interface_list_keeps_its_instance()
    {
        var dogs = new[] { new Dog() };

        Project<DogArrayKennel, AnimalListKennel>(new DogArrayKennel { Residents = dogs }, p =>
            p.Pair<DogArrayKennel, AnimalListKennel>().ForMember(d => d.Residents, o => o.NullSubstitute(Array.Empty<Dog>())))
            .Residents.Should().BeSameAs(dogs);
    }

    private static Action<InlineProfile> InterfaceListProfile(List<InnerDto>? substitute) => p =>
    {
        p.Pair<Inner, InnerDto>();
        p.Pair<InterfaceListOuter, ListOuterDto>().ForMember(d => d.Items, o => o.NullSubstitute(substitute));
    };

    [Fact]
    public void Released_1_3_1_result_a_null_substitute_keeps_the_number_of_a_nullable_enum_into_a_nullable_enum()
        => ProjectRow<RowNullableSource, RowNullableShadeDest, RowShade?>(
            new RowNullableSource { Tint = RowColor.Red }, d => d.Tint, null).Tint.Should().Be(RowShade.Blue);

    [Fact]
    public void Released_1_3_1_result_a_null_substitute_keeps_the_number_of_a_nullable_enum_with_other_names()
        => ProjectRow<RowNullableSource, RowNullableHueDest, RowHue?>(
            new RowNullableSource { Tint = RowColor.Red }, d => d.Tint, null).Tint.Should().Be(RowHue.Crimson);

    [Fact]
    public void Released_1_3_1_result_a_substitute_of_the_source_enum_converts_by_number_into_a_nullable_enum()
    {
        ProjectSourceEnumSubstitute<RowNullableShadeDest, RowShade?>(new RowNullableSource { Tint = RowColor.Red }, d => d.Tint)
            .Should().Be(RowShade.Blue);
        ProjectSourceEnumSubstitute<RowNullableShadeDest, RowShade?>(new RowNullableSource(), d => d.Tint)
            .Should().Be(RowShade.Red);
    }

    [Fact]
    public void Released_1_3_1_result_a_substitute_of_the_source_enum_converts_by_number_into_another_underlying_type()
    {
        ProjectSourceEnumSubstitute<RowByteShadeDest, RowByteShade>(new RowNullableSource { Tint = RowColor.Red }, d => d.Tint)
            .Should().Be(RowByteShade.Blue);
        ProjectSourceEnumSubstitute<RowByteShadeDest, RowByteShade>(new RowNullableSource(), d => d.Tint)
            .Should().Be(RowByteShade.Red);
    }

    [Fact]
    public void A_substitute_of_the_member_type_projects_by_name_into_another_underlying_type()
        => ProjectRow<RowNullableSource, RowByteShadeDest, RowByteShade>(
            new RowNullableSource { Tint = RowColor.Red }, d => d.Tint, RowByteShade.Green).Tint.Should().Be(RowByteShade.Red);

    private static TMember ProjectSourceEnumSubstitute<TDst, TMember>(
        RowNullableSource source, System.Linq.Expressions.Expression<Func<TDst, TMember>> member) where TDst : class
    {
        var projected = Project<RowNullableSource, TDst>(source, p =>
            p.Pair<RowNullableSource, TDst>().ForMember(member, o => o.NullSubstitute(RowColor.Blue)));
        return member.Compile()(projected);
    }

    // The eight rows: a non-null source converts by number unless both members are nullable; Red throughout.

    [Fact]
    public void Row_1_an_enum_into_an_enum_keeps_its_number()
        => ProjectRow<RowSource, RowShadeDest, RowShade>(new RowSource { Tint = RowColor.Red }, d => d.Tint, RowShade.Green)
            .Tint.Should().Be(RowShade.Blue);

    [Fact]
    public void Row_2_a_nullable_enum_into_an_enum_keeps_its_number_and_a_null_gives_the_substitute()
    {
        ProjectRow<RowNullableSource, RowShadeDest, RowShade>(
            new RowNullableSource { Tint = RowColor.Red }, d => d.Tint, RowShade.Green).Tint.Should().Be(RowShade.Blue);
        ProjectRow<RowNullableSource, RowShadeDest, RowShade>(
            new RowNullableSource { Tint = null }, d => d.Tint, RowShade.Green).Tint.Should().Be(RowShade.Green);
    }

    [Fact]
    public void Row_3_an_enum_into_a_nullable_enum_keeps_its_number()
        => ProjectRow<RowSource, RowNullableShadeDest, RowShade?>(new RowSource { Tint = RowColor.Red }, d => d.Tint, RowShade.Green)
            .Tint.Should().Be(RowShade.Blue);

    [Fact]
    public void Row_4_a_nullable_enum_into_a_nullable_enum_projects_by_name_and_a_null_gives_the_substitute()
    {
        ProjectRow<RowNullableSource, RowNullableShadeDest, RowShade?>(
            new RowNullableSource { Tint = RowColor.Red }, d => d.Tint, RowShade.Green).Tint.Should().Be(RowShade.Red);
        ProjectRow<RowNullableSource, RowNullableShadeDest, RowShade?>(
            new RowNullableSource { Tint = null }, d => d.Tint, RowShade.Green).Tint.Should().Be(RowShade.Green);
    }

    [Fact]
    public void Row_5_an_enum_with_other_names_into_an_enum_keeps_its_number()
        => ProjectRow<RowSource, RowHueDest, RowHue>(new RowSource { Tint = RowColor.Red }, d => d.Tint, RowHue.Navy)
            .Tint.Should().Be(RowHue.Crimson);

    [Fact]
    public void Row_6_a_nullable_enum_with_other_names_into_an_enum_keeps_its_number()
        => ProjectRow<RowNullableSource, RowHueDest, RowHue>(
            new RowNullableSource { Tint = RowColor.Red }, d => d.Tint, RowHue.Navy).Tint.Should().Be(RowHue.Crimson);

    [Fact]
    public void Row_7_an_enum_with_other_names_into_a_nullable_enum_keeps_its_number()
        => ProjectRow<RowSource, RowNullableHueDest, RowHue?>(new RowSource { Tint = RowColor.Red }, d => d.Tint, RowHue.Navy)
            .Tint.Should().Be(RowHue.Crimson);

    [Fact]
    public void Row_8_a_nullable_enum_with_other_names_into_a_nullable_enum_projects_null_as_the_plain_member_does()
        => ProjectRow<RowNullableSource, RowNullableHueDest, RowHue?>(
            new RowNullableSource { Tint = RowColor.Red }, d => d.Tint, RowHue.Navy).Tint.Should().BeNull();
}
