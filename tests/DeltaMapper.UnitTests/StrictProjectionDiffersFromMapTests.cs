using System.Collections.Immutable;
using DeltaMapper.Configuration;
using FluentAssertions;
using Xunit;

namespace DeltaMapper.UnitTests;

/// <summary>ProjectionDiffersFromMap reports a member exactly when Map and ProjectTo outcomes differ.</summary>
public class StrictProjectionDiffersFromMapTests
{
    public enum Hue { Red, Green }

    public class Measure
    {
        public long Big { get; set; } = 7;
        public long? MaybeBig { get; set; } = 7;
        public int Small { get; set; } = 7;
        public decimal Price { get; set; } = 7;
        public Hue Colour { get; set; } = Hue.Green;
        public int Code { get; set; } = 1;
        public string Text { get; set; } = "7";
    }

    public class SmallBig { public int Big { get; set; } }
    public class MaybeSmall { public int? MaybeBig { get; set; } }
    public class WideSmall { public long Small { get; set; } }
    public class SameSmall { public int Small { get; set; } }
    public class DoublePrice { public double Price { get; set; } }
    public class CodeColour { public int Colour { get; set; } }
    public class ColourCode { public Hue Code { get; set; } }
    public class TextInt { public int Text { get; set; } }
    public class GuidText { public Guid Text { get; set; } }
    public class Wrapper { public Measure Inner { get; set; } = new(); }
    public class FlatSmall { public long InnerSmall { get; set; } }
    public class FlatBig { public int InnerBig { get; set; } }
    public class MaybeCountSource { public int? MaybeCount { get; set; } }
    public class IntCount { public int Count { get; set; } }
    public class IntValue { public int Value { get; set; } }
    public class LongValue { public long Value { get; set; } }

    public struct PriceIn { public int Amount { get; set; } }
    public struct PriceOut { public int Amount { get; set; } }
    public class Order { public PriceIn Price { get; set; } = new() { Amount = 5 }; }
    public class OrderDto { public PriceOut Price { get; set; } }

    public class Leaf { public int Value { get; set; } = 7; }
    public class LeafDto { public int Value { get; set; } }
    public class Holder { public Leaf Leaf { get; set; } = new(); public List<Leaf> Leaves { get; set; } = [new()]; }
    public class HolderDto { public LeafDto Leaf { get; set; } = new(); }
    public class LeavesDto { public List<LeafDto> Leaves { get; set; } = []; }
    public class ImmutableLeaves { public ImmutableArray<Leaf> Items { get; set; } = [new()]; }
    public class LeafItems { public List<LeafDto> Items { get; set; } = []; }

    private const string Throws = "throws";

    private sealed record ParityCase(
        bool Reported, Func<MapperConfiguration> Build, Func<MapperConfiguration, (object? Map, object? Project)> Run);

    private static ParityCase Case<TSource, TDestination>(
        bool reported, TSource source, Func<TDestination, object?> member,
        Action<MapperConfigurationBuilder>? builder = null, Action<IMappingExpression<TSource, TDestination>>? configure = null)
        where TSource : class
        => new(reported,
            () => TestMappers.ConfigurationFor(maps =>
            {
                var map = maps.Add<TSource, TDestination>(MemberList.None);
                configure?.Invoke(map);
            }, builder),
            config => Outcomes(config, source, member));

    private static (object? Map, object? Project) Outcomes<TSource, TDestination>(
        MapperConfiguration config, TSource source, Func<TDestination, object?> member)
        where TSource : class
        => (Outcome(() => member(config.CreateMapper().Map<TSource, TDestination>(source))),
            Outcome(() => member(config.GetProjection<TSource, TDestination>().Compile()(source))));

    private static object? Outcome(Func<object?> member)
    {
        try
        {
            return member();
        }
        catch (Exception)
        {
            return Throws;
        }
    }

