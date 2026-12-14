using DeltaMapper.Configuration;
using FluentAssertions;
using Xunit;

namespace DeltaMapper.UnitTests;

/// <summary>NonPublicAccessors reports a name match that crosses an accessor that is not public.</summary>
public class StrictNonPublicAccessorsTests
{
    public class PublicSource { public string Name { get; set; } = "carried"; }
    public class PrivateGetSource { private string _name = "carried"; public string Name { private get => _name; set => _name = value; } }
    public class InternalGetSource { public string Name { internal get; set; } = "carried"; }
    public class PublicDestination { public string Name { get; set; } = ""; }
    public class PrivateSetDestination { public string Name { get; private set; } = ""; }
    public class InternalSetDestination { public string Name { get; internal set; } = ""; }
    public class ProtectedSetDestination { public string Name { get; protected set; } = ""; }
    public class InitDestination { public string Name { get; init; } = ""; }
    public class GetOnlyDestination { public string Name { get; } = ""; }

    public class WrapperOfPrivateGet { public PrivateGetSource Inner { get; set; } = new(); }
    public class FlatDestination { public string InnerName { get; set; } = ""; }
    public class IncludingSource { public PrivateGetSource Body { get; set; } = new(); }

    public record NameRecord(string Name);

    public class FlatCustomerSource { public string CustomerName { get; set; } = "carried"; }
    public class PrivateGetFlatCustomerSource
    {
        private string _customerName = "carried";
        public string CustomerName { private get => _customerName; set => _customerName = value; }
    }
    public class CustomerName { public string Name { get; set; } = ""; }
    public class PrivateSetCustomerName { public string Name { get; private set; } = ""; }
    public class UnflattenedDestination { public CustomerName Customer { get; set; } = new(); }
    public class PrivateNestedSetDestination { public PrivateSetCustomerName Customer { get; set; } = new(); }
    public class PrivateContainerSetDestination { public CustomerName Customer { get; private set; } = new(); }

    private sealed record ParityCase(bool Reported, Func<MapperConfiguration> Build, Func<IMapper, bool> MapCarriesTheValue);

    private static ParityCase Case<TSource, TDestination>(
        bool reported, Func<TDestination, string?> name, Action<IMappingExpression<TSource, TDestination>>? configure = null)
        where TSource : class, new()
        => new(reported,
            () => TestMappers.ConfigurationFor(maps =>
            {
                var map = maps.Add<TSource, TDestination>(MemberList.None);
                configure?.Invoke(map);
            }),
            mapper => name(mapper.Map<TSource, TDestination>(new TSource())) == "carried");

    private static readonly Dictionary<string, ParityCase> Cases = new()
    {
        ["public getter and setter"] = Case<PublicSource, PublicDestination>(false, d => d.Name),
        ["a private getter on the source"] = Case<PrivateGetSource, PublicDestination>(true, d => d.Name),
        ["an internal getter on the source"] = Case<InternalGetSource, PublicDestination>(true, d => d.Name),
        ["a private setter on the destination"] = Case<PublicSource, PrivateSetDestination>(true, d => d.Name),
        ["an internal setter on the destination"] = Case<PublicSource, InternalSetDestination>(true, d => d.Name),
        ["a protected setter on the destination"] = Case<PublicSource, ProtectedSetDestination>(true, d => d.Name),
        ["an init setter on the destination"] = Case<PublicSource, InitDestination>(false, d => d.Name),
        ["a private getter read through a flattened path"] = Case<WrapperOfPrivateGet, FlatDestination>(true, d => d.InnerName),
        ["a private getter read through an included member"] = Case<IncludingSource, PublicDestination>(true, d => d.Name,
            map => map.IncludeMembers(s => s.Body)),
        ["a private getter under NullSubstitute"] = Case<PrivateGetSource, PublicDestination>(true, d => d.Name,
            map => map.ForMember(d => d.Name, o => o.NullSubstitute("none"))),
        ["a private getter named by MapFrom"] = Case<PrivateGetSource, PublicDestination>(false, d => d.Name,
            map => map.ForMember(d => d.Name, o => o.MapFrom(_ => "carried"))),
        ["a private setter set by ForMember"] = Case<PublicSource, PrivateSetDestination>(false, d => d.Name,
            map => map.ForMember(d => d.Name, o => o.MapFrom(_ => "carried"))),
        ["a public getter and setter read and written by unflattening"] =
            Case<FlatCustomerSource, UnflattenedDestination>(false, d => d.Customer.Name),
        ["a private getter read by unflattening"] =
            Case<PrivateGetFlatCustomerSource, UnflattenedDestination>(true, d => d.Customer.Name),
        ["a private setter written by unflattening"] =
            Case<FlatCustomerSource, PrivateNestedSetDestination>(true, d => d.Customer.Name),
        ["a private setter on the unflattened member's own destination property"] =
            Case<FlatCustomerSource, PrivateContainerSetDestination>(true, d => d.Customer.Name),
        ["a constructor parameter"] = Case<PublicSource, NameRecord>(false, d => d.Name),
    };

    public static TheoryData<string> CaseNames => new(Cases.Keys);

    private static void AssertRule(MapperConfiguration config) => config.AssertConfigurationIsValid(ValidationRules.NonPublicAccessors);

    [Fact]
    public void NonPublicAccessors_PrivateGetter_NamesTheMemberAndTheSourceProperty()
    {
        var config = TestMappers.ConfigurationFor(maps => maps.Add<PrivateGetSource, PublicDestination>());

        var act = () => AssertRule(config);

        act.Should().Throw<DeltaMapperException>()
            .WithMessage("*'Name'*'PublicDestination'*(source: 'PrivateGetSource')*getter*'Name'*not public*");
    }

    [Fact]
    public void NonPublicAccessors_PrivateSetter_NamesTheMemberAndTheDestinationProperty()
    {
        var config = TestMappers.ConfigurationFor(maps => maps.Add<PublicSource, PrivateSetDestination>());

        var act = () => AssertRule(config);

        act.Should().Throw<DeltaMapperException>().WithMessage("*'Name'*'PrivateSetDestination'*setter*'Name'*not public*");
    }

    [Fact]
    public void NonPublicAccessors_RuleNotRequested_PlainAssertPassesAndMapStillCarriesTheValue()
    {
        var config = TestMappers.ConfigurationFor(maps => maps.Add<PrivateGetSource, PrivateSetDestination>());

        var plain = () => config.AssertConfigurationIsValid();
        var result = config.CreateMapper().Map<PrivateGetSource, PrivateSetDestination>(new PrivateGetSource());

        plain.Should().NotThrow();
        result.Name.Should().Be("carried");
    }

    [Fact]
    public void NonPublicAccessors_BothAccessorsNonPublic_IsOneErrorNamingBoth()
    {
        var config = TestMappers.ConfigurationFor(maps => maps.Add<PrivateGetSource, PrivateSetDestination>());

        var act = () => AssertRule(config);

        act.Should().Throw<DeltaMapperException>().WithMessage("*1 error*getter*setter*");
    }

    [Theory]
    [MemberData(nameof(CaseNames))]
    public void NonPublicAccessors_ReportsAMatchExactlyWhenItCrossesAnAccessorThatIsNotPublic(string name)
    {
        var parity = Cases[name];
        var config = parity.Build();

        var rule = () => AssertRule(config);

        parity.MapCarriesTheValue(config.CreateMapper()).Should().BeTrue("Map keeps reading and writing non-public accessors, as in 1.2.0");
        if (parity.Reported)
            rule.Should().Throw<DeltaMapperException>();
        else
            rule.Should().NotThrow();
    }
}
