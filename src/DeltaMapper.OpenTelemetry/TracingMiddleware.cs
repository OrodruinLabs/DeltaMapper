namespace DeltaMapper.OpenTelemetry;

using System.Diagnostics;
using Middleware;
using Runtime;

/// <summary>
/// Middleware that emits an <see cref="Activity"/> span for each map run through the pipeline,
/// enabling OpenTelemetry-compatible distributed tracing. Creates no span when nothing listens.
/// A failed map records the exception's type; its message is recorded only for a <see cref="DeltaMapperException"/>,
/// because the message of any other exception can carry the value being mapped.
/// </summary>
internal sealed class TracingMiddleware : IMappingMiddleware
{
    private static readonly ActivitySource Source = new("DeltaMapper");

    /// <inheritdoc />
    public object Map(object source, Type destType, MapperContext ctx, Func<object> next)
    {
        if (!Source.HasListeners())
            return next();

        var sourceType = source.GetType();
        using var activity = Source.StartActivity($"Map {sourceType.Name} -> {destType.Name}");

        activity?.SetTag("mapper.source_type", sourceType.FullName);
        activity?.SetTag("mapper.dest_type", destType.FullName);

        try
        {
            return next();
        }
        catch (Exception ex)
        {
            var exceptionType = ex.GetType().FullName;
            var eventTags = new ActivityTagsCollection { { "exception.type", exceptionType } };
            if (ex is DeltaMapperException)
                eventTags.Add("exception.message", ex.Message);

            activity?.SetStatus(ActivityStatusCode.Error, exceptionType);
            activity?.AddEvent(new ActivityEvent("exception", tags: eventTags));
            throw;
        }
    }
}
