using DeltaMapper.SourceGen.Tests.Helpers;
using DeltaMapper.UnitTests;
using FluentAssertions;
using Xunit;

namespace DeltaMapper.SourceGen.Tests;

/// <summary>A List or array member of mapped elements is copied into a destination sized once.</summary>
public class GeneratedPresizedCopyTests
{
    private const string HandWrittenList =
        "var copy = new List<ItemDto>(s.Items.Count); foreach (var i in s.Items) copy.Add(new ItemDto { Id = i.Id, Name = i.Name });";

    private const string HandWrittenArray =
        "var copy = new ItemDto[s.Items.Length]; var n = 0; foreach (var i in s.Items) copy[n++] = new ItemDto { Id = i.Id, Name = i.Name };";

    /// <summary>Ten mapped elements allocate no more than a hand-written copy into a presized collection.</summary>
    [Theory]
    [InlineData("List<Item>", "List<ItemDto>", HandWrittenList)]
    [InlineData("Item[]", "ItemDto[]", HandWrittenArray)]
    [InlineData("List<Item>", "ItemDto[]", "var copy = new ItemDto[s.Items.Count]; var n = 0; foreach (var i in s.Items) copy[n++] = new ItemDto { Id = i.Id, Name = i.Name };")]
    [InlineData("Item[]", "List<ItemDto>", "var copy = new List<ItemDto>(s.Items.Length); foreach (var i in s.Items) copy.Add(new ItemDto { Id = i.Id, Name = i.Name });")]
    public void MappedElements_AllocateNoMoreThanAHandWrittenPresizedCopy(string srcType, string dstType, string handWritten)
    {
        var assembly = GeneratorTestHelper.CompileAndLoad(Scaffold(srcType, dstType, handWritten));
        var generated = assembly.Call<Func<object>>("MyApp.Probe", "Generated");
        var written = assembly.Call<Func<object>>("MyApp.Probe", "HandWritten");

        AllocationMeter.BytesPerCall(generated).Should().BeLessThanOrEqualTo(AllocationMeter.BytesPerCall(written));
    }

    /// <summary>A list that grows while it is copied maps the elements it held at the start, as 1.3.2 did.</summary>
    [Theory]
    [InlineData("List<ItemDto>")]
    [InlineData("ItemDto[]")]
    public void ListGrownMidCopy_MapsTheSnapshotWithoutThrowing(string dstType)
    {
        var assembly = GeneratorTestHelper.CompileAndLoad(Scaffold("List<Item>", dstType, handWritten: null));

        assembly.Call<int>("MyApp.Probe", "MappedCountWhenSourceGrowsMidCopy").Should().Be(10);
    }

    /// <summary>A null list gives null and a null element stays null, as Map does.</summary>
    [Theory]
    [InlineData("List<Item?>", "List<ItemDto?>")]
    [InlineData("Item?[]", "ItemDto?[]")]
    public void NullListAndNullElement_StayNull(string srcType, string dstType)
    {
        var assembly = GeneratorTestHelper.CompileAndLoad(Scaffold(srcType, dstType, handWritten: null));

        assembly.Call<string>("MyApp.Probe", "DescribeNullCases").Should().Be("null list: True; null element: True");
    }

    private static string Scaffold(string srcType, string dstType, string? handWritten)
    {
        var nullable = srcType.Contains('?');
        var build = srcType.EndsWith("[]", StringComparison.Ordinal)
            ? "Enumerable.Range(0, 10).Select(n => new Item { Id = n, Name = \"n\" + n }).ToArray()"
            : "Enumerable.Range(0, 10).Select(n => new Item { Id = n, Name = \"n\" + n }).ToList()";
        var nullCases = nullable ? NullCases(srcType) : "return \"\";";
        var handWrittenProbe = handWritten is null
            ? ""
            : $$"""
                public static Func<object> HandWritten()
                    {
                        var s = new Src { Items = {{build}} };
                        return () => { {{handWritten}} return new Dst { Items = copy }; };
                    }
                """;

        var growingProbe = srcType.StartsWith("List<", StringComparison.Ordinal)
            ? """
                public static int MappedCountWhenSourceGrowsMidCopy()
                    {
                        var s = new Src { Items = Enumerable.Range(0, 10).Select(n => new Item { Id = n }).ToList() };
                        ItemDto.OnIdSet = () => s.Items.Add(new Item());
                        try { return P.MapSrcToDst(s).Items.Count(); }
                        finally { ItemDto.OnIdSet = null; }
                    }
                """
            : "";

        return $$"""
            #nullable enable
            using System;
            using System.Collections.Generic;
            using System.Linq;
            using DeltaMapper;

            namespace MyApp
            {
                public class Item { public int Id { get; set; } public string Name { get; set; } = ""; }

                public class ItemDto
                {
                    public static Action? OnIdSet;

                    public int Id { get => 0; set => OnIdSet?.Invoke(); }

                    public string Name { get; set; } = "";
                }

                public class Src { public {{srcType}} Items { get; set; } = default!; }

                public class Dst { public {{dstType}} Items { get; set; } = default!; }

                [GenerateMap(typeof(Src), typeof(Dst))]
                [GenerateMap(typeof(Item), typeof(ItemDto))]
                public partial class P { }

                public static class Probe
                {
                    public static Func<object> Generated()
                    {
                        var s = new Src { Items = {{build}} };
                        return () => P.MapSrcToDst(s);
                    }

                    {{handWrittenProbe}}

                    {{growingProbe}}

                    public static string DescribeNullCases() { {{nullCases}} }
                }
            }
            """;
    }

    private static string NullCases(string srcType)
    {
        var withNullElement = srcType.EndsWith("[]", StringComparison.Ordinal)
            ? "new Item?[] { new Item(), null }"
            : "new List<Item?> { new Item(), null }";

        return $$"""
            var nullList = P.MapSrcToDst(new Src { Items = null! });
            var nullElement = P.MapSrcToDst(new Src { Items = {{withNullElement}} });
            return $"null list: {nullList.Items is null}; null element: {nullElement.Items![1] is null}";
            """;
    }
}
