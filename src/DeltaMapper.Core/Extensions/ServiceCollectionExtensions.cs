using System.Diagnostics.CodeAnalysis;
using DeltaMapper.Configuration;
using DeltaMapper.Runtime;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace DeltaMapper;

/// <summary>Extension methods for registering DeltaMapper in the DI container.</summary>
public static class ServiceCollectionExtensions
{
    extension(IServiceCollection services)
    {
        /// <summary>Registers the MapperConfiguration, an IMapper and the member resolvers the maps use.</summary>
        /// <remarks>IMapper is scoped when maps use resolvers, else a singleton; a registered resolver stays.</remarks>
        public IServiceCollection AddDeltaMapper(Action<MapperConfigurationBuilder> configure)
        {
            ArgumentNullException.ThrowIfNull(services);
            ArgumentNullException.ThrowIfNull(configure);
            var builder = new MapperConfigurationBuilder();
            configure(builder);
            var config = builder.Build();
            services.AddSingleton(config);
            if (config.Resolvers.Count == 0)
            {
                services.AddSingleton(sp => sp.GetRequiredService<MapperConfiguration>().CreateMapper());
            }
            else
            {
                services.AddScoped(sp => sp.GetRequiredService<MapperConfiguration>().CreateMapper(sp));
                AddUnregisteredResolvers(services, config.Resolvers.Types);
            }

            return services;
        }
    }

    [UnconditionalSuppressMessage("Trimming", "IL2072", Justification = RuntimeMapMessages.ReachedOnlyForCreateMap)]
    private static void AddUnregisteredResolvers(IServiceCollection services, IEnumerable<Type> resolverTypes)
    {
        foreach (var resolverType in resolverTypes)
            services.TryAddTransient(resolverType);
    }
}
