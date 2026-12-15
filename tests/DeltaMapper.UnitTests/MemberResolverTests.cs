using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using Xunit;
using static DeltaMapper.UnitTests.TestMappers;

namespace DeltaMapper.UnitTests;

/// <summary>A member resolver reads the services of the provider its mapper is bound to.</summary>
public class MemberResolverTests
{
    private const string Prefix = "tag";
    private const string WidgetName = "gear";
    private const int SpareCount = 5;

    private static MapperConfiguration ConfigurationUsing<TResolver>() where TResolver : class, IMemberResolver<Widget, string>
        => MapperConfiguration.Create(cfg => cfg.AddProfile<WidgetProfile<TResolver>>());

    private static ServiceProvider ProviderWith(Action<IServiceCollection> register)
    {
        var services = new ServiceCollection();
        register(services);
        return services.BuildServiceProvider();
    }

    private static Shelf ShelfWithSpares()
        => new()
        {
            Main = new Widget { Name = WidgetName },
            Spares = [.. Enumerable.Range(1, SpareCount).Select(i => new Widget { Name = WidgetName + i })],
        };

    [Fact]
    public void Resolver_ReadsInjectedService()
    {
        using var provider = ProviderWith(s => s.AddSingleton<ITagger>(new PrefixTagger(Prefix)).AddTransient<TagResolver>());
        var mapper = ConfigurationUsing<TagResolver>().CreateMapper(provider);

        var dto = mapper.Map<Widget, WidgetDto>(new Widget { Name = WidgetName });

        dto.Tag.Should().Be($"{Prefix}:{WidgetName}");
        dto.Name.Should().Be(WidgetName);
    }

    [Fact]
    public void CreateMapper_WithoutProvider_Throws()
    {
        var config = ConfigurationUsing<TagResolver>();

        var act = () => config.CreateMapper();

        act.Should().Throw<DeltaMapperException>()
            .WithMessage($"*{nameof(TagResolver)}*AddDeltaMapper*CreateMapper(IServiceProvider)*");
    }

    [Fact]
    public void CreateMapperWithProvider_NonDi_Works()
    {
        var provider = new FixedServiceProvider(new TagResolver(new PrefixTagger(Prefix)));
        var mapper = ConfigurationUsing<TagResolver>().CreateMapper(provider);

        mapper.Map<Widget, WidgetDto>(new Widget { Name = WidgetName }).Tag.Should().Be($"{Prefix}:{WidgetName}");
    }

    [Fact]
    public void CreateMapperWithProvider_ConfigurationWithoutResolvers_Maps()
    {
        var config = MapperConfiguration.Create(cfg => cfg.AddProfile(new MapsProfile(p => p.Add<Widget, WidgetDto>())));

        var mapper = config.CreateMapper(new FixedServiceProvider());

        mapper.Map<Widget, WidgetDto>(new Widget { Name = WidgetName }).Name.Should().Be(WidgetName);
    }

    [Fact]
    public void GetProjection_ResolverMember_IsRefusedByName()
    {
        var config = ConfigurationUsing<TagResolver>();

        var act = () => config.GetProjection<Widget, WidgetDto>();

        act.Should().Throw<DeltaMapperException>().WithMessage($"*MapFrom<{nameof(TagResolver)}>*'{nameof(WidgetDto.Tag)}'*");
    }

    [Fact]
    public void Resolver_OnAMapThatKeepsNoIdentityState_Runs()
    {
        using var provider = ProviderWith(s => s.AddSingleton<ITagger>(new PrefixTagger(Prefix)).AddTransient<TagResolver>());
        var config = ConfigurationFor(maps => maps.Add<Widget, WidgetDto>().ForMember(d => d.Tag, o => o.MapFrom<TagResolver, string>()));

        var dto = config.CreateMapper(provider).Map<Widget, WidgetDto>(new Widget { Name = WidgetName });

        dto.Tag.Should().Be($"{Prefix}:{WidgetName}");
    }

    [Fact]
    public void Resolver_OnTheOnlyChildOfAMapThatKeepsNoIdentityState_Runs()
    {
        using var provider = ProviderWith(s => s.AddSingleton<ITagger>(new PrefixTagger(Prefix)).AddTransient<TagResolver>());
        var config = ConfigurationFor(maps =>
        {
            maps.Add<Widget, WidgetDto>().ForMember(d => d.Tag, o => o.MapFrom<TagResolver, string>());
            maps.Add<Cabinet, CabinetDto>();
        });

        var dto = config.CreateMapper(provider).Map<Cabinet, CabinetDto>(new Cabinet { Only = new Widget { Name = WidgetName } });

        dto.Only!.Tag.Should().Be($"{Prefix}:{WidgetName}");
    }

