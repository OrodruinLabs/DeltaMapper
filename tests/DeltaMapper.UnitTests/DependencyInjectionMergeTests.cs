using DeltaMapper.Configuration;
using DeltaMapper.Middleware;
using DeltaMapper.Runtime;
using DeltaMapper.UnitTests.TestModels;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace DeltaMapper.UnitTests;

/// <summary>Several AddDeltaMapper calls on one collection merge into one configuration and one IMapper.</summary>
[Collection(TestCollections.SharedStatics)]
public class DependencyInjectionMergeTests : IDisposable
{
    private const string WidgetName = "gear";

    public DependencyInjectionMergeTests() => GeneratedMapRegistry.Clear();

    public void Dispose() => GeneratedMapRegistry.Clear();

    public class Note { public string? Text { get; set; } }
    public class NoteDto { public string? Text { get; set; } = "kept"; }

    public class Badge { public int Serial { get; init; } public string Name { get; set; } = ""; }

    public enum Position { Before, Between, After }

    private static Action<MapperConfigurationBuilder> Maps(Action<MapsProfile> maps) => cfg => cfg.AddProfile(new MapsProfile(maps));

    private static Action<MapperConfigurationBuilder> WidgetTag(string tag)
        => Maps(maps => maps.Add<Widget, WidgetDto>().ForMember(d => d.Tag, o => o.MapFrom(_ => tag)));

    private static readonly Action<MapperConfigurationBuilder> AddressMap = Maps(maps => maps.Add<Address, AddressDto>());

    private static readonly Action<MapperConfigurationBuilder> TicketMap = Maps(maps => maps.Add<Ticket, TicketDto>());

    private static Action<MapperConfigurationBuilder> Both(Action<MapperConfigurationBuilder> first, Action<MapperConfigurationBuilder> second)
        => cfg => { first(cfg); second(cfg); };

    private static ServiceCollection Calls(params Action<MapperConfigurationBuilder>[] calls)
    {
        var services = new ServiceCollection();
        foreach (var call in calls)
            services.AddDeltaMapper(call);
        return services;
    }

    private static IMapper MapperOf(IServiceCollection services) => services.BuildServiceProvider().GetRequiredService<IMapper>();

    private static string TagOf(IMapper mapper) => mapper.Map<Widget, WidgetDto>(new Widget { Name = WidgetName }).Tag;

    private static string NameAfterMiddleware(IMapper mapper) => mapper.Map<Widget, WidgetDto>(new Widget { Name = WidgetName }).Name;

    private abstract class AppendingMiddleware(string suffix) : IMappingMiddleware
    {
        public object Map(object source, Type destType, MapperContext ctx, Func<object> next)
        {
            var result = next();
            if (result is WidgetDto widget)
                widget.Name += suffix;
            return result;
        }
    }

    private sealed class AppendA() : AppendingMiddleware("A");

    private sealed class AppendB() : AppendingMiddleware("B");

    // ── Maps ──────────────────────────────────────────────────────────────────

    [Fact]
    public void TwoCalls_MapsOfBothWorkFromOneMapper()
    {
        var mapper = MapperOf(Calls(WidgetTag("one"), AddressMap));

        TagOf(mapper).Should().Be("one");
        mapper.Map<Address, AddressDto>(new Address { City = "Oslo" }).City.Should().Be("Oslo");
    }

    [Fact]
    public void TwoCalls_RegisterOnePair_LastRegistrationWins()
    {
        var mapper = MapperOf(Calls(WidgetTag("first"), WidgetTag("second")));

        TagOf(mapper).Should().Be("second");
    }

    private sealed class SharedProfile : Profile
    {
        public SharedProfile() => CreateMap<Widget, WidgetDto>().ForMember(d => d.Tag, o => o.MapFrom(_ => "shared"));
    }

    private sealed class OverridingProfile : Profile
    {
        public OverridingProfile() => CreateMap<Widget, WidgetDto>().ForMember(d => d.Tag, o => o.MapFrom(_ => "overriding"));
    }

    private static readonly Action<MapperConfigurationBuilder> Shared = cfg => cfg.AddProfile<SharedProfile>();

    private static Action DuplicateCheckOf(IServiceCollection services)
        => () => services.BuildServiceProvider().GetRequiredService<MapperConfiguration>()
            .AssertConfigurationIsValid(ValidationRules.DuplicateMaps);

