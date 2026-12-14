using System.Runtime.ExceptionServices;

namespace DeltaMapper.UnitTests;

/// <summary>Runs work on a thread with a small stack, so a deep graph cannot overflow the host's thread.</summary>
internal static class SmallStack
{
    internal const int OneMegabyte = 1024 * 1024;

    /// <summary>Runs the work on a thread of that stack size; its exception is caught there, rethrown here.</summary>
    internal static T Run<T>(Func<T> work, int maxStackSize = OneMegabyte)
    {
        T result = default!;
        ExceptionDispatchInfo? failure = null;
        var thread = new Thread(
            () =>
            {
                try
                {
                    result = work();
                }
                catch (Exception exception)
                {
                    failure = ExceptionDispatchInfo.Capture(exception);
                }
            },
            maxStackSize);
        thread.Start();
        thread.Join();
        failure?.Throw();
        return result;
    }
}
