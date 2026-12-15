using DeltaMapper.UnitTests.TestModels;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace DeltaMapper.UnitTests;

public class DependencyInjectionTests
{
    [Fact]
    public void DI01_AddDeltaMapper_RegistersIMapper()
    {
        var services = new ServiceCollection();
        services.AddDeltaMapper(cfg => cfg.AddProfile<SimpleUserProfile>());
        var provider = services.BuildServiceProvider();

        var mapper = provider.GetService<IMapper>();
        mapper.Should().NotBeNull();
    }

    [Fact]
    public void DI02_AddDeltaMapper_RegistersMapperConfiguration()
    {
        var services = new ServiceCollection();
        services.AddDeltaMapper(cfg => cfg.AddProfile<SimpleUserProfile>());
        var provider = services.BuildServiceProvider();

        var config = provider.GetService<MapperConfiguration>();
        config.Should().NotBeNull();
    }

    [Fact]
    public void DI03_AddDeltaMapper_MapperIsSingleton()
    {
        var services = new ServiceCollection();
        services.AddDeltaMapper(cfg => cfg.AddProfile<SimpleUserProfile>());
        var provider = services.BuildServiceProvider();

        var mapper1 = provider.GetRequiredService<IMapper>();
        var mapper2 = provider.GetRequiredService<IMapper>();
        mapper1.Should().BeSameAs(mapper2);
    }

    [Fact]
    public void DI04_AddDeltaMapper_MappingWorks()
    {
        var services = new ServiceCollection();
        services.AddDeltaMapper(cfg => cfg.AddProfile<SimpleUserProfile>());
        var provider = services.BuildServiceProvider();

        var mapper = provider.GetRequiredService<IMapper>();
        var user = new User { Id = 1, FirstName = "Jane", LastName = "Doe", Email = "jane@test.com", Age = 25 };
        var dto = mapper.Map<User, UserDto>(user);

        dto.Id.Should().Be(1);
        dto.FirstName.Should().Be("Jane");
    }

    [Fact]
    public void DI05_AddDeltaMapper_MultipleProfiles()
    {
        var services = new ServiceCollection();
        services.AddDeltaMapper(cfg =>
        {
            cfg.AddProfile<SimpleUserProfile>();
            cfg.AddProfile<SimpleAddressProfile>();
        });
        var provider = services.BuildServiceProvider();

        var mapper = provider.GetRequiredService<IMapper>();

        var user = new User { Id = 1, FirstName = "John" };
        mapper.Map<User, UserDto>(user).Id.Should().Be(1);

        var addr = new Address { Street = "123 Main", City = "Springfield", Zip = "12345" };
        mapper.Map<Address, AddressDto>(addr).City.Should().Be("Springfield");
    }

    private const string WidgetName = "gear";
    private const string UserTag = "user";
    private const string DefaultTag = "default";

    private static ServiceCollection ServicesWithResolverProfile<TResolver>()
        where TResolver : class, IMemberResolver<Widget, string>
    {
        var services = new ServiceCollection();
        services.AddDeltaMapper(cfg => cfg.AddProfile<WidgetProfile<TResolver>>());
        return services;
    }

    private static string TagOf(IServiceProvider provider)
        => provider.GetRequiredService<IMapper>().Map<Widget, WidgetDto>(new Widget { Name = WidgetName }).Tag;

    [Fact]
    public void DI_Resolver_ScopedService_DiffersPerScope()
    {
        var services = ServicesWithResolverProfile<TagResolver>();
        services.AddScoped<ITagger, StampedTagger>();
        using var provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });

        using var first = provider.CreateScope();
        using var second = provider.CreateScope();

        var firstTag = TagOf(first.ServiceProvider);
        TagOf(first.ServiceProvider).Should().Be(firstTag, "one scope reads one scoped service");
        TagOf(second.ServiceProvider).Should().NotBe(firstTag, "another scope reads its own");
    }

    [Fact]
    public void DI_UserRegistration_WinsOverTryAdd()
    {
        var services = new ServiceCollection();
        services.AddSingleton<ITagger>(new PrefixTagger(DefaultTag));
        services.AddSingleton(new TagResolver(new PrefixTagger(UserTag)));
        services.AddDeltaMapper(cfg => cfg.AddProfile<WidgetProfile<TagResolver>>());
        using var provider = services.BuildServiceProvider();

        TagOf(provider).Should().Be($"{UserTag}:{WidgetName}", "the resolver the user registered, not the one AddDeltaMapper adds");
    }

    [Fact]
    public void DI_Resolvers_IMapperIsScoped_OnePerScope()
    {
        using var provider = ServicesWithResolverProfile<TagResolver>().BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });

        using var first = provider.CreateScope();
        using var second = provider.CreateScope();

        var inFirst = first.ServiceProvider.GetRequiredService<IMapper>();
        inFirst.Should().BeSameAs(first.ServiceProvider.GetRequiredService<IMapper>());
        second.ServiceProvider.GetRequiredService<IMapper>().Should().NotBeSameAs(inFirst);
    }

    [Fact]
    public void DI_ServiceConverter_IMapperIsScoped()
    {
        var services = new ServiceCollection();
        services.AddSingleton<ITagger>(new PrefixTagger(DefaultTag));
        services.AddDeltaMapper(cfg =>
        {
            cfg.AddProfile(new MapsProfile(maps => maps.Add<Ticket, TicketDto>()));
            cfg.CreateTypeConverter<int, string, NumberFormatter>();
        });
        using var provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });

        using var first = provider.CreateScope();
        using var second = provider.CreateScope();

        var inFirst = first.ServiceProvider.GetRequiredService<IMapper>();
        inFirst.Should().BeSameAs(first.ServiceProvider.GetRequiredService<IMapper>());
        second.ServiceProvider.GetRequiredService<IMapper>().Should().NotBeSameAs(inFirst);
        inFirst.Map<Ticket, TicketDto>(new Ticket { Number = 1 }).Number.Should().Be($"{DefaultTag}:1");
    }

    [Fact]
    public void DI_Resolvers_SingletonConsumer_FailsUnderValidateScopes()
    {
        var services = ServicesWithResolverProfile<TagResolver>();
        services.AddSingleton<SingletonMapperConsumer>();
        using var provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });

        var act = () => provider.GetRequiredService<SingletonMapperConsumer>();

        act.Should().Throw<InvalidOperationException>().WithMessage("*IMapper*");
    }

    private sealed class SingletonMapperConsumer(IMapper mapper)
    {
        public IMapper Mapper { get; } = mapper;
    }

    private class SimpleUserProfile : Profile
    {
        public SimpleUserProfile() { CreateMap<User, UserDto>(); }
    }

    private class SimpleAddressProfile : Profile
    {
        public SimpleAddressProfile() { CreateMap<Address, AddressDto>(); }
    }
}
