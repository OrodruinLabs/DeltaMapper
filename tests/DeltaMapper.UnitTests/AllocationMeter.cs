namespace DeltaMapper.UnitTests;

/// <summary>Measures the bytes the calling thread allocates per call, after a warm-up.</summary>
internal static class AllocationMeter
{
    internal const int WarmupCalls = 1_000;
    internal const int MeasuredCalls = 10_000;
    internal const int Batches = 5;

    /// <summary>The least of several batches: the call's own bytes are in each, a thread's one-off is in one.</summary>
    internal static long BytesPerCall(Func<object> call)
    {
        Run(call, WarmupCalls);

        var least = long.MaxValue;
        for (var batch = 0; batch < Batches; batch++)
            least = Math.Min(least, BytesAllocatedBy(call));

        return least / MeasuredCalls;
    }

    private static long BytesAllocatedBy(Func<object> call)
    {
        var before = GC.GetAllocatedBytesForCurrentThread();
        Run(call, MeasuredCalls);
        return GC.GetAllocatedBytesForCurrentThread() - before;
    }

    private static void Run(Func<object> call, int count)
    {
        for (var i = 0; i < count; i++)
            call();
    }
}
