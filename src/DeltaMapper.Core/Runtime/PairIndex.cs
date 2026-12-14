namespace DeltaMapper.Runtime;

/// <summary>Hands out the next free pair index; indices are never reused.</summary>
internal static class PairIndexCounter
{
    // Starts at -1 so the first increment hands out index 0.
    private static long _last = -1;

    public static int Next() => checked((int)Interlocked.Increment(ref _last));
}

/// <summary>The position of one pair in every mapper's route array, assigned on first use.</summary>
internal static class PairIndex<TSource, TDestination>
{
    public static readonly int Value = PairIndexCounter.Next();
}
