using DeltaMapper.SourceGen.Tests.Helpers;
using FluentAssertions;
using Xunit;

namespace DeltaMapper.SourceGen.Tests;

/// <summary>Every way a generated map reaches the copy method of a List or array member of mapped elements.</summary>
public class GeneratedPresizedCopyMemberTests
{
    private const string Source = """
        using System;
        using System.Collections.Generic;
        using System.Linq;
        using DeltaMapper;

        namespace MyApp
        {
            public class Item { public int Id { get; set; } }
            public class ItemDto { public int Id { get; set; } }

            public class Src { public List<Item> Items { get; set; } = new(); }
            public class SettableDst { public List<ItemDto> Items { get; set; } = new(); }
            public class InitOnlyDst { public List<ItemDto> Items { get; init; } = new(); }
            public class RequiredDst { public required List<ItemDto> Items { get; set; } }
            public class ArrayDst { public ItemDto[] Items { get; set; } = Array.Empty<ItemDto>(); }

            [GenerateMap(typeof(Item), typeof(ItemDto))]
            [GenerateMap(typeof(Src), typeof(SettableDst))]
            [GenerateMap(typeof(Src), typeof(InitOnlyDst))]
            [GenerateMap(typeof(Src), typeof(RequiredDst))]
            [GenerateMap(typeof(Src), typeof(ArrayDst))]
            public partial class P { }

            public class Unrelated { }

            public class GeneratedOnlyProfile : Profile
            {
                public GeneratedOnlyProfile() => CreateMap<Unrelated, Unrelated>();
            }

            public static class Probe
            {
                private static Src Three() => new() { Items = { new Item { Id = 1 }, new Item { Id = 2 }, new Item { Id = 3 } } };

                private static string Ids(IEnumerable<ItemDto> items) => string.Join(",", items.Select(i => i.Id));

                public static string MapOntoExistingDestination()
                {
                    var existing = new SettableDst { Items = { new ItemDto { Id = 99 } } };
                    var mapper = MapperConfiguration.Create(c => c.AddProfile<GeneratedOnlyProfile>()).CreateMapper();

                    var result = mapper.Map(Three(), existing);

                    return $"{ReferenceEquals(result, existing)}|{Ids(existing.Items)}";
                }

                public static string InitOnlyMember() => Ids(P.MapSrcToInitOnlyDst(Three()).Items);

                public static string RequiredMember() => Ids(P.MapSrcToRequiredDst(Three()).Items);

                public static bool EmptySourceGivesTheSharedEmptyArray()
                    => ReferenceEquals(P.MapSrcToArrayDst(new Src()).Items, Array.Empty<ItemDto>());
            }
        }
        """;

    private const string NameClashSource = """
        using System.Collections.Generic;
        using System.Linq;
        using DeltaMapper;

        namespace MyApp
        {
            public class Item { public int Id { get; set; } }
            public class ItemDto { public int Id { get; set; } }
            public class A { public List<Item> C_D { get; set; } = new(); public List<Item> D { get; set; } = new(); }
            public class B { public List<ItemDto> C_D { get; set; } = new(); }
            public class B_C { public List<ItemDto> D { get; set; } = new(); }

            [GenerateMap(typeof(Item), typeof(ItemDto))]
            [GenerateMap(typeof(A), typeof(B))]
            [GenerateMap(typeof(A), typeof(B_C))]
            public partial class P { }

            public static class Probe
            {
                public static string Ids()
                {
                    var a = new A { C_D = { new Item { Id = 1 } }, D = { new Item { Id = 2 }, new Item { Id = 3 } } };
                    return $"{string.Join(",", P.MapAToB(a).C_D.Select(i => i.Id))}|{string.Join(",", P.MapAToB_C(a).D.Select(i => i.Id))}";
                }
            }
        }
        """;

    /// <summary>Mapping onto an existing destination replaces its list with the mapped elements.</summary>
    [Fact]
    public void MapOntoAnExistingDestination_FillsItsListThroughTheCopyMethod()
    {
        var assembly = GeneratorTestHelper.CompileAndLoad(Source);

        assembly.Call<string>("MyApp.Probe", "MapOntoExistingDestination").Should().Be("True|1,2,3");
    }

    /// <summary>The factory's initializer fills an init-only or required member through the copy method.</summary>
    [Theory]
    [InlineData("InitOnlyMember")]
    [InlineData("RequiredMember")]
    public void InitOnlyAndRequiredListMembers_AreFilledThroughTheCopyMethod(string probe)
    {
        var assembly = GeneratorTestHelper.CompileAndLoad(Source);

        assembly.Call<string>("MyApp.Probe", probe).Should().Be("1,2,3");
    }

    /// <summary>An empty source gives the shared empty array, as the 1.3.2 ToArray did.</summary>
    [Fact]
    public void EmptySourceIntoAnArray_GivesTheSharedEmptyArray()
    {
        var assembly = GeneratorTestHelper.CompileAndLoad(Source);

        assembly.Call<bool>("MyApp.Probe", "EmptySourceGivesTheSharedEmptyArray").Should().BeTrue();
    }

    /// <summary>Two pairs of one source whose names join to the same text keep their own methods.</summary>
    [Fact]
    public void CopyMethodsOfPairsWhoseNamesRunTogether_DoNotClash()
    {
        var assembly = GeneratorTestHelper.CompileAndLoad(NameClashSource);

        assembly.Call<string>("MyApp.Probe", "Ids").Should().Be("1|2,3");
    }
}
