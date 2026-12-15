using DeltaMapper.Middleware;
using DeltaMapper.Runtime;

namespace DeltaMapper.AotSmoke;

/// <summary>Counts the maps that pass through the pipeline, so the smoke run can tell middleware ran.</summary>
internal sealed class CountingMiddleware : IMappingMiddleware
{
    private static int _runs;

    public static int Runs => Volatile.Read(ref _runs);

    public object Map(object source, Type destType, MapperContext ctx, Func<object> next)
    {
        Interlocked.Increment(ref _runs);
        return next();
    }
}
