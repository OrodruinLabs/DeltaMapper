using FluentAssertions;
using Xunit;
using static DeltaMapper.UnitTests.TestMappers;

namespace DeltaMapper.UnitTests;

/// <summary>A constructor parameter or property that cannot be boxed takes no passed value, and still builds.</summary>
public class SkipNullUntypableParameterTests
{
    public class Samples
    {
        private readonly int[] _values;

        public Samples(Span<int> values) => _values = values.ToArray();

        public Span<int> Values => _values;
    }

    public class SamplesForm { public int[]? Values { get; set; } }

    [Fact]
    public void Create_RefStructParameterWithTheSettingOn_Builds()
    {
        var act = () => ConfigurationFor(p => p.Add<SamplesForm, Samples>(), cfg => cfg.SkipNullSourceMembers());

        act.Should().NotThrow("a ref struct cannot be boxed from the passed instance, so the parameter takes its fallback");
    }
}