    [Fact]
    public void TwoCalls_AddOneProfileType_IsNoDuplicate()
    {
        DuplicateCheckOf(Calls(Shared, cfg => cfg.AddProfile(new SharedProfile()))).Should().NotThrow();
    }

    [Fact]
    public void TwoCalls_OneRepeatsAProfileTypeInsideItself_ReportsTheRepeat()
    {
        DuplicateCheckOf(Calls(Both(Shared, Shared), Shared)).Should().Throw<DeltaMapperException>()
            .WithMessage("*is registered 2 times, in profiles 'SharedProfile' (2 registrations)*");
    }

    [Fact]
    public void TwoCalls_TwoProfileTypesRegisterOnePair_ReportsBoth()
    {
        DuplicateCheckOf(Calls(Shared, cfg => cfg.AddProfile<OverridingProfile>())).Should().Throw<DeltaMapperException>()
            .WithMessage("*is registered 2 times, in profiles 'SharedProfile', 'OverridingProfile'*");
    }

    [Fact]
    public void ThreeCalls_AProfileTypeAddedAgainAfterAnOverride_WinsAgain()
    {
        TagOf(MapperOf(Calls(Shared, cfg => cfg.AddProfile<OverridingProfile>(), Shared))).Should().Be("shared");
    }

    // ── Converters, middleware and switches ───────────────────────────────────

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void TwoCalls_ConverterOfOneCall_AppliesToTheMapOfTheOther(bool converterFirst)
    {
        var converter = Both(AddressMap, cfg => cfg.CreateTypeConverter<int, string>(number => $"#{number}"));
        var services = converterFirst ? Calls(converter, TicketMap) : Calls(TicketMap, converter);

        MapperOf(services).Map<Ticket, TicketDto>(new Ticket { Number = 7 }).Number.Should().Be("#7");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void TwoCalls_SwitchOfOneCall_AppliesToTheMapOfTheOther(bool switchFirst)
    {
        var skipNulls = Both(AddressMap, cfg => cfg.SkipNullSourceMembers());
        var noteMap = Maps(maps => maps.Add<Note, NoteDto>());
        var services = switchFirst ? Calls(skipNulls, noteMap) : Calls(noteMap, skipNulls);

        var mapped = MapperOf(services).Map(new Note { Text = null }, new NoteDto());

        mapped.Text.Should().Be("kept");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void TwoCalls_FillInPlaceInOneCall_AppliesToTheMapOfTheOther(bool switchFirst)
    {
        var fillInPlace = Both(AddressMap, cfg => cfg.FillExistingDestinationsInPlace());
        var badgeMap = Maps(maps => maps.Add<Widget, Badge>());
        var services = switchFirst ? Calls(fillInPlace, badgeMap) : Calls(badgeMap, fillInPlace);
        var badge = new Badge { Serial = 7 };

        var mapped = MapperOf(services).Map(new Widget { Name = WidgetName }, badge);

        mapped.Should().BeSameAs(badge);
        badge.Name.Should().Be(WidgetName);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void TwoCalls_SimpleConversionsInOneCall_ApplyToTheMapOfTheOther(bool switchFirst)
    {
        var conversions = Both(AddressMap, cfg => cfg.ConvertSimpleTypes());
        var services = switchFirst ? Calls(conversions, TicketMap) : Calls(TicketMap, conversions);

        MapperOf(services).Map<Ticket, TicketDto>(new Ticket { Number = 7 }).Number.Should().Be("7");
    }

    [Fact]
    public void TwoCalls_GeneratedMapsInTheFirst_AndNoProfileInEither_Build()
    {
        GeneratedMapRegistry.RegisterFactory<User, UserDto>(user => new UserDto { Id = user.Id });

        var mapper = MapperOf(Calls(cfg => cfg.UseGeneratedMaps(), cfg => cfg.Use<AppendA>()));

        mapper.Map<UserDto>(new User { Id = 4 }).Id.Should().Be(4);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void TwoCalls_MiddlewareOfOneCall_RunsForTheMapOfTheOther(bool middlewareFirst)
    {
        var middleware = Both(AddressMap, cfg => cfg.Use<AppendA>());
        var services = middlewareFirst ? Calls(middleware, WidgetTag("t")) : Calls(WidgetTag("t"), middleware);

        NameAfterMiddleware(MapperOf(services)).Should().Be($"{WidgetName}A");
    }

    [Fact]
    public void TwoCalls_SameMiddlewareTypeInBoth_RunsOnce()
    {
        var middleware = Both(AddressMap, cfg => cfg.Use<AppendA>());

        NameAfterMiddleware(MapperOf(Calls(middleware, middleware, WidgetTag("t")))).Should().Be($"{WidgetName}A");
    }

    [Fact]
    public void TwoCalls_DifferentMiddlewareTypes_BothRunInCallOrder()
    {
        var services = Calls(Both(AddressMap, cfg => cfg.Use<AppendA>()), cfg => cfg.Use<AppendB>(), WidgetTag("t"));

        NameAfterMiddleware(MapperOf(services)).Should().Be($"{WidgetName}BA", "the first middleware wraps the second");
    }

    [Fact]
    public void OneCall_SameMiddlewareTypeTwice_BothRun()
    {
        var services = Calls(Both(WidgetTag("t"), cfg => cfg.Use<AppendA>().Use<AppendA>()));

        NameAfterMiddleware(MapperOf(services)).Should().Be($"{WidgetName}AA");
    }

    [Fact]
    public void TwoCalls_LaterCallRepeatsAnEarlierTypeTwice_NoneAreAdded()
    {
        var services = Calls(Both(AddressMap, cfg => cfg.Use<AppendA>()), cfg => cfg.Use<AppendA>().Use<AppendA>(), WidgetTag("t"));

        NameAfterMiddleware(MapperOf(services)).Should().Be($"{WidgetName}A");
    }

    // ── The lifetime of IMapper ───────────────────────────────────────────────

    private static ServiceCollection WithTagger(params Action<MapperConfigurationBuilder>[] calls)
    {
        var services = Calls(calls);
        services.AddSingleton<ITagger>(new PrefixTagger("svc"));
        return services;
    }

    private static readonly Action<MapperConfigurationBuilder> ResolverMap = cfg => cfg.AddProfile<WidgetProfile<TagResolver>>();

    private static bool IsScoped(IServiceCollection services)
    {
        using var provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });
        using var first = provider.CreateScope();
        using var second = provider.CreateScope();
        var inFirst = first.ServiceProvider.GetRequiredService<IMapper>();
        return inFirst == first.ServiceProvider.GetRequiredService<IMapper>()
            && inFirst != second.ServiceProvider.GetRequiredService<IMapper>();
    }

    [Fact]
    public void TwoCalls_NeitherUsesTheContainer_IMapperIsASingleton()
    {
        using var provider = Calls(WidgetTag("t"), AddressMap).BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });

        provider.GetRequiredService<IMapper>().Should().BeSameAs(provider.CreateScope().ServiceProvider.GetRequiredService<IMapper>());
    }

