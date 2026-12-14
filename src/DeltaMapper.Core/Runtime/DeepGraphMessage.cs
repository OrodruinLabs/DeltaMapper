namespace DeltaMapper.Runtime;

/// <summary>The words a deep graph ends in; the generator links this file, so both paths agree.</summary>
internal static class DeepGraphMessage
{
    private const string Reason =
        "stopped: the object graph is nested too deeply for the stack left on this thread. " +
        "Ignore the member that leads deeper, or map on a thread with a larger stack.";

    /// <summary>The message of a map that stopped on a low stack, with the simple names of its two types.</summary>
    internal static string ForMap(string sourceName, string destinationName)
        => $"Mapping {sourceName} to {destinationName} {Reason}";

    /// <summary>The message of a diff that stopped on a low stack, with the destination and its member.</summary>
    internal static string ForDiff(string destinationName, string rootMember)
        => $"Comparing {destinationName} member '{rootMember}' {Reason}";
}