    [Fact]
    public void Resolver_ResolvesOnNestedAndElementMaps()
    {
        using var provider = ProviderWith(s => s.AddSingleton<ITagger>(new PrefixTagger(Prefix)).AddTransient<TagResolver>());
        var mapper = ConfigurationUsing<TagResolver>().CreateMapper(provider);

        var dto = mapper.Map<Shelf, ShelfDto>(ShelfWithSpares());

        dto.Main!.Tag.Should().Be($"{Prefix}:{WidgetName}");
        dto.Spares.Select(w => w.Tag).Should().Equal(Enumerable.Range(1, SpareCount).Select(i => $"{Prefix}:{WidgetName}{i}"));
    }

    [Fact]
    public void Resolver_ResolvedOncePerRootCall_ForList()
    {
        var counter = new ResolverCounter();
        using var provider = ProviderWith(s => s.AddSingleton(counter).AddTransient<CountedTagResolver>());
        var mapper = ConfigurationUsing<CountedTagResolver>().CreateMapper(provider);
        var widgets = Enumerable.Range(1, SpareCount).Select(i => new Widget { Name = WidgetName + i }).ToList();

        var mapped = mapper.Map<Widget, WidgetDto>(widgets);

        mapped.Select(w => w.Tag).Should().Equal(widgets.Select(w => w.Name));
        counter.Built.Should().Be(1, "a list is one root call, so the container is asked once for the resolver type");
    }

    [Fact]
    public void Resolver_ResolvedOncePerRootCall_ForNestedMembers()
    {
        var counter = new ResolverCounter();
        using var provider = ProviderWith(s => s.AddSingleton(counter).AddTransient<CountedTagResolver>());
        var mapper = ConfigurationUsing<CountedTagResolver>().CreateMapper(provider);

        mapper.Map<Shelf, ShelfDto>(ShelfWithSpares());
        counter.Built.Should().Be(1, "the main widget and every spare share the call's resolver");

        mapper.Map<Shelf, ShelfDto>(ShelfWithSpares());
        counter.Built.Should().Be(2, "each root call asks again, so a scoped service is read in its own scope");
    }

    [Fact]
    public void Resolver_MappingOntoAnExistingDestination_Runs()
    {
        using var provider = ProviderWith(s => s.AddSingleton<ITagger>(new PrefixTagger(Prefix)).AddTransient<TagResolver>());
        var mapper = ConfigurationUsing<TagResolver>().CreateMapper(provider);
        var existing = new WidgetDto { Tag = "old" };

        mapper.Map(new Widget { Name = WidgetName }, existing);

        existing.Tag.Should().Be($"{Prefix}:{WidgetName}");
    }

    private static Widget NewWidget() => new() { Name = WidgetName };

    private static readonly IReadOnlyDictionary<string, Func<IMapper, string>> EntryPoints = new Dictionary<string, Func<IMapper, string>>
    {
        ["Map<S,D>(source)"] = m => m.Map<Widget, WidgetDto>(NewWidget()).Tag,
        ["Map<D>(object)"] = m => m.Map<WidgetDto>((object)NewWidget()).Tag,
        ["Map<List<D>>(object)"] = m => m.Map<List<WidgetDto>>(new List<Widget> { NewWidget() }).Single().Tag,
        ["Map<S,D>(IEnumerable)"] = m => m.Map<Widget, WidgetDto>(new List<Widget> { NewWidget() }).Single().Tag,
        ["Map(object,Type,Type)"] = m => ((WidgetDto)m.Map(NewWidget(), typeof(Widget), typeof(WidgetDto))).Tag,
        ["Map<S,D>(source,existing)"] = m => m.Map(NewWidget(), new WidgetDto()).Tag,
        ["Map(object,object)"] = m => ((WidgetDto)m.Map((object)NewWidget(), (object)new WidgetDto())).Tag,
        ["Map<D>(object,existing)"] = m => m.Map<WidgetDto>((object)NewWidget(), new WidgetDto()).Tag,
        ["Patch"] = m => m.Patch(NewWidget(), new WidgetDto()).Result.Tag,
    };

    public static TheoryData<string, bool> EveryEntryPointWithAndWithoutMiddleware()
    {
        var data = new TheoryData<string, bool>();
        foreach (var entryPoint in EntryPoints.Keys)
        {
            data.Add(entryPoint, false);
            data.Add(entryPoint, true);
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(EveryEntryPointWithAndWithoutMiddleware))]
    public void Resolver_RunsThroughEveryEntryPoint(string entryPoint, bool withMiddleware)
    {
        using var provider = ProviderWith(s => s.AddSingleton<ITagger>(new PrefixTagger(Prefix)).AddTransient<TagResolver>());
        var config = MapperConfiguration.Create(cfg =>
        {
            if (withMiddleware)
                cfg.Use<PassThroughMiddleware>();
            cfg.AddProfile<WidgetProfile<TagResolver>>();
        });

        EntryPoints[entryPoint](config.CreateMapper(provider)).Should().Be($"{Prefix}:{WidgetName}");
    }

