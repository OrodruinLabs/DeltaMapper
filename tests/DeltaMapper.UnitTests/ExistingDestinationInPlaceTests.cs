using DeltaMapper.Configuration;
using DeltaMapper.Middleware;
using DeltaMapper.Runtime;
using FluentAssertions;
using Xunit;

namespace DeltaMapper.UnitTests;

/// <summary>With the switch on, a constructed class with a settable member takes the passed instance.</summary>
public class ExistingDestinationInPlaceTests
{
    public class Visit { public int Id { get; set; } public string Label { get; set; } = ""; }

    public class MixedVisit { public int Id { get; set; } public string Label { get; init; } = ""; }

    public class InitOnlyVisit { public int Id { get; init; } public string Label { get; init; } = ""; }

    public class ParameterizedVisit
    {
        public ParameterizedVisit(string label) => Label = label;
        public int Id { get; set; }
        public string Label { get; set; }
    }

    public class ReadOnlyParameterVisit
    {
        public ReadOnlyParameterVisit(string label) => Label = label;
        public int Id { get; set; }
        public string Label { get; }
    }

    public record InitParameterVisit(string Label)
    {
        public int Id { get; set; }
    }

    public class InternalSetVisit { public int Id { get; internal set; } public string Label { get; init; } = ""; }

    public class InternalParameterVisit
    {
        public InternalParameterVisit(string label) => Label = label;
        public int Id { get; set; }
        public string Label { get; internal set; }
    }

    public class ConditionalVisit
    {
        public ConditionalVisit(string label) => Label = label;
        public int Id { get; set; }
        public string Label { get; set; }
    }

    public class VisitOrder { public Visit Visit { get; set; } = new(); public int Number { get; set; } }

    public class ParameterizedVisitOrder
    {
        public ParameterizedVisitOrder(int number) => Number = number;
        public int Number { get; set; }
        public ParameterizedVisit? Visit { get; set; }
    }

    public class VisitWithNote
    {
        public int Id { get; set; }
        public string Note { get; init; } = "";
    }

    private sealed class PassThrough : IMappingMiddleware
    {
        public object Map(object source, Type destType, MapperContext ctx, Func<object> next) => next();
    }

    private int _resolved;

    private string CountedLabel(Visit source)
    {
        _resolved++;
        return source.Label;
    }

    private static Visit Source() => new() { Id = 3, Label = "VIP" };

    private static IMapper InPlaceMapper(Action<MapsProfile> maps, Action<MapperConfigurationBuilder>? builder = null)
        => TestMappers.ConfigurationFor(maps, cfg =>
        {
            cfg.FillExistingDestinationsInPlace();
            builder?.Invoke(cfg);
        }).CreateMapper();

    [Fact]
    public void Map_MixedTypeWithExisting_FillsTheInstanceAndKeepsItsInitMember()
    {
        var mapper = InPlaceMapper(p => p.Add<Visit, MixedVisit>());
        var existing = new MixedVisit { Id = 1, Label = "old" };

        var result = mapper.Map(Source(), existing);

        result.Should().BeSameAs(existing);
        (existing.Id, existing.Label).Should().Be((3, "old"));
    }

    [Fact]
    public void Map_MixedTypeWithoutExisting_BuildsANewInstanceWithItsInitMember()
    {
        var mapper = InPlaceMapper(p => p.Add<Visit, MixedVisit>());

        var result = mapper.Map<MixedVisit>(Source());

        (result.Id, result.Label).Should().Be((3, "VIP"));
    }

    [Fact]
    public void Map_InitOnlyTypeWithExisting_StillReturnsANewInstance()
    {
        var mapper = InPlaceMapper(p => p.Add<Visit, InitOnlyVisit>());
        var existing = new InitOnlyVisit { Id = 1, Label = "old" };

        var result = mapper.Map(Source(), existing);

        result.Should().NotBeSameAs(existing);
        (result.Id, result.Label).Should().Be((3, "VIP"));
        (existing.Id, existing.Label).Should().Be((1, "old"));
    }

    [Fact]
    public void Map_ConstructorParameterWithASettableProperty_WritesTheValueToTheProperty()
    {
        var mapper = InPlaceMapper(p => p.Add<Visit, ParameterizedVisit>());
        var existing = new ParameterizedVisit("old") { Id = 1 };

        var result = mapper.Map(Source(), existing);

        result.Should().BeSameAs(existing);
        (existing.Id, existing.Label).Should().Be((3, "VIP"));
    }

    [Fact]
    public void Map_ConstructorParameterWithoutASettableProperty_KeepsTheInstanceValue()
    {
        var mapper = InPlaceMapper(p => p.Add<Visit, ReadOnlyParameterVisit>());
        var existing = new ReadOnlyParameterVisit("old") { Id = 1 };

        var result = mapper.Map(Source(), existing);

        result.Should().BeSameAs(existing);
        (existing.Id, existing.Label).Should().Be((3, "old"));
    }

    [Fact]
    public void Map_ConstructorParameterOfAnInitProperty_KeepsTheInstanceValue()
    {
        var mapper = InPlaceMapper(p => p.Add<Visit, InitParameterVisit>());
        var existing = new InitParameterVisit("old") { Id = 1 };

        var result = mapper.Map(Source(), existing);

        result.Should().BeSameAs(existing);
        (existing.Id, existing.Label).Should().Be((3, "old"));
    }

