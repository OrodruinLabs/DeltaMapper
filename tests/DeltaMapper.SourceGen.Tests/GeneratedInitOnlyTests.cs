using DeltaMapper.SourceGen.Tests.Helpers;
using FluentAssertions;
using Xunit;

namespace DeltaMapper.SourceGen.Tests;

/// <summary>Init-only members of a destination with a parameterless constructor are filled as Map fills them.</summary>
public class GeneratedInitOnlyTests
{
    private const string Source = """
        using System.Collections.Generic;
        using System.Linq;
        using DeltaMapper;

        namespace MyApp
        {
            public class Address { public string City { get; set; } = ""; }
            public class AddressDto { public string City { get; init; } = ""; }
            public struct Pt { public int X { get; set; } }
            public struct PtDto { public PtDto() { X = 0; } public int X { get; init; } }

            public class Src
            {
                public int Id { get; set; }
                public int? Count { get; set; }
                public string Name { get; set; } = "";
                public Address? Home { get; set; }
                public Address? Work { get; set; }
                public Address? Kept { get; set; }
                public List<Address> Others { get; set; } = new();
                public List<int> Tags { get; set; } = new();
                public Pt Spot { get; set; }
                public int Hidden { get; set; }
            }

            public class Dst
            {
                public int Id { get; init; }
                public int Count { get; init; }
                public string Name { get; set; } = "";
                public AddressDto? Home { get; init; }
                public AddressDto? Work { get; set; }
                public AddressDto Kept { get; init; } = new() { City = "kept" };
                public List<AddressDto> Others { get; set; } = new();
                public List<int> Tags { get; init; } = new();
                public PtDto Spot { get; init; }
                public int Hidden { get; private init; }
            }

            [GenerateMap(typeof(Address), typeof(AddressDto))]
            [GenerateMap(typeof(Pt), typeof(PtDto))]
            [GenerateMap(typeof(Src), typeof(Dst))]
            public partial class P { }

            public class RuntimeProfile : Profile
            {
                public RuntimeProfile()
                {
                    CreateMap<Address, AddressDto>();
                    CreateMap<Pt, PtDto>();
                    CreateMap<Src, Dst>();
                }
            }

            public static class Probe
            {
                private static Src Source(bool filled) => filled
                    ? new Src { Id = 4, Count = 5, Name = "n", Home = new Address { City = "Oslo" }, Work = new Address { City = "Rome" },
                        Others = { new Address { City = "Lima" }, null! }, Tags = { 1, 2 }, Spot = new Pt { X = 9 } }
                    : new Src { Id = 4 };

                public static string Generated(bool filled) => Describe(P.MapSrcToDst(Source(filled)));

                public static string Runtime(bool filled) => Describe(
                    MapperConfiguration.Create(c => c.AddProfile<RuntimeProfile>()).CreateMapper().Map<Src, Dst>(Source(filled)));

                public static int GeneratedSpot() => P.MapSrcToDst(Source(true)).Spot.X;

                public static int GeneratedStruct() => P.MapPtToPtDto(new Pt { X = 7 }).X;

                public static int RuntimeStruct()
                    => MapperConfiguration.Create(c => c.AddProfile<RuntimeProfile>()).CreateMapper().Map<Pt, PtDto>(new Pt { X = 7 }).X;

                private static string Describe(Dst d)
                    => $"{d.Id}|{d.Count}|{d.Name}|{d.Home?.City}|{d.Work?.City}|{d.Kept?.City}|{string.Join(",", d.Others.Select(o => o?.City ?? "null"))}|{string.Join(",", d.Tags)}";
            }
        }
        """;

    [Theory]
    [InlineData(false, "4|0||||||")]
    [InlineData(true, "4|5|n|Oslo|Rome||Lima,null|1,2")]
    public void InitOnlyMembers_GetWhatTheRuntimeMapGives(bool filled, string expected)
    {
        var assembly = GeneratorTestHelper.CompileAndLoad(Source);

        assembly.Call<string>("MyApp.Probe", "Runtime", filled).Should().Be(expected);
        assembly.Call<string>("MyApp.Probe", "Generated", filled).Should().Be(expected);
    }

    [Fact]
    public void InitOnlyMemberOfAStructDestination_IsFilled()
    {
        var assembly = GeneratorTestHelper.CompileAndLoad(Source);

        assembly.Call<int>("MyApp.Probe", "RuntimeStruct").Should().Be(7);
        assembly.Call<int>("MyApp.Probe", "GeneratedStruct").Should().Be(7);
    }

    [Fact]
    public void InitOnlyStructMember_IsBuiltByItsFactory()
    {
        var assembly = GeneratorTestHelper.CompileAndLoad(Source);

        assembly.Call<int>("MyApp.Probe", "GeneratedSpot").Should().Be(9);
    }

    [Fact]
    public void FactoryThatSetsOnlyInitOnlyMembers_DoesNotSayNoPropertyMatched()
    {
        const string source = """
            using DeltaMapper;

            namespace MyApp
            {
                public class Address { public string City { get; set; } = ""; }
                public class AddressDto { public string City { get; init; } = ""; }
                public class Src { public int Id { get; set; } public Address? Home { get; set; } }
                public class Dst { public int Id { get; init; } public AddressDto? Home { get; init; } }

                [GenerateMap(typeof(Address), typeof(AddressDto))]
                [GenerateMap(typeof(Src), typeof(Dst))]
                public partial class P { }
            }
            """;

        var factory = GeneratorTestHelper.RunGenerator(source).GeneratedTrees
            .Single(t => t.FilePath.Contains("MyApp.Src-MyApp.Dst") && t.FilePath.Contains("Factory"))
            .GetText().ToString();

        factory.Should().NotContain("no matched properties");
    }

    [Fact]
    public void OnlyTheInitOnlyMemberGeneratedCodeCannotReach_RaisesDM001()
    {
        GeneratorTestHelper.Dm001Messages(Source).Should().ContainSingle().Which.Should().Contain("Hidden");
    }

    [Fact]
    public void InitOnlyMemberOfATypeWithoutAParameterlessConstructor_RaisesDM001()
    {
        const string source = """
            using DeltaMapper;

            namespace MyApp
            {
                public class Src { public int Id { get; set; } public string Name { get; set; } = ""; }

                public class Dst
                {
                    public Dst(int id) { Id = id; }
                    public int Id { get; set; }
                    public string Name { get; init; } = "";
                }

                [GenerateMap(typeof(Src), typeof(Dst))]
                public partial class P { }
            }
            """;

        GeneratorTestHelper.Dm001Messages(source).Should().ContainSingle().Which.Should().Contain("Name");
    }
}