    [Fact]
    public void TwoCalls_LaterOneAddsAResolver_IMapperIsScopedAndMapsBoth()
    {
        var services = WithTagger(AddressMap, ResolverMap);

        IsScoped(services).Should().BeTrue();
        using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();
        var mapper = scope.ServiceProvider.GetRequiredService<IMapper>();
        TagOf(mapper).Should().Be($"svc:{WidgetName}");
        mapper.Map<Address, AddressDto>(new Address { City = "Oslo" }).City.Should().Be("Oslo");
    }

    [Fact]
    public void ThreeCalls_AfterOneAddsAResolver_AFurtherCallWithNoneStaysScoped()
    {
        IsScoped(WithTagger(AddressMap, ResolverMap, TicketMap)).Should().BeTrue();
    }

    [Fact]
    public void TwoCalls_LaterOneReplacesTheOnlyResolverMap_IMapperIsASingletonAgain()
    {
        var services = Calls(ResolverMap, WidgetTag("plain"));

        services.Single(d => d.ServiceType == typeof(IMapper)).Lifetime.Should().Be(ServiceLifetime.Singleton);
        TagOf(MapperOf(services)).Should().Be("plain");
    }

    [Fact]
    public void TwoCalls_EarlierOneAddsAResolver_IMapperIsScoped()
    {
        IsScoped(WithTagger(ResolverMap, AddressMap)).Should().BeTrue();
    }

    // ── What the calls add to the collection ──────────────────────────────────

    private static (Type Service, ServiceLifetime Lifetime, bool IsInstance, bool IsFactory, Type? Implementation) ShapeOf(ServiceDescriptor descriptor)
        => (descriptor.ServiceType, descriptor.Lifetime, descriptor.ImplementationInstance is not null,
            descriptor.ImplementationFactory is not null, descriptor.ImplementationType);