    [Fact]
    public void Resolver_BehindCondition_RunsOnlyWhenTheConditionHolds()
    {
        using var provider = ProviderWith(s => s.AddSingleton<ITagger>(new PrefixTagger(Prefix)).AddTransient<TagResolver>());
        var config = ConfigurationFor(maps => maps.Add<Widget, WidgetDto>().ForMember(d => d.Tag, o =>
        {
            o.MapFrom<TagResolver, string>();
            o.Condition(s => s.Name == WidgetName);
        }));
        var mapper = config.CreateMapper(provider);

        mapper.Map<Widget, WidgetDto>(NewWidget()).Tag.Should().Be($"{Prefix}:{WidgetName}");
        mapper.Map<Widget, WidgetDto>(new Widget { Name = "other" }).Tag.Should().BeEmpty();
    }

    [Fact]
    public void Resolver_OfAChildReachedByExplicitNestedAndCollectionMembers_Runs()
    {
        using var provider = ProviderWith(s => s.AddSingleton<ITagger>(new PrefixTagger(Prefix)).AddTransient<TagResolver>());
        var config = ConfigurationFor(maps =>
        {
            maps.Add<Widget, WidgetDto>().ForMember(d => d.Tag, o => o.MapFrom<TagResolver, string>());
            maps.Add<Crate, CrateDto>()
                .ForMember(d => d.Featured, o => o.MapFrom(s => s.Featured))
                .ForMember(d => d.Items, o => o.MapFrom(s => s.Items));
        });
        var crate = new Crate { Featured = NewWidget(), Items = [NewWidget()] };

        var dto = config.CreateMapper(provider).Map<Crate, CrateDto>(crate);

        dto.Featured!.Tag.Should().Be($"{Prefix}:{WidgetName}");
        dto.Items.Single().Tag.Should().Be($"{Prefix}:{WidgetName}");
    }

    [Fact]
    public void ExplicitResolver_NestedMapAndCollectionResult_Maps()
    {
        using var provider = ProviderWith(s => s.AddSingleton<ITagger>(new PrefixTagger(Prefix))
            .AddTransient<FeaturedWidgetResolver>().AddTransient<ItemWidgetsResolver>());
        var config = ConfigurationFor(maps =>
        {
            maps.Add<Widget, WidgetDto>();
            maps.Add<Crate, CrateDto>()
                .ForMember(d => d.Featured, o => o.MapFrom<FeaturedWidgetResolver, Widget>())
                .ForMember(d => d.Items, o => o.MapFrom<ItemWidgetsResolver, List<Widget>>());
        });

        var dto = config.CreateMapper(provider).Map<Crate, CrateDto>(new Crate { Name = WidgetName });

        dto.Featured!.Name.Should().Be($"{Prefix}:{WidgetName}");
        dto.Items.Single().Name.Should().Be($"{Prefix}:{WidgetName}");
    }

    private static MemberMapInfo TagMemberOf(MapperConfiguration config)
        => config.GetTypeMaps().Single(map => map.DestinationType == typeof(WidgetDto)).Members.Single(m => m.DestinationMember == nameof(WidgetDto.Tag));

    [Fact]
    public void MapFrom_ResolverAfterLambda_ReadsTheWholeSourceAndNoLambdaPaths()
    {
        var config = ConfigurationFor(maps => maps.Add<Widget, WidgetDto>().ForMember(d => d.Tag, o =>
        {
            o.MapFrom(s => s.Name);
            o.MapFrom<TagResolver, string>();
        }));

        var tag = TagMemberOf(config);

        tag.SourcePaths.Should().BeEmpty("the resolver replaced the lambda, so its paths are not read");
        tag.ReadsWholeSource.Should().BeTrue();
    }

    [Fact]
    public void MapFrom_LambdaAfterResolver_ReadsOnlyTheLambdaPaths()
    {
        var config = ConfigurationFor(maps => maps.Add<Widget, WidgetDto>().ForMember(d => d.Tag, o =>
        {
            o.MapFrom<TagResolver, string>();
            o.MapFrom(s => s.Name);
        }));

        var tag = TagMemberOf(config);

        tag.SourcePaths.Should().Equal(nameof(Widget.Name));
        tag.ReadsWholeSource.Should().BeFalse();
    }
}