    [Fact]
    public void Map_InitMemberWithMapFromAndExisting_DoesNotRunTheResolver()
    {
        var mapper = InPlaceMapper(p => p.Add<Visit, VisitWithNote>()
            .ForMember(d => d.Note, o => o.MapFrom(s => CountedLabel(s))));
        var existing = new VisitWithNote { Id = 1, Note = "old" };

        mapper.Map(Source(), existing);

        _resolved.Should().Be(0);
        existing.Note.Should().Be("old");
    }

    [Fact]
    public void Patch_MixedType_ReturnsTheSameInstanceAndOnlyTheSettableChange()
    {
        var mapper = InPlaceMapper(p => p.Add<Visit, MixedVisit>());
        var existing = new MixedVisit { Id = 1, Label = "old" };

        var diff = mapper.Patch(Source(), existing);

        diff.Result.Should().BeSameAs(existing);
        diff.Changes.Select(c => c.PropertyName).Should().Equal("Id");
    }

    [Fact]
    public void Map_MixedTypeThroughMiddleware_FillsTheInstance()
    {
        var mapper = InPlaceMapper(p => p.Add<Visit, MixedVisit>(), cfg => cfg.Use<PassThrough>());
        var existing = new MixedVisit { Id = 1, Label = "old" };

        var result = mapper.Map(Source(), existing);

        result.Should().BeSameAs(existing);
        (existing.Id, existing.Label).Should().Be((3, "old"));
    }

    [Fact]
    public void Map_MixedTypeWithTheSwitchOff_BuildsANewInstance()
    {
        var mapper = TestMappers.MapperFor(p => p.Add<Visit, MixedVisit>());
        var existing = new MixedVisit { Id = 1, Label = "old" };

        var result = mapper.Map(Source(), existing);

        result.Should().NotBeSameAs(existing);
        (result.Id, result.Label).Should().Be((3, "VIP"));
        (existing.Id, existing.Label).Should().Be((1, "old"));
    }

    [Fact]
    public void Map_InternalSetterWithAnInitMember_FillsTheInstanceAndKeepsItsInitMember()
    {
        var mapper = InPlaceMapper(p => p.Add<Visit, InternalSetVisit>());
        var existing = new InternalSetVisit { Id = 1, Label = "old" };

        var result = mapper.Map(Source(), existing);

        result.Should().BeSameAs(existing);
        (existing.Id, existing.Label).Should().Be((3, "old"));
    }

    [Fact]
    public void Map_ConstructorParameterWithAnInternalSetter_WritesTheValueToTheProperty()
    {
        var mapper = InPlaceMapper(p => p.Add<Visit, InternalParameterVisit>());
        var existing = new InternalParameterVisit("old") { Id = 1 };

        var result = mapper.Map(Source(), existing);

        result.Should().BeSameAs(existing);
        (existing.Id, existing.Label).Should().Be((3, "VIP"));
    }

    [Fact]
    public void Map_ConditionSkipsAConstructorParameterWithASettableProperty_InPlaceKeepsTheOldValue()
    {
        var mapper = InPlaceMapper(p => p.Add<Visit, ConditionalVisit>()
            .ForMember(d => d.Label, o => o.Condition(_ => false)));
        var existing = new ConditionalVisit("old") { Id = 1 };

        var result = mapper.Map(Source(), existing);

        result.Should().BeSameAs(existing);
        (existing.Id, existing.Label).Should().Be((3, "old"));
    }

    [Fact]
    public void Map_ConditionSkipsAConstructorParameterWithASettableProperty_NewInstanceGetsTheParameterFallback()
    {
        var mapper = InPlaceMapper(p => p.Add<Visit, ConditionalVisit>()
            .ForMember(d => d.Label, o => o.Condition(_ => false)));

        var built = mapper.Map<ConditionalVisit>(Source());

        built.Id.Should().Be(3);
        built.Label.Should().BeNull();
    }

    [Fact]
    public void Map_BeforeAndAfterMapOnAnInPlaceDestination_SeeThePassedInstance()
    {
        var seen = new List<(string Hook, int Id)>();
        var existing = new MixedVisit { Id = 1, Label = "old" };
        var mapper = InPlaceMapper(p => p.Add<Visit, MixedVisit>()
            .BeforeMap((_, destination) => seen.Add(("before", destination.Id)))
            .AfterMap((_, destination) =>
            {
                seen.Add(("after", destination.Id));
                destination.Should().BeSameAs(existing);
            }));

        mapper.Map(Source(), existing);

        seen.Should().Equal(("before", 1), ("after", 3));
    }

    [Fact]
    public void Map_ParentFilledInPlace_MapsItsNestedConstructedChildIntoANewInstance()
    {
        var mapper = InPlaceMapper(p =>
        {
            p.Add<VisitOrder, ParameterizedVisitOrder>();
            p.Add<Visit, ParameterizedVisit>();
        });
        var oldChild = new ParameterizedVisit("old") { Id = 1 };
        var existing = new ParameterizedVisitOrder(1) { Visit = oldChild };

        var result = mapper.Map(new VisitOrder { Visit = Source(), Number = 9 }, existing);

        result.Should().BeSameAs(existing);
        existing.Number.Should().Be(9);
        existing.Visit.Should().NotBeSameAs(oldChild);
        (existing.Visit!.Id, existing.Visit.Label).Should().Be((3, "VIP"));
        (oldChild.Id, oldChild.Label).Should().Be((1, "old"));
    }
}
