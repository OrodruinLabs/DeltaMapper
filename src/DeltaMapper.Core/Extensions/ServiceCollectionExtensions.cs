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
        /// <remarks>A later call adds to the earlier one; IMapper is scoped when maps use resolvers.</remarks>
        public IServiceCollection AddDeltaMapper(Action<MapperConfigurationBuilder> configure)
        {
            ArgumentNullException.ThrowIfNull(services);
            ArgumentNullException.ThrowIfNull(configure);
            var previous = services.OfType<MapperRegistration>().LastOrDefault();
            var builder = previous?.Builder.ForNextCall() ?? new MapperConfigurationBuilder();
            configure(builder);
            var config = builder.Build();
            var mapper = MapperDescriptor(config);
            if (previous is not null)
            {
                services.Remove(previous);
                services.Remove(previous.Mapper);
            }

            services.Add(new MapperRegistration(builder, config, mapper));
            services.Add(mapper);
            if (config.ServiceSlots.Count > 0)
                AddUnregisteredServices(services, config.ServiceSlots.Types);

            return services;
        }
    }

    private static ServiceDescriptor MapperDescriptor(MapperConfiguration config)
        => config.ServiceSlots.Count == 0
            ? ServiceDescriptor.Singleton<IMapper>(sp => sp.GetRequiredService<MapperConfiguration>().CreateMapper())
            : ServiceDescriptor.Scoped<IMapper>(sp => sp.GetRequiredService<MapperConfiguration>().CreateMapper(sp));

    [UnconditionalSuppressMessage("Trimming", "IL2072", Justification = RuntimeMapMessages.ReachedOnlyForCreateMap)]
    private static void AddUnregisteredServices(IServiceCollection services, IEnumerable<Type> serviceTypes)
    {
        foreach (var serviceType in serviceTypes)
            services.TryAddTransient(serviceType);
    }
}
