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
        /// <summary>Registers the configuration, an IMapper and the resolvers and converters the maps use.</summary>
        /// <remarks>IMapper is scoped when maps use them, else a singleton; a registered one stays.</remarks>
        public IServiceCollection AddDeltaMapper(Action<MapperConfigurationBuilder> configure)
        {
            ArgumentNullException.ThrowIfNull(services);
            ArgumentNullException.ThrowIfNull(configure);
            var builder = new MapperConfigurationBuilder();
            configure(builder);
            var config = builder.Build();
            services.AddSingleton(config);
            if (config.ServiceSlots.Count == 0)
            {
                services.AddSingleton(sp => sp.GetRequiredService<MapperConfiguration>().CreateMapper());
            }
            else
            {
                services.AddScoped(sp => sp.GetRequiredService<MapperConfiguration>().CreateMapper(sp));
                AddUnregisteredServices(services, config.ServiceSlots.Types);
            }

            return services;
        }
    }

    [UnconditionalSuppressMessage("Trimming", "IL2072", Justification = RuntimeMapMessages.ReachedOnlyForCreateMap)]
    private static void AddUnregisteredServices(IServiceCollection services, IEnumerable<Type> serviceTypes)
    {
        foreach (var serviceType in serviceTypes)
            services.TryAddTransient(serviceType);
    }
}
