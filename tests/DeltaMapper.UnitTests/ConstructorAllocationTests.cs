using DeltaMapper.Runtime;
using FluentAssertions;
using Xunit;
using static DeltaMapper.UnitTests.TestMappers;

namespace DeltaMapper.UnitTests;

public class ConstructorAllocationTests
{
    [Fact]
    public void Map_IntConstructorArguments_AllocateTheSameOverAHandWrittenMapAsStringArguments()
    {
        var intOverhead = OverheadOverHandWritten(
            new IntSource { First = 1, Second = 2, Third = 3 },
            s => new IntRecord(s.First, s.Second, s.Third));
        var stringOverhead = OverheadOverHandWritten(
            new StringSource { First = "a", Second = "b", Third = "c" },
            s => new StringRecord(s.First, s.Second, s.Third));

        intOverhead.Should().Be(stringOverhead, "a Direct constructor argument is read and passed without boxing it");
    }

    [Fact]
    public void Map_IntInitProperties_AllocateTheSameOverAHandWrittenMapAsStringInitProperties()
    {
        var intOverhead = OverheadOverHandWritten(
            new IntSourceWithName { Name = "n", First = 1, Second = 2, Third = 3 },
            s => new IntInitDestination(s.Name) { First = s.First, Second = s.Second, Third = s.Third });
        var stringOverhead = OverheadOverHandWritten(
            new StringSourceWithName { Name = "n", First = "a", Second = "b", Third = "c" },
            s => new StringInitDestination(s.Name) { First = s.First, Second = s.Second, Third = s.Third });

        intOverhead.Should().Be(stringOverhead, "a Direct init property is written without boxing its value");
    }

    [Fact]
    public void Map_RecordOnNoCycle_AllocatesOnlyTheRecordAndTheContext()
    {
        var config = ConfigurationFor(p => p.Add<StringSource, StringRecord>());
        var mapper = config.CreateMapper();
        var source = new StringSource { First = "a", Second = "b", Third = "c" };

        var mapped = AllocationMeter.BytesPerCall(() => mapper.Map<StringSource, StringRecord>(source));
        var expected = AllocationMeter.BytesPerCall(() => new StringRecord(source.First, source.Second, source.Third))
            + AllocationMeter.BytesPerCall(() => new MapperContext(config));

        mapped.Should().BeLessThanOrEqualTo(expected, "a constructor type on no cycle keeps no construction guard");
    }

    /// <summary>The bytes one runtime Map allocates beyond a hand-written map of the same pair.</summary>
    private static long OverheadOverHandWritten<TSource, TDestination>(TSource source, Func<TSource, TDestination> handWritten)
        where TSource : class
        where TDestination : class
    {
        var mapper = MapperFor(p => p.Add<TSource, TDestination>());

        var mapped = AllocationMeter.BytesPerCall(() => mapper.Map<TSource, TDestination>(source));
        var written = AllocationMeter.BytesPerCall(() => handWritten(source));

        return mapped - written;
    }

    private sealed class IntSource { public int First { get; set; } public int Second { get; set; } public int Third { get; set; } }

    private sealed class StringSource { public string First { get; set; } = ""; public string Second { get; set; } = ""; public string Third { get; set; } = ""; }

    private sealed record IntRecord(int First, int Second, int Third);

    private sealed record StringRecord(string First, string Second, string Third);

    private sealed class IntSourceWithName
    {
        public string Name { get; set; } = "";
        public int First { get; set; }
        public int Second { get; set; }
        public int Third { get; set; }
    }

    private sealed class StringSourceWithName
    {
        public string Name { get; set; } = "";
        public string First { get; set; } = "";
        public string Second { get; set; } = "";
        public string Third { get; set; } = "";
    }

    private sealed class IntInitDestination(string name)
    {
        public string Name { get; } = name;
        public int First { get; init; }
        public int Second { get; init; }
        public int Third { get; init; }
    }

    private sealed class StringInitDestination(string name)
    {
        public string Name { get; } = name;
        public string First { get; init; } = "";
        public string Second { get; init; } = "";
        public string Third { get; init; } = "";
    }
}
