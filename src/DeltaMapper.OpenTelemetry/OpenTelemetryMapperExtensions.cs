using DeltaMapper.Configuration;

namespace DeltaMapper.OpenTelemetry;

/// <summary>Extension methods for registering OpenTelemetry tracing middleware in DeltaMapper.</summary>
public static class OpenTelemetryMapperExtensions
{
    /// <summary>Registers <see cref="TracingMiddleware"/>, which emits an Activity span for each map.</summary>
    /// <remarks>Any middleware routes every Map through the pipeline, off the direct generated path.</remarks>
    /// <param name="builder">The mapper configuration builder.</param>
    /// <returns>The builder for fluent chaining.</returns>
    public static MapperConfigurationBuilder AddMapperTracing(this MapperConfigurationBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.Use<TracingMiddleware>();
        return builder;
    }
}
