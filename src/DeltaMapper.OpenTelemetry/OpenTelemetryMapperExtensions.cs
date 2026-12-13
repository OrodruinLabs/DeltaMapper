using DeltaMapper.Configuration;

namespace DeltaMapper.OpenTelemetry;

/// <summary>
/// Extension methods for registering OpenTelemetry tracing middleware in DeltaMapper.
/// </summary>
public static class OpenTelemetryMapperExtensions
{
    /// <summary>
    /// Registers the <see cref="TracingMiddleware"/> in the mapping pipeline.
    /// This middleware emits an <see cref="System.Diagnostics.Activity"/> span for each map run through
    /// the pipeline, from the "DeltaMapper" ActivitySource. Registering any middleware routes every Map
    /// call through the pipeline and turns off the direct path to source-generated maps.
    /// </summary>
    /// <param name="builder">The mapper configuration builder.</param>
    /// <returns>The builder for fluent chaining.</returns>
    public static MapperConfigurationBuilder AddMapperTracing(this MapperConfigurationBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.Use<TracingMiddleware>();
        return builder;
    }
}
