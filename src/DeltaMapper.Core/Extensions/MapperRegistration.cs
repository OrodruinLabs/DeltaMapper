using DeltaMapper.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace DeltaMapper;

/// <summary>The configuration descriptor of an AddDeltaMapper call; the next call continues its builder.</summary>
internal sealed class MapperRegistration : ServiceDescriptor
{
    internal MapperRegistration(MapperConfigurationBuilder builder, MapperConfiguration configuration, ServiceDescriptor mapper)
        : base(typeof(MapperConfiguration), configuration)
    {
        Builder = builder;
        Mapper = mapper;
    }

    /// <summary>The builder that compiled the configuration; it is never changed after the call.</summary>
    internal MapperConfigurationBuilder Builder { get; }

    /// <summary>The IMapper descriptor the same call added.</summary>
    internal ServiceDescriptor Mapper { get; }
}