    [Fact]
    public void OneCall_AddsAConfigurationInstanceAndASingletonIMapperFactory()
    {
        Calls(WidgetTag("t")).Select(ShapeOf).Should().Equal(
            (typeof(MapperConfiguration), ServiceLifetime.Singleton, true, false, null),
            (typeof(IMapper), ServiceLifetime.Singleton, false, true, null));
    }

    [Fact]
    public void OneCallWithAResolver_AddsAConfigurationInstanceAScopedIMapperFactoryAndATransientResolver()
    {
        Calls(ResolverMap).Select(ShapeOf).Should().Equal(
            (typeof(MapperConfiguration), ServiceLifetime.Singleton, true, false, null),
            (typeof(IMapper), ServiceLifetime.Scoped, false, true, null),
            (typeof(TagResolver), ServiceLifetime.Transient, false, false, typeof(TagResolver)));
    }

    [Fact]
    public void TwoCalls_LeaveOneConfigurationAndOneIMapperDescriptor()
    {
        var services = Calls(WidgetTag("t"), AddressMap);

        services.Select(d => d.ServiceType).Should().Equal(typeof(MapperConfiguration), typeof(IMapper));
    }

    [Theory]
    [InlineData(Position.Before)]
    [InlineData(Position.Between)]
    [InlineData(Position.After)]
    public void UserIMapper_StaysInTheCollection_AndWinsOnlyWhenRegisteredAfterTheCalls(Position position)
    {
        var userMapper = TestMappers.MapperFor(maps => maps.Add<Widget, WidgetDto>());
        var services = CallsAround(position, registered => registered.AddSingleton(userMapper));

        services.Count(d => d.ServiceType == typeof(IMapper) && d.ImplementationInstance == userMapper).Should().Be(1);
        (MapperOf(services) == userMapper).Should().Be(position == Position.After);
    }

    [Theory]
    [InlineData(Position.Before)]
    [InlineData(Position.Between)]
    [InlineData(Position.After)]
    public void UserConfiguration_StaysInTheCollection_AndWinsOnlyWhenRegisteredAfterTheCalls(Position position)
    {
        var userConfiguration = TestMappers.ConfigurationFor(maps => maps.Add<Widget, WidgetDto>());
        var services = CallsAround(position, registered => registered.AddSingleton(userConfiguration));

        services.Count(d => d.ServiceType == typeof(MapperConfiguration) && d.ImplementationInstance == userConfiguration).Should().Be(1);
        (services.BuildServiceProvider().GetRequiredService<MapperConfiguration>() == userConfiguration)
            .Should().Be(position == Position.After);
    }

    private static ServiceCollection CallsAround(Position position, Action<IServiceCollection> register)
    {
        var services = new ServiceCollection();
        if (position == Position.Before) register(services);
        services.AddDeltaMapper(WidgetTag("one"));
        if (position == Position.Between) register(services);
        services.AddDeltaMapper(AddressMap);
        if (position == Position.After) register(services);
        return services;
    }

    // ── A call that fails, collections that are separate, providers that were built ──

    private static readonly Action<MapperConfigurationBuilder> BrokenLink
        = Maps(maps => maps.Add<InheritanceMapTests.Animal, InheritanceMapTests.AnimalDto>().Include<InheritanceMapTests.Dog, InheritanceMapTests.DogDto>());

    [Fact]
    public void LaterCallThrowsInConfigure_EarlierRegistrationStillWorks_AndNothingLeaksIn()
    {
        var services = Calls(WidgetTag("one"));

        var act = () => services.AddDeltaMapper(cfg =>
        {
            cfg.Use<AppendA>().CreateTypeConverter<int, string>(_ => "leaked");
            cfg.AddProfile(new MapsProfile(maps => maps.Add<Address, AddressDto>()));
            throw new InvalidOperationException("module failed");
        });
        act.Should().Throw<InvalidOperationException>();
        services.AddDeltaMapper(Both(TicketMap, Maps(maps => maps.Add<User, UserDto>())));

        var mapper = MapperOf(services);
        TagOf(mapper).Should().Be("one");
        NameAfterMiddleware(mapper).Should().Be(WidgetName, "the failed call's middleware is not part of the configuration");
        mapper.Invoking(m => m.Map<Address, AddressDto>(new Address())).Should().Throw<DeltaMapperException>();
        mapper.Map<User, UserDto>(new User { Id = 3 }).Id.Should().Be(3);
        mapper.Map<Ticket, TicketDto>(new Ticket { Number = 7 }).Number.Should().NotBe("leaked");
    }

