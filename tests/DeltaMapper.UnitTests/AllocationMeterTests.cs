using FluentAssertions;
using Xunit;

namespace DeltaMapper.UnitTests;

public class AllocationMeterTests
{
    private const int SteadyBytes = 100;
    private const int OneOffBytes = 40_000;

    /// <summary>Holds each array, so the JIT cannot drop an allocation whose result nothing reads.</summary>
    private static byte[]? _sink;

    [Fact]
    public void BytesPerCall_AOneOffAllocationInOneBatch_ReportsTheCostEveryCallPays()
    {
        var steady = AllocationMeter.BytesPerCall(() => Allocate(SteadyBytes));
        var calls = 0;

        var disturbed = AllocationMeter.BytesPerCall(() =>
        {
            if (++calls == AllocationMeter.WarmupCalls + 1)
                Allocate(OneOffBytes);
            return Allocate(SteadyBytes);
        });

        disturbed.Should().Be(steady, "the thread's own one-off allocation is not a cost of the call");
    }

    [Fact]
    public void BytesPerCall_ACallThatAllocatesEveryTime_ReportsAtLeastWhatItAllocates()
    {
        AllocationMeter.BytesPerCall(() => Allocate(SteadyBytes)).Should().BeGreaterThanOrEqualTo(SteadyBytes);
    }

    private static byte[] Allocate(int bytes) => _sink = new byte[bytes];
}
