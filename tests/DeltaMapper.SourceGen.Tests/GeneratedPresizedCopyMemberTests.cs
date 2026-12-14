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
            public class ArraySrc { public Item[] Items { get; set; } = Array.Empty<Item>(); }

            [GenerateMap(typeof(Item), typeof(ItemDto))]
            [GenerateMap(typeof(Src), typeof(SettableDst))]
            [GenerateMap(typeof(Src), typeof(InitOnlyDst))]
            [GenerateMap(typeof(Src), typeof(RequiredDst))]
            [GenerateMap(typeof(Src), typeof(ArrayDst))]
            [GenerateMap(typeof(ArraySrc), typeof(ArrayDst))]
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

                public static bool EmptyArraySourceGivesTheSharedEmptyArray()
                    => ReferenceEquals(P.MapArraySrcToArrayDst(new ArraySrc()).Items, Array.Empty<ItemDto>());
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

    private const string UnderscoreMemberSource = """
        using System.Collections.Generic;
        using System.Linq;
        using DeltaMapper;

        namespace MyApp
        {
            public class Item { public int Id { get; set; } }
            public class ItemDto { public int Id { get; set; } }
            public class S
            {
                public List<Item> A { get; set; } = new();
                public List<Item> A_Of_S_To_K { get; set; } = new();
                public List<Item> _O { get; set; } = new();
                public List<Item> Items_ { get; set; } = new();
            }
            public class K_Of_S_To_D { public List<ItemDto> A { get; set; } = new(); public List<ItemDto> _O { get; set; } = new(); }
            public class D { public List<ItemDto> A_Of_S_To_K { get; set; } = new(); public List<ItemDto> Items_ { get; set; } = new(); }

            [GenerateMap(typeof(Item), typeof(ItemDto))]
            [GenerateMap(typeof(S), typeof(K_Of_S_To_D))]
            [GenerateMap(typeof(S), typeof(D))]
            public partial class P { }

            public static class Probe
            {
                private static string Ids(IEnumerable<ItemDto> items) => string.Join(",", items.Select(i => i.Id));

                public static string Members()
                {
                    var source = new S
                    {
                        A = { new Item { Id = 1 } },
                        A_Of_S_To_K = { new Item { Id = 2 } },
                        _O = { new Item { Id = 3 } },
                        Items_ = { new Item { Id = 4 } },
                    };
                    var first = P.MapSToK_Of_S_To_D(source);
                    var second = P.MapSToD(source);
                    return $"{Ids(first.A)}|{Ids(first._O)}|{Ids(second.A_Of_S_To_K)}|{Ids(second.Items_)}";
                }
            }
        }
        """;

    private const string ShrinkingSource = """
        using System;
        using System.Collections.Generic;
        using System.Linq;
        using DeltaMapper;

        namespace MyApp
        {
            public class Item { public int Id { get; set; } }

            public class ItemDto
            {
                public static Action? OnIdSet;

                private int _id;

                public int Id { get => _id; set { _id = value; OnIdSet?.Invoke(); } }
            }

            public class Src { public List<Item> Items { get; set; } = new(); }
            public class ListDst { public List<ItemDto> Items { get; set; } = new(); }
            public class ArrayDst { public ItemDto[] Items { get; set; } = Array.Empty<ItemDto>(); }

            [GenerateMap(typeof(Item), typeof(ItemDto))]
            [GenerateMap(typeof(Src), typeof(ListDst))]
            [GenerateMap(typeof(Src), typeof(ArrayDst))]
            public partial class P { }

            public static class Probe
            {
                private static Src Ten() => new() { Items = Enumerable.Range(0, 10).Select(n => new Item { Id = n }).ToList() };

                private static void ShrinkOnEachElement(Src source)
                    => ItemDto.OnIdSet = () => source.Items.RemoveAt(source.Items.Count - 1);

                private static string Ids(IEnumerable<ItemDto> items) => string.Join(",", items.Select(item => item is null ? "-" : item.Id.ToString()));

                public static string ListWhenSourceShrinksMidCopy()
                {
                    var source = Ten();
                    ShrinkOnEachElement(source);
                    try { return Ids(P.MapSrcToListDst(source).Items); }
                    finally { ItemDto.OnIdSet = null; }
                }

                public static string ArrayWhenSourceShrinksMidCopy()
                {
                    var source = Ten();
                    ShrinkOnEachElement(source);
                    try { return Ids(P.MapSrcToArrayDst(source).Items); }
                    finally { ItemDto.OnIdSet = null; }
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

    /// <summary>Characterization pin: an empty source gives the shared empty array, as 1.3.2 did.</summary>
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

    /// <summary>Characterization pin: an empty array source gives the shared empty array, as 1.3.2 did.</summary>
    [Fact]
    public void EmptyArraySourceIntoAnArray_GivesTheSharedEmptyArray()
    {
        var assembly = GeneratorTestHelper.CompileAndLoad(Source);

        assembly.Call<bool>("MyApp.Probe", "EmptyArraySourceGivesTheSharedEmptyArray").Should().BeTrue();
    }

    /// <summary>Pins today's copy of a source shrunk mid-copy: a span snapshot, cleared slots read null.</summary>
    [Theory]
    [InlineData("ListWhenSourceShrinksMidCopy")]
    [InlineData("ArrayWhenSourceShrinksMidCopy")]
    public void ListShrunkMidCopy_KeepsItsLengthWithTheRemovedTailNull(string probe)
    {
        var assembly = GeneratorTestHelper.CompileAndLoad(ShrinkingSource);

        assembly.Call<string>("MyApp.Probe", probe).Should().Be("0,1,2,3,4,-,-,-,-,-");
    }

    /// <summary>Members that echo a pair name or lead with <c>_O</c> keep their own copy methods.</summary>
    [Fact]
    public void MembersWithUnderscores_KeepTheirOwnCopyMethods()
    {
        var assembly = GeneratorTestHelper.CompileAndLoad(UnderscoreMemberSource);

        assembly.Call<string>("MyApp.Probe", "Members").Should().Be("1|3|2|4");
    }

    /// <summary>The copy method names its locals with a leading underscore, so none reads as a user's name.</summary>
    [Fact]
    public void CopyMethod_NamesTheElementLocalWithALeadingUnderscore()
    {
        var generated = GeneratorTestHelper.RunGenerator(Source).Results.Single().GeneratedSources;

        var copyMethod = generated.Select(file => file.SourceText.ToString()).First(text => text.Contains("Copy_Items_Of_"));

        copyMethod.Should().Contain("foreach (var _element in ").And.NotContain("foreach (var x in ");
    }
}
