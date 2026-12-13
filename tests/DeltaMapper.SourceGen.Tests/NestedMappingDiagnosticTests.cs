using DeltaMapper.SourceGen.Tests.Helpers;
using FluentAssertions;
using Xunit;

namespace DeltaMapper.SourceGen.Tests;

/// <summary>DM001 and DM004 agree with the emitter about members it maps through a pair of the same class.</summary>
public class NestedMappingDiagnosticTests
{
    private const string Models = """
        using System.Collections.Generic;
        using DeltaMapper;

        namespace MyApp
        {
            public class AddressSource { public string Street { get; set; } = ""; }
            public class AddressDest { public string Street { get; set; } = ""; }
            public class ItemSource { public int Id { get; set; } }
            public class ItemDest { public int Id { get; set; } }

            public class OrderSource
            {
                public AddressSource Address { get; set; } = new();
                public AddressSource Billing { get; set; } = new();
                public List<ItemSource> Items { get; set; } = new();
                public ItemSource[] Parts { get; set; } = new ItemSource[0];
            }

            public class OrderDest
            {
                public AddressDest Address { get; set; } = new();
                public AddressDest Shipping { get; set; } = new();
                public List<ItemDest> Items { get; set; } = new();
                public ItemDest[] Parts { get; set; } = new ItemDest[0];
            }
        """;

    [Fact]
    public void NestedAndElementPairs_OfTheSameProfileClass_RaiseNoDM001()
    {
        const string profile = """
                [GenerateMap(typeof(AddressSource), typeof(AddressDest))]
                [GenerateMap(typeof(ItemSource), typeof(ItemDest))]
                [GenerateMap(typeof(OrderSource), typeof(OrderDest))]
                [IgnoreMember(typeof(OrderSource), typeof(OrderDest), "Shipping")]
                public partial class P { }
            }
            """;

        GeneratorTestHelper.Dm001Messages(Models + profile).Should().BeEmpty(
            "the emitter maps Address, Items and Parts through the pairs registered in the same class");
    }

    [Fact]
    public void NestedAndElementPairs_RegisteredInAnotherProfileClass_StillRaiseDM001()
    {
        const string profile = """
                [GenerateMap(typeof(AddressSource), typeof(AddressDest))]
                [GenerateMap(typeof(ItemSource), typeof(ItemDest))]
                public partial class Parts { }

                [GenerateMap(typeof(OrderSource), typeof(OrderDest))]
                [IgnoreMember(typeof(OrderSource), typeof(OrderDest), "Shipping")]
                public partial class Order { }
            }
            """;

        var result = GeneratorTestHelper.RunGenerator(Models + profile);

        result.Diagnostics.Where(d => d.Id == "DM001").Select(d => d.GetMessage()).Should().HaveCount(3)
            .And.Contain(m => m.Contains("'Address'"))
            .And.Contain(m => m.Contains("'Items'"))
            .And.Contain(m => m.Contains("'Parts'"));
        result.GeneratedTrees.Single(t => t.FilePath.EndsWith("MyApp.Order-MyApp.OrderSource-MyApp.OrderDest.g.cs"))
            .ToString().Should().NotContain("dst.Address").And.NotContain("dst.Items");
    }

    [Fact]
    public void MapMemberOnto_ANestedMemberWithAPairInTheSameClass_RaisesNoDM004()
    {
        const string profile = """
                [GenerateMap(typeof(AddressSource), typeof(AddressDest))]
                [GenerateMap(typeof(ItemSource), typeof(ItemDest))]
                [GenerateMap(typeof(OrderSource), typeof(OrderDest))]
                [MapMember(typeof(OrderSource), typeof(OrderDest), "Shipping", "Billing")]
                public partial class P { }
            }
            """;

        GeneratorTestHelper.RunGenerator(Models + profile).Diagnostics
            .Should().NotContain(d => d.Id == "DM004", "the emitter maps Billing onto Shipping through the address pair");
    }

    [Theory]
    [InlineData("Shipping", "Billing")]
    [InlineData("Parts", "Items")]
    public void MapMemberOnto_ANestedOrCollectionMemberWithNoPair_StillRaisesDM004(string dstMember, string srcMember)
    {
        var profile = $$"""
                [GenerateMap(typeof(OrderSource), typeof(OrderDest))]
                [MapMember(typeof(OrderSource), typeof(OrderDest), "{{dstMember}}", "{{srcMember}}")]
                public partial class P { }
            }
            """;

        GeneratorTestHelper.RunGenerator(Models + profile).Diagnostics
            .Should().ContainSingle(d => d.Id == "DM004" && d.GetMessage().Contains($"'{dstMember}'"),
                "without a pair in the class the emitter skips the member, so the override cannot apply");
    }
}