    [Fact]
    public void LaterCallThrowsInBuild_CollectionIsUnchanged_AndEarlierRegistrationStillWorks()
    {
        var services = Calls(WidgetTag("one"));
        var before = services.ToList();

        var act = () => services.AddDeltaMapper(BrokenLink);

        act.Should().Throw<DeltaMapperException>();
        services.Should().Equal(before);
        TagOf(MapperOf(services)).Should().Be("one");
    }

    [Fact]
    public void LaterCallThrowsInBuild_ACallAfterwardsStillMergesTheEarlierOne()
    {
        var services = Calls(WidgetTag("one"));
        try { services.AddDeltaMapper(BrokenLink); } catch (DeltaMapperException) { }

        services.AddDeltaMapper(AddressMap);

        var mapper = MapperOf(services);
        TagOf(mapper).Should().Be("one");
        mapper.Map<Address, AddressDto>(new Address { City = "Oslo" }).City.Should().Be("Oslo");
    }

    [Fact]
    public void SeparateCollections_ShareNothing()
    {
        var first = MapperOf(Calls(WidgetTag("one")));
        var second = MapperOf(Calls(AddressMap));

        TagOf(first).Should().Be("one");
        first.Invoking(m => m.Map<Address, AddressDto>(new Address())).Should().Throw<DeltaMapperException>();
        second.Invoking(m => m.Map<Widget, WidgetDto>(new Widget())).Should().Throw<DeltaMapperException>();
    }

    [Fact]
    public void ProviderBuiltBetweenCalls_KeepsItsOwnConfiguration()
    {
        var services = Calls(WidgetTag("one"));
        using var early = services.BuildServiceProvider();
        var earlyConfiguration = early.GetRequiredService<MapperConfiguration>();

        services.AddDeltaMapper(AddressMap);
        services.AddDeltaMapper(WidgetTag("two"));
        using var late = services.BuildServiceProvider();

        early.GetRequiredService<MapperConfiguration>().Should().BeSameAs(earlyConfiguration);
        TagOf(early.GetRequiredService<IMapper>()).Should().Be("one");
        early.GetRequiredService<IMapper>().Invoking(m => m.Map<Address, AddressDto>(new Address())).Should().Throw<DeltaMapperException>();
        TagOf(late.GetRequiredService<IMapper>()).Should().Be("two");
        late.GetRequiredService<IMapper>().Map<Address, AddressDto>(new Address { City = "Oslo" }).City.Should().Be("Oslo");
    }

    // ── Generated maps and links that build again ─────────────────────────────

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void TwoCalls_GeneratedMapsInOneAndProfilesInTheOther_BothWork(bool generatedFirst)
    {
        GeneratedMapRegistry.RegisterFactory<User, UserDto>(user => new UserDto { Id = user.Id });
        Action<MapperConfigurationBuilder> generated = cfg => cfg.UseGeneratedMaps();
        var services = generatedFirst ? Calls(generated, WidgetTag("one")) : Calls(WidgetTag("one"), generated);

        var mapper = MapperOf(services);

        mapper.Map<UserDto>(new User { Id = 4 }).Id.Should().Be(4);
        TagOf(mapper).Should().Be("one");
    }

    [Fact]
    public void ThreeCalls_InheritanceLinksAndReverseMapsOfTheFirstSurviveEveryBuild()
    {
        var animals = Maps(maps =>
        {
            maps.Add<InheritanceMapTests.Animal, InheritanceMapTests.AnimalDto>()
                .ForMember(d => d.Name, o => o.MapFrom(s => s.Title))
                .Include<InheritanceMapTests.Dog, InheritanceMapTests.DogDto>();
            maps.Add<InheritanceMapTests.Dog, InheritanceMapTests.DogDto>().ReverseMap();
        });
        var mapper = MapperOf(Calls(animals, AddressMap, TicketMap));
        InheritanceMapTests.Animal pet = new InheritanceMapTests.Dog { Title = "Rex", Breed = "Lab" };

        var dto = mapper.Map<InheritanceMapTests.AnimalDto>(pet);
        var back = mapper.Map<InheritanceMapTests.Dog>(new InheritanceMapTests.DogDto { Name = "Rex", Breed = "Lab" });

        dto.Should().BeOfType<InheritanceMapTests.DogDto>().Which.Should().BeEquivalentTo(new InheritanceMapTests.DogDto { Name = "Rex", Breed = "Lab" });
        back.Breed.Should().Be("Lab");
    }
}
