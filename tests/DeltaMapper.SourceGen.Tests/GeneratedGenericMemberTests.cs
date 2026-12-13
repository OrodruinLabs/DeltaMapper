using DeltaMapper.SourceGen.Tests.Helpers;
using FluentAssertions;
using Xunit;

namespace DeltaMapper.SourceGen.Tests;

/// <summary>A member whose type has one type argument is a collection only when it enumerates that argument.</summary>
public class GeneratedGenericMemberTests
{
    private const string SameTypeSource = """
        using System;
        using System.Collections.Generic;
        using System.Collections.Immutable;
        using System.Linq;
        using DeltaMapper;

        namespace MyApp
        {
            public class Box<T> { public T Value { get; set; } = default!; }

            public class Src
            {
                public Lazy<string> Lazy { get; set; } = new(() => "lazy");
                public ImmutableArray<int> Frozen { get; set; } = ImmutableArray.Create(1, 2);
                public Box<int> Boxed { get; set; } = new() { Value = 3 };
                public List<int> Items { get; set; } = new() { 4, 5 };
                public IReadOnlyList<int> ReadOnlyItems { get; set; } = new List<int> { 6 };
            }

            public class Dst
            {
                public Lazy<string> Lazy { get; set; } = new(() => "");
                public ImmutableArray<int> Frozen { get; set; }
                public Box<int> Boxed { get; set; } = new();
                public List<int> Items { get; set; } = new();
                public IReadOnlyList<int> ReadOnlyItems { get; set; } = new List<int>();
            }

            [GenerateMap(typeof(Src), typeof(Dst))]
            public partial class P { }

            public class RuntimeProfile : Profile
            {
                public RuntimeProfile() { CreateMap<Src, Dst>(); }
            }

            public static class Probe
            {
                public static string Generated() => Describe(P.MapSrcToDst(new Src()));

                public static string Runtime()
                    => Describe(MapperConfiguration.Create(c => c.AddProfile<RuntimeProfile>()).CreateMapper().Map<Src, Dst>(new Src()));

                private static string Describe(Dst d)
                    => $"{d.Lazy.Value}|{string.Join(",", d.Frozen)}|{d.Boxed.Value}|{string.Join(",", d.Items)}|{string.Join(",", d.ReadOnlyItems)}";
            }
        }
        """;

    private const string EnumerableSourceIntoCollection = """
        using System.Collections.Generic;
        using System.Collections.Immutable;
        using System.Linq;
        using DeltaMapper;

        namespace MyApp
        {
            public class Src
            {
                public ImmutableArray<int> Frozen { get; set; } = ImmutableArray.Create(1, 2);
                public ImmutableArray<int> FrozenToArray { get; set; } = ImmutableArray.Create(3);
                public HashSet<int> Set { get; set; } = new() { 4 };
                public ImmutableArray<Item> Items { get; set; } = ImmutableArray.Create(new Item { Id = 5 }, new Item { Id = 6 });
            }

            public class Dst
            {
                public List<int> Frozen { get; set; } = new();
                public int[] FrozenToArray { get; set; } = [];
                public List<int> Set { get; set; } = new();
                public List<ItemDto> Items { get; set; } = new();
            }

            public class Item { public int Id { get; set; } }

            public class ItemDto { public int Id { get; set; } }

            [GenerateMap(typeof(Src), typeof(Dst))]
            [GenerateMap(typeof(Item), typeof(ItemDto))]
            public partial class P { }

            public class RuntimeProfile : Profile
            {
                public RuntimeProfile()
                {
                    CreateMap<Src, Dst>();
                    CreateMap<Item, ItemDto>();
                }
            }

            public static class Probe
            {
                public static string Generated() => Describe(P.MapSrcToDst(new Src()));

                public static string Runtime()
                    => Describe(MapperConfiguration.Create(c => c.AddProfile<RuntimeProfile>()).CreateMapper().Map<Src, Dst>(new Src()));

                private static string Describe(Dst d)
                    => $"{string.Join(",", d.Frozen)}|{string.Join(",", d.FrozenToArray)}|{string.Join(",", d.Set)}|{string.Join(",", d.Items.Select(i => i.Id))}";
            }
        }
        """;

    private const string NonEnumerableSourceIntoCollection = """
        using System;
        using System.Collections;
        using System.Collections.Generic;
        using DeltaMapper;

        namespace MyApp
        {
            public class Box<T> { public T Value { get; set; } = default!; }

            public class Covariant<T> : IEnumerable<string>
            {
                public IEnumerator<string> GetEnumerator() { yield return "text"; }

                IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
            }

            public class Src
            {
                public int Id { get; set; }
                public Lazy<int> Lazy { get; set; } = new(() => 1);
                public Box<int> Boxed { get; set; } = new();
                public Covariant<int> Enumerates { get; set; } = new();
            }

            public class Dst
            {
                public int Id { get; set; }
                public List<int> Lazy { get; set; } = new();
                public int[] Boxed { get; set; } = [];
                public List<int> Enumerates { get; set; } = new();
            }

            [GenerateMap(typeof(Src), typeof(Dst))]
            public partial class P { }

            public class RuntimeProfile : Profile
            {
                public RuntimeProfile() { CreateMap<Src, Dst>(); }
            }

            public static class Probe
            {
                public static string RuntimeOutcome()
                {
                    try
                    {
                        MapperConfiguration.Create(c => c.AddProfile<RuntimeProfile>()).CreateMapper().Map<Src, Dst>(new Src());
                        return "mapped";
                    }
                    catch (Exception e)
                    {
                        return e.Message;
                    }
                }
            }
        }
        """;

    [Fact]
    public void SameTypeGenericMembers_AreCopiedAsMapCopiesThem()
    {
        var assembly = GeneratorTestHelper.CompileAndLoad(SameTypeSource);

        var runtime = assembly.Call<string>("MyApp.Probe", "Runtime");
        runtime.Should().Be("lazy|1,2|3|4,5|6");
        assembly.Call<string>("MyApp.Probe", "Generated").Should().Be(runtime);
    }

    [Fact]
    public void EnumerableGenericSourceIntoACollection_IsCopiedAsMapCopiesIt()
    {
        var assembly = GeneratorTestHelper.CompileAndLoad(EnumerableSourceIntoCollection);

        var runtime = assembly.Call<string>("MyApp.Probe", "Runtime");
        runtime.Should().Be("1,2|3|4|5,6");
        assembly.Call<string>("MyApp.Probe", "Generated").Should().Be(runtime);
    }

    [Fact]
    public void NonEnumerableGenericSourceIntoACollection_IsSkippedAndReportedAsUnmapped()
    {
        var (_, output) = GeneratorTestHelper.RunGeneratorWithCompilation(NonEnumerableSourceIntoCollection);

        output.GetDiagnostics().Where(d => d.Severity == Microsoft.CodeAnalysis.DiagnosticSeverity.Error).Should().BeEmpty();
        GeneratorTestHelper.Dm001Messages(NonEnumerableSourceIntoCollection)
            .Should().Contain(m => m.Contains("Lazy")).And.Contain(m => m.Contains("Boxed"))
            .And.Contain(m => m.Contains("Enumerates"));
        GeneratorTestHelper.CompileAndLoad(NonEnumerableSourceIntoCollection)
            .Call<string>("MyApp.Probe", "RuntimeOutcome").Should().StartWith("No mapping registered");
    }
}
