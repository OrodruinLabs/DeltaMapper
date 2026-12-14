using System.Reflection;
using System.Reflection.Emit;
using DeltaMapper.EFCore;
using FluentAssertions;
using Xunit;

namespace DeltaMapper.IntegrationTests;

/// <summary>A NullSubstitute collection on a proxy: null gives the substitute, a value to map is skipped.</summary>
public class EFCoreProxyNullSubstituteTests
{
    public class Item { }

    public class SpecialItem : Item { }

    public class Shelf
    {
        public IEnumerable<Item>? Items { get; set; }
    }

    public class ShelfDto
    {
        public List<SpecialItem>? Items { get; set; }
    }

    private sealed class ShelfProfile : Profile
    {
        public ShelfProfile()
        {
            CreateMap<Item, SpecialItem>();
            CreateMap<Shelf, ShelfDto>()
                .ForMember(d => d.Items, o => o.NullSubstitute(new List<SpecialItem>()));
        }
    }

    /// <summary>Builds the entity subclass in an assembly named as Castle.Core names its proxy assembly.</summary>
    private static Shelf NewProxyOf()
    {
        var assembly = AssemblyBuilder.DefineDynamicAssembly(
            new AssemblyName("DynamicProxyGenAssembly2"), AssemblyBuilderAccess.Run);
        var type = assembly.DefineDynamicModule("proxies")
            .DefineType("ShelfProxy", TypeAttributes.Public | TypeAttributes.Class, typeof(Shelf));
        type.DefineDefaultConstructor(MethodAttributes.Public);
        return (Shelf)Activator.CreateInstance(type.CreateType())!;
    }

    private static IMapper EFCoreMapper() => MapperConfiguration.Create(cfg =>
    {
        cfg.AddEFCoreSupport();
        cfg.AddProfile<ShelfProfile>();
    }).CreateMapper();

    [Fact]
    public void A_proxy_entity_keeps_the_held_instance_of_a_NullSubstitute_collection_member()
    {
        var held = new List<SpecialItem> { new() };
        var proxy = NewProxyOf();
        proxy.Items = held;

        var dto = EFCoreMapper().Map<Shelf, ShelfDto>(proxy);

        dto.Items.Should().BeSameAs(held);
    }

    [Fact]
    public void A_proxy_entity_with_a_null_NullSubstitute_collection_member_gets_the_substitute()
    {
        var proxy = NewProxyOf();
        proxy.Items = null;

        var dto = EFCoreMapper().Map<Shelf, ShelfDto>(proxy);

        dto.Items.Should().BeEmpty().And.NotBeNull();
    }

    [Fact]
    public void A_proxy_entity_skips_a_held_collection_that_needs_mapping()
    {
        var proxy = NewProxyOf();
        proxy.Items = new List<Item> { new() };

        var dto = EFCoreMapper().Map<Shelf, ShelfDto>(proxy);

        dto.Items.Should().BeNull();
    }

    [Fact]
    public void A_plain_entity_maps_a_held_collection_that_needs_mapping_under_EF_Core_support()
    {
        var plain = new Shelf { Items = new List<Item> { new() } };

        var dto = EFCoreMapper().Map<Shelf, ShelfDto>(plain);

        dto.Items.Should().ContainSingle();
    }
}
