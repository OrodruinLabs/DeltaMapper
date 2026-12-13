using DeltaMapper.Configuration;

namespace DeltaMapper.EFCore;

/// <summary>Extension methods for registering EF Core proxy-aware middleware in DeltaMapper.</summary>
public static class EFCoreMapperExtensions
{
    /// <summary>Registers <see cref="EFCoreProxyMiddleware"/>, which skips unloaded proxy navigations.</summary>
    /// <param name="builder">The mapper configuration builder.</param>
    /// <returns>The builder for fluent chaining.</returns>
    public static MapperConfigurationBuilder AddEFCoreSupport(this MapperConfigurationBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.Use<EFCoreProxyMiddleware>();
        return builder;
    }
}
