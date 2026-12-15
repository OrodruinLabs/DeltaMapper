using System.Runtime.CompilerServices;
using DeltaMapper.Runtime;
using DeltaMapper.UnitTests.TestModels;
using FluentAssertions;
using Xunit;
using static DeltaMapper.UnitTests.TestMappers;

namespace DeltaMapper.UnitTests;

/// <summary>Pins that a mapper is collectable once dropped, and that a live mapper keeps nothing it mapped.</summary>
[Collection(TestCollections.SharedStatics)]
public class MapperRetentionTests : IDisposable
{
    private const int CollectionPasses = 3;
    private const int MappedCount = 8;

    public void Dispose() => GeneratedMapRegistry.Clear();

    [Fact]
    public void Map_GeneratedFactoryPair_DroppedMapperAndConfigurationAreCollected()
    {
        GeneratedMapRegistry.RegisterFactory<IdentityFactorySource, IdentityFactoryDto>(
            s => new IdentityFactoryDto { Name = s.Name });

        var (mapper, config) = MapOnceThenDrop<IdentityFactorySource, IdentityFactoryDto>(
            maps => maps.Add<IdentityItem, IdentityItemDto>());

        CollectGarbage();

        mapper.IsAlive.Should().BeFalse("a static route slot must not keep the mapper alive");
        config.IsAlive.Should().BeFalse("a static route slot must not keep the configuration alive");
    }

    [Fact]
    public void Map_RuntimeMapPair_DroppedMapperAndConfigurationAreCollected()
    {
        var (mapper, config) = MapOnceThenDrop<IdentityItem, IdentityItemDto>(
            maps => maps.Add<IdentityItem, IdentityItemDto>().AfterMap((_, _) => { }));

        CollectGarbage();

        mapper.IsAlive.Should().BeFalse("a static route slot must not keep the mapper alive");
        config.IsAlive.Should().BeFalse("a static route slot must not keep the configuration alive");
    }

    [Fact]
    public void Map_RuntimeMap_LiveMapperDoesNotKeepSourcesOrDestinations()
    {
        var mapper = MapperFor(maps => maps.Add<IdentityItem, IdentityItemDto>());

        var (sources, destinations) = MapThenDrop<IdentityItem>(mapper, (m, s) => m.Map<IdentityItem, IdentityItemDto>(s));

        AssertNothingKept(sources, destinations);
        GC.KeepAlive(mapper);
    }

    [Fact]
    public void Map_GeneratedFactoryRoute_LiveMapperDoesNotKeepSourcesOrDestinations()
    {
        GeneratedMapRegistry.RegisterFactory<IdentityFactorySource, IdentityFactoryDto>(
            s => new IdentityFactoryDto { Name = s.Name });
        var mapper = MapperFor(maps => maps.Add<IdentityItem, IdentityItemDto>());

        var (sources, destinations) = MapThenDrop<IdentityFactorySource>(mapper, (m, s) => m.Map<IdentityFactorySource, IdentityFactoryDto>(s));

        AssertNothingKept(sources, destinations);
        GC.KeepAlive(mapper);
    }

    [Fact]
    public void Map_CollectionRoot_LiveMapperDoesNotKeepSourcesOrDestinations()
    {
        var mapper = MapperFor(maps => maps.Add<IdentityItem, IdentityItemDto>());

        var (sources, destinations) = MapThenDrop<IdentityItem>(mapper, (m, s) => m.Map<IdentityItem, IdentityItemDto>([s])[0]);

        AssertNothingKept(sources, destinations);
        GC.KeepAlive(mapper);
    }

    [Fact]
    public void Patch_LiveMapperDoesNotKeepSourcesDestinationsOrTheirSnapshots()
    {
        var mapper = MapperFor(maps => maps.Add<IdentityItem, IdentityItemDto>());

        var (sources, destinations) = MapThenDrop<IdentityItem>(mapper, (m, s) =>
        {
            s.Name = "changed";
            var destination = new IdentityItemDto();
            m.Patch(s, destination);
            return destination;
        });

        AssertNothingKept(sources, destinations);
        GC.KeepAlive(mapper);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static (WeakReference[] Sources, WeakReference[] Destinations) MapThenDrop<TSource>(
        IMapper mapper, Func<IMapper, TSource, object> map)
        where TSource : class, new()
    {
        var sources = new WeakReference[MappedCount];
        var destinations = new WeakReference[MappedCount];
        for (var i = 0; i < MappedCount; i++)
        {
            var source = new TSource();
            sources[i] = new WeakReference(source);
            destinations[i] = new WeakReference(map(mapper, source));
        }

        return (sources, destinations);
    }

    private static void AssertNothingKept(WeakReference[] sources, WeakReference[] destinations)
    {
        CollectGarbage();

        sources.Count(source => source.IsAlive).Should().Be(0, "a live mapper must not hold a source it mapped");
        destinations.Count(destination => destination.IsAlive).Should().Be(0, "a live mapper must not hold a destination it produced");
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static (WeakReference Mapper, WeakReference Config) MapOnceThenDrop<TSource, TDestination>(Action<MapsProfile> maps)
        where TSource : class, new()
    {
        var config = ConfigurationFor(maps);
        var mapper = config.CreateMapper();
        mapper.Map<TSource, TDestination>(new TSource());
        return (new WeakReference(mapper), new WeakReference(config));
    }

    private static void CollectGarbage()
    {
        for (var pass = 0; pass < CollectionPasses; pass++)
        {
            GC.Collect();
            GC.WaitForPendingFinalizers();
        }
    }
}