    private static readonly Dictionary<string, ParityCase> Cases = new()
    {
        ["long into int"] = Case<Measure, SmallBig>(true, new Measure(), d => d.Big),
        ["long? into int?"] = Case<Measure, MaybeSmall>(true, new Measure(), d => d.MaybeBig),
        ["decimal into double"] = Case<Measure, DoublePrice>(true, new Measure(), d => d.Price),
        ["enum into int"] = Case<Measure, CodeColour>(true, new Measure(), d => d.Colour),
        ["int into enum"] = Case<Measure, ColourCode>(true, new Measure(), d => d.Code),
        ["a flattened int into long"] = Case<Wrapper, FlatSmall>(true, new Wrapper(), d => d.InnerSmall),
        ["a flattened long into int"] = Case<Wrapper, FlatBig>(true, new Wrapper(), d => d.InnerBig),
        ["a struct into a struct, with a map"] = new(false,
            () => TestMappers.ConfigurationFor(maps =>
            {
                maps.Add<PriceIn, PriceOut>();
                maps.Add<Order, OrderDto>();
            }),
            config => Outcomes<Order, OrderDto>(config, new Order(), d => d.Price.Amount)),
        ["string into int under NullSubstitute, which Map and ProjectTo treat alike"] = Case<Measure, TextInt>(false, new Measure(), d => d.Text,
            configure: map => map.ForMember(d => d.Text, o => o.NullSubstitute(0))),
        ["a MapFrom of long into int"] = Case<Measure, IntValue>(true, new Measure(), d => d.Value,
            configure: map => map.ForMember(d => d.Value, o => o.MapFrom(s => s.Big))),
        ["a MapFrom of int into long"] = Case<Measure, LongValue>(true, new Measure(), d => d.Value,
            configure: map => map.ForMember(d => d.Value, o => o.MapFrom(s => s.Small))),
        ["a converter over a nested pair"] = new(true,
            () => TestMappers.ConfigurationFor(
                maps =>
                {
                    maps.Add<Holder, HolderDto>(MemberList.None);
                    maps.Add<Leaf, LeafDto>();
                },
                cfg => cfg.CreateTypeConverter<Leaf, LeafDto>(leaf => new LeafDto { Value = leaf.Value * 10 })),
            config => Outcomes<Holder, HolderDto>(config, new Holder(), d => d.Leaf.Value)),
        ["a converter over a collection pair"] = new(true,
            () => TestMappers.ConfigurationFor(
                maps =>
                {
                    maps.Add<Holder, LeavesDto>(MemberList.None);
                    maps.Add<Leaf, LeafDto>();
                },
                cfg => cfg.CreateTypeConverter<List<Leaf>, List<LeafDto>>(_ => [new LeafDto { Value = 70 }])),
            config => Outcomes<Holder, LeavesDto>(config, new Holder(), d => d.Leaves[0].Value)),
        ["string into Guid with no converter, which Map leaves and ProjectTo refuses"] =
            Case<Measure, GuidText>(true, new Measure(), d => d.Text),
        ["a converter ProjectTo cannot run"] = Case<Measure, GuidText>(
            true, new Measure { Text = "5b3c6b8f-6f6f-4c1b-9a43-0d1f0a3f7a11" }, d => d.Text,
            cfg => cfg.CreateTypeConverter<string, Guid>(Guid.Parse)),

        ["a MapFrom of int? into int, null at run time"] = Case<MaybeCountSource, IntCount>(false, new MaybeCountSource(), d => d.Count,
            configure: map => map.ForMember(d => d.Count, o => o.MapFrom(s => s.MaybeCount))),

        ["int into long, which Map widens"] = Case<Measure, WideSmall>(false, new Measure(), d => d.Small),
        ["the same type"] = Case<Measure, SameSmall>(false, new Measure(), d => d.Small),
        ["a MapFrom of the member's own type"] = Case<Measure, LongValue>(false, new Measure(), d => d.Value,
            configure: map => map.ForMember(d => d.Value, o => o.MapFrom(s => (long)s.Small))),
        ["a nested pair with a map"] = new(false,
            () => TestMappers.ConfigurationFor(maps =>
            {
                maps.Add<Holder, HolderDto>(MemberList.None);
                maps.Add<Leaf, LeafDto>();
            }),
            config => Outcomes<Holder, HolderDto>(config, new Holder(), d => d.Leaf.Value)),
    };

    public static TheoryData<string> CaseNames => new(Cases.Keys);

    private static void AssertRule(MapperConfiguration config) => config.AssertConfigurationIsValid(ValidationRules.ProjectionDiffersFromMap);

    [Fact]
    public void ProjectionDiffersFromMap_LongIntoInt_NamesTheMemberAndBothTypes()
    {
        var config = TestMappers.ConfigurationFor(maps => maps.Add<Measure, SmallBig>(MemberList.None));

        var act = () => AssertRule(config);

        act.Should().Throw<DeltaMapperException>()
            .WithMessage("*'Big'*'SmallBig'*(source: 'Measure')*'Int64'*'Int32'*Map*ProjectTo*");
    }

    [Fact]
    public void ProjectionDiffersFromMap_RuleNotRequested_PlainAssertPasses()
    {
        var config = TestMappers.ConfigurationFor(maps => maps.Add<Measure, SmallBig>(MemberList.None));

        var act = () => config.AssertConfigurationIsValid();

        act.Should().NotThrow();
    }

    [Fact]
    public void ProjectionDiffersFromMap_AConverter_SaysProjectToDoesNotRunIt()
    {
        var config = Cases["a converter over a nested pair"].Build();

        var act = () => AssertRule(config);

        act.Should().Throw<DeltaMapperException>().WithMessage("*'Leaf'*type converter*ProjectTo*");
    }

    [Fact]
    public void ProjectionDiffersFromMap_AMapFromNarrowing_SaysMapThrows()
    {
        var config = Cases["a MapFrom of long into int"].Build();

        var act = () => AssertRule(config);

        act.Should().Throw<DeltaMapperException>().WithMessage("*'Value'*MapFrom*'Int64'*'Int32'*Map throws*ProjectTo*");
    }

    [Fact]
    public void ProjectionDiffersFromMap_AMapFromOfAStructCollectionThatMapHandles_IsNotReportedAsAMapThrow()
    {
        var config = TestMappers.ConfigurationFor(maps =>
        {
            maps.Add<ImmutableLeaves, LeafItems>(MemberList.None).ForMember(d => d.Items, o => o.MapFrom(s => s.Items));
            maps.Add<Leaf, LeafDto>();
        });

        var act = () => AssertRule(config);
        var mapped = config.CreateMapper().Map<ImmutableLeaves, LeafItems>(new ImmutableLeaves());

        act.Should().NotThrow();
        mapped.Items.Should().ContainSingle().Which.Value.Should().Be(7);
    }

    [Theory]
    [MemberData(nameof(CaseNames))]
    public void ProjectionDiffersFromMap_ReportsAMemberExactlyWhenMapAndProjectToGiveDifferentOutcomes(string name)
    {
        var parity = Cases[name];
        var config = parity.Build();

        var rule = () => AssertRule(config);
        var (map, project) = parity.Run(config);

        Equals(map, project).Should().Be(!parity.Reported, "the case names whether Map and ProjectTo agree");
        if (parity.Reported)
            rule.Should().Throw<DeltaMapperException>();
        else
            rule.Should().NotThrow();
    }
}
