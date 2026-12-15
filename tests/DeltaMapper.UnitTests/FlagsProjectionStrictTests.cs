using DeltaMapper.Configuration;
using FluentAssertions;
using Xunit;
using static DeltaMapper.UnitTests.TestMappers;

namespace DeltaMapper.UnitTests;

/// <summary>Strict reports a [Flags] pair that a query, casting the number, reads as other flags than Map.</summary>
public class FlagsProjectionStrictTests
{
    [Flags] public enum Access { Read = 1, Write = 2 }

    [Flags] public enum Swapped { Write = 1, Read = 2 }

    [Flags] public enum Wider { Read = 1, Write = 2, Delete = 4 }

    public class Holder<T> { public T? Rights { get; set; } }

    private static Action Validating<TDestination>(ValidationRules rules)
        => () => ConfigurationFor(p => p.Add<Holder<Access>, Holder<TDestination>>()).AssertConfigurationIsValid(rules);

    [Fact]
    public void A_pair_whose_names_have_other_numbers_is_reported_by_its_own_rule_only()
    {
        Validating<Swapped>(ValidationRules.Strict).Should().Throw<DeltaMapperException>().WithMessage("*Rights*Access*Swapped*Flags*");
        Validating<Swapped?>(ValidationRules.ProjectionDiffersFromMap).Should().Throw<DeltaMapperException>().WithMessage("*Rights*");
        Validating<Swapped>(ValidationRules.Default).Should().NotThrow();
    }

    [Fact]
    public void A_pair_whose_names_keep_their_numbers_is_silent()
        => Validating<Wider>(ValidationRules.Strict).Should().NotThrow();
}
