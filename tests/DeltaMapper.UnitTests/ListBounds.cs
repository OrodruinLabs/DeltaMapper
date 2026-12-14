using DeltaMapper.Runtime;

namespace DeltaMapper.UnitTests;

/// <summary>List lengths and positions on each side of the bound that the in-list repeat scan stops at.</summary>
internal static class ListBounds
{
    internal const int BelowInListBoundLength = 10;
    internal const int AboveInListBoundLength = RepeatedElementScan.LongestListScannedForRepeats + 2;
    internal const int RepeatPastTheBoundIndex = RepeatedElementScan.LongestListScannedForRepeats + 1;
}
