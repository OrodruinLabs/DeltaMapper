using DeltaMapper.Configuration;
using FluentAssertions;
using Xunit;

namespace DeltaMapper.UnitTests;

/// <summary>CaseCollidingMembers reports a name Map matches ignoring case where more than one member answers.</summary>
public class StrictCaseCollidingMembersTests
{
    public class UpperAndLower { public string Name { get; set; } = "upper"; public string name { get; set; } = "lower"; }
    public class UpperOnly { public string Name { get; set; } = "upper"; }
    public class UpperAndTitle { public string Name { get; set; } = "upper"; public string Title { get; set; } = "title"; }
    public class UpperAndLowerDestination { public string Name { get; set; } = ""; public string name { get; set; } = ""; }
    public class TitleOnly { public string Title { get; set; } = ""; }
    public record NameRecord(string Name);

    public class HidingBase { public string Name { get; set; } = "base"; }
    public class HidingDerived : HidingBase { public new int Name { get; set; } = 5; }
    public class IntName { public int Name { get; set; } }

    public class Customer { public string Name { get; set; } = "upper"; }
    public class TwoCustomers
    {
        public Customer Customer { get; set; } = new();
        public Customer customer { get; set; } = new() { Name = "lower" };
    }
    public class OneCustomer { public Customer Customer { get; set; } = new(); }
    public class CustomerNameDestination { public string CustomerName { get; set; } = ""; }

    public class UpperAndLowerCustomerName { public string CustomerName { get; set; } = "upper"; public string customerName { get; set; } = "lower"; }
    public class CustomerNameSource { public string CustomerName { get; set; } = "upper"; }
    public class UnflattenedDestination { public Customer Customer { get; set; } = new(); }

    public class AgedCustomer { public string Name { get; set; } = ""; public string Age { get; set; } = ""; }
    public class AgedUnflattenedDestination { public AgedCustomer Customer { get; set; } = new(); }
    public class SecondPartUpperAndLower
    {
        public string CustomerName { get; set; } = "upper";
        public string CustomerAge { get; set; } = "upper";
        public string customerAge { get; set; } = "lower";
    }

    public class IncludingUpperAndLower { public UpperAndLower Body { get; set; } = new(); }
    public class WrapsUpperAndLower { public UpperAndLower Inner { get; set; } = new(); }

    private sealed record ParityCase(bool Reported, Func<MapperConfiguration> Build, Func<IMapper, bool> MapPicksAMatchingSource);

    private static ParityCase Case<TSource, TDestination>(
        bool reported, Func<TDestination, string> carried, Action<IMappingExpression<TSource, TDestination>>? configure = null)
        where TSource : class, new()
        => new(reported,
            () => TestMappers.ConfigurationFor(maps =>
            {
                var map = maps.Add<TSource, TDestination>(MemberList.None);
                configure?.Invoke(map);
            }),
            mapper => carried(mapper.Map<TSource, TDestination>(new TSource())) is "upper" or "lower");

    private static readonly Dictionary<string, ParityCase> Cases = new()
    {
        ["two source properties that differ by case"] = Case<UpperAndLower, UpperOnly>(true, d => d.Name),
        ["two source properties into a constructor parameter"] = Case<UpperAndLower, NameRecord>(true, d => d.Name),
        ["two source properties read through an included member"] = Case<IncludingUpperAndLower, UpperOnly>(true, d => d.Name,
            map => map.IncludeMembers(s => s.Body)),
        ["two source properties, the member named by MapFrom"] = Case<UpperAndLower, UpperOnly>(false, d => d.Name,
            map => map.ForMember(d => d.Name, o => o.MapFrom(s => s.name))),
        ["two source properties, the member ignored"] = Case<UpperAndLower, UpperOnly>(false, _ => "upper",
            map => map.ForMember(d => d.Name, o => o.Ignore())),
        ["two source properties, no destination member for them"] = Case<UpperAndLower, TitleOnly>(false, _ => "upper"),
        ["one source property"] = Case<UpperAndTitle, UpperOnly>(false, d => d.Name),
        ["two destination members that differ by case"] = Case<UpperOnly, UpperAndLowerDestination>(true, d => d.Name),
        ["two source properties, the member under NullSubstitute"] = Case<UpperAndLower, UpperOnly>(true, d => d.Name,
            map => map.ForMember(d => d.Name, o => o.NullSubstitute("none"))),
        ["two source properties on a hop of a flattened path"] = Case<TwoCustomers, CustomerNameDestination>(true, d => d.CustomerName),
        ["two source properties feeding an unflattened member"] =
            Case<UpperAndLowerCustomerName, UnflattenedDestination>(true, d => d.Customer.Name),
        ["two source properties feeding the second part of an unflattened member"] =
            Case<SecondPartUpperAndLower, AgedUnflattenedDestination>(true, d => d.Customer.Age),
        ["one source property feeding an unflattened member"] = Case<CustomerNameSource, UnflattenedDestination>(false, d => d.Customer.Name),
        ["one source property on every hop of a flattened path"] = Case<OneCustomer, CustomerNameDestination>(false, d => d.CustomerName),
        ["a source property hidden by one of another type"] = Case<HidingDerived, IntName>(false, d => d.Name.ToString()),
        ["a destination property hidden by one of another type"] = Case<UpperOnly, HidingDerived>(false, d => d.Name.ToString()),
    };

    public static TheoryData<string> CaseNames => new(Cases.Keys);

    private static void AssertRule(MapperConfiguration config) => config.AssertConfigurationIsValid(ValidationRules.CaseCollidingMembers);

    [Fact]
    public void CaseCollidingMembers_SourceProperties_NamesTheMemberAndBothSourceProperties()
    {
        var config = TestMappers.ConfigurationFor(maps => maps.Add<UpperAndLower, UpperOnly>());

        var act = () => AssertRule(config);

        act.Should().Throw<DeltaMapperException>()
            .WithMessage("*'Name'*'UpperOnly'*(source: 'UpperAndLower')*'Name'*'name'*differ only by case*");
    }

    [Fact]
    public void CaseCollidingMembers_DestinationMembers_NamesTheMapAndBothMembers()
    {
        var config = TestMappers.ConfigurationFor(maps => maps.Add<UpperOnly, UpperAndLowerDestination>());

        var act = () => AssertRule(config);

        act.Should().Throw<DeltaMapperException>()
            .WithMessage("*'UpperOnly'*'UpperAndLowerDestination'*'Name'*'name'*differ only by case*");
    }

    [Fact]
    public void CaseCollidingMembers_RuleNotRequested_PlainAssertPasses()
    {
        var config = TestMappers.ConfigurationFor(maps => maps.Add<UpperAndLower, UpperOnly>());

        var act = () => config.AssertConfigurationIsValid();

        act.Should().NotThrow();
    }

    [Theory]
    [MemberData(nameof(CaseNames))]
    public void CaseCollidingMembers_ReportsANameExactlyWhenMoreThanOneMemberMatchesIt(string name)
    {
        var parity = Cases[name];
        var config = parity.Build();

        var rule = () => AssertRule(config);

        if (parity.Reported)
        {
            parity.MapPicksAMatchingSource(config.CreateMapper()).Should().BeTrue("Map picks one of the matches without a diagnostic");
            rule.Should().Throw<DeltaMapperException>();
        }
        else
        {
            rule.Should().NotThrow();
        }
    }
}
