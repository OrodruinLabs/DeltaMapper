using System.Runtime.CompilerServices;
using DeltaMapper.Runtime;
using DeltaMapper.UnitTests.TestModels;
using FluentAssertions;
using Xunit;
using static DeltaMapper.UnitTests.TestMappers;

namespace DeltaMapper.UnitTests;

/// <summary>Pins that a mapper and its configuration are collectable once the caller drops them.</summary>
[Collection(TestCollections.SharedStatics)]
public class MapperRetentionTests : IDisposable
{
    private const int CollectionPasses = 3;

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
