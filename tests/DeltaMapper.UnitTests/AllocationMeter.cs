namespace DeltaMapper.UnitTests;

/// <summary>Measures the bytes the calling thread allocates per call, after a warm-up.</summary>
internal static class AllocationMeter
{
    internal const int WarmupCalls = 1_000;
    internal const int MeasuredCalls = 10_000;

    internal static long BytesPerCall(Func<object> call)
    {
        for (var i = 0; i < WarmupCalls; i++)
            call();

        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var i = 0; i < MeasuredCalls; i++)
            call();
        var after = GC.GetAllocatedBytesForCurrentThread();

        return (after - before) / MeasuredCalls;
    }
}
