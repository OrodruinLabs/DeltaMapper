using DeltaMapper.SourceGen.Tests.Helpers;
using FluentAssertions;
using Xunit;

namespace DeltaMapper.SourceGen.Tests;

/// <summary>[SkipNullSourceMembers] and the members only an object initializer sets: init-only and required.</summary>
public class GeneratedSkipNullSourceMembersInitTests
{
    private const string Source = """
        #nullable enable
        using DeltaMapper;

        namespace MyApp
        {
            public enum Level { Low, High }
            public enum Tier { Low, High }
            public class Customer { public string Name { get; set; } = ""; }

            public class Src
            {
                public int Id { get; set; }
                public string? Label { get; set; }
                public string? Req { get; set; }
                public int? Age { get; set; }
                public string? _seed { get; set; }
                public Level? Rank { get; set; }
                public Customer? Customer { get; set; }
            }

            public class MixedDst
            {
                public static int Created;
                public MixedDst() { Created++; }
                public int Id { get; set; }
                public string? Label { get; init; } = "seed";
                public int Age { get; init; } = 30;
                public string? CustomerName { get; init; } = "seed";
            }

            public class RequiredBesideDst
            {
                public int Id { get; set; }
                public required string? Req { get; set; }
                public string? Label { get; init; } = "seed";
            }

            public class RequiredSettableDst { public int Id { get; set; } public required string? Req { get; set; } = "seed"; }
            public class RequiredInitDst { public int Id { get; set; } public required string? Req { get; init; } }

            public class SetsRequiredDst
            {
                [System.Diagnostics.CodeAnalysis.SetsRequiredMembers]
                public SetsRequiredDst() { Req = "ctor"; }
                public int Id { get; set; }
                public required string? Req { get; set; }
                public string? Label { get; init; } = "seed";
            }

            public struct RequiredStructDst
            {
                public RequiredStructDst() { Label = "seed"; }
                public int Id { get; set; }
                public required string? Req { get; set; }
                public string? Label { get; init; }
            }

            public class SeedNamedDst { public int Id { get; set; } public string? _seed { get; init; } = "seed"; }

            public struct StructDst
            {
                public StructDst() { Label = "seed"; }
                public int Id { get; set; }
                public string? Label { get; init; }
            }

            public class SetOnlyDst
            {
                private string? _label = "seed";
                public int Id { get; set; }
                public string? Label { init => _label = value; }
                public string? Read() => _label;
            }

            public class SetOnlyEnumDst
            {
                private Tier _rank = Tier.High;
                public int Id { get; set; }
                public Tier Rank { init => _rank = value; }
                public Tier Read() => _rank;
            }

            [GenerateMap(typeof(Src), typeof(MixedDst))]
            [GenerateMap(typeof(Src), typeof(RequiredBesideDst))]
            [GenerateMap(typeof(Src), typeof(RequiredSettableDst))]
            [GenerateMap(typeof(Src), typeof(RequiredInitDst))]
            [GenerateMap(typeof(Src), typeof(SetsRequiredDst))]
            [GenerateMap(typeof(Src), typeof(RequiredStructDst))]
            [GenerateMap(typeof(Src), typeof(SeedNamedDst))]
            [GenerateMap(typeof(Src), typeof(StructDst))]
            [GenerateMap(typeof(Src), typeof(SetOnlyDst))]
            [GenerateMap(typeof(Src), typeof(SetOnlyEnumDst))]
            [SkipNullSourceMembers(typeof(Src), typeof(MixedDst))]
            [SkipNullSourceMembers(typeof(Src), typeof(RequiredBesideDst))]
            [SkipNullSourceMembers(typeof(Src), typeof(RequiredSettableDst))]
            [SkipNullSourceMembers(typeof(Src), typeof(RequiredInitDst))]
            [SkipNullSourceMembers(typeof(Src), typeof(SetsRequiredDst))]
            [SkipNullSourceMembers(typeof(Src), typeof(RequiredStructDst))]
            [SkipNullSourceMembers(typeof(Src), typeof(SeedNamedDst))]
            [SkipNullSourceMembers(typeof(Src), typeof(StructDst))]
            [SkipNullSourceMembers(typeof(Src), typeof(SetOnlyDst))]
            [SkipNullSourceMembers(typeof(Src), typeof(SetOnlyEnumDst))]
            public partial class P { }

            public static class Probe
            {
                private static Src Of(bool filled) => filled
                    ? new Src { Id = 2, Label = "set", Req = "req", Age = 18, Customer = new Customer { Name = "Ann" } }
                    : new Src { Id = 2 };

                public static string Mixed(bool filled)
                {
                    var d = P.MapSrcToMixedDst(Of(filled));
                    return $"{d.Id}|{d.Label}|{d.Age}|{d.CustomerName}";
                }

                public static string MixedOntoExisting()
                {
                    var existing = new MixedDst { Id = 1, Label = "old" };
                    var result = MapperConfiguration.Create(c => c.UseGeneratedMaps()).CreateMapper().Map(Of(false), existing);
                    return $"{ReferenceEquals(result, existing)}|{existing.Id}|{existing.Label}";
                }

                public static string ConstructionsFor(bool filled)
                {
                    MixedDst.Created = 0;
                    P.MapSrcToMixedDst(Of(filled));
                    return MixedDst.Created.ToString();
                }

                public static string RequiredBeside(bool filled)
                {
                    var d = P.MapSrcToRequiredBesideDst(Of(filled));
                    return $"{d.Id}|{d.Req ?? "null"}|{d.Label}";
                }

                public static string RequiredSettable() => P.MapSrcToRequiredSettableDst(Of(false)).Req ?? "null";

                public static string RequiredInit() => P.MapSrcToRequiredInitDst(Of(false)).Req ?? "null";

                public static string SetsRequired(bool filled)
                {
                    var d = P.MapSrcToSetsRequiredDst(Of(filled));
                    return $"{d.Id}|{d.Req}|{d.Label}";
                }

                public static string RequiredStruct(bool filled)
                {
                    var d = P.MapSrcToRequiredStructDst(Of(filled));
                    return $"{d.Id}|{d.Req ?? "null"}|{d.Label}";
                }

                public static string SeedNamed(bool filled)
                {
                    var d = P.MapSrcToSeedNamedDst(filled ? new Src { Id = 2, _seed = "set" } : new Src { Id = 2 });
                    return $"{d.Id}|{d._seed}";
                }

                public static string Struct(bool filled)
                {
                    var d = P.MapSrcToStructDst(Of(filled));
                    return $"{d.Id}|{d.Label}";
                }

                public static string SetOnly() => P.MapSrcToSetOnlyDst(Of(false)).Read() ?? "null";

                public static string SetOnlyEnum(bool filled)
                    => P.MapSrcToSetOnlyEnumDst(new Src { Id = 2, Rank = filled ? Level.High : null }).Read().ToString();
            }
        }
        """;

    [Theory]
    [InlineData(true, "2|set|18|Ann")]
    [InlineData(false, "2|seed|30|seed")]
    public void AnInitOnlyMember_KeepsItsInitializerValue_ForANullSource_InANewObject(bool filled, string expected)
    {
        var assembly = GeneratorTestHelper.CompileAndLoad(Source);

        assembly.Call<string>("MyApp.Probe", "Mixed", filled).Should().Be(expected);
    }

    [Theory]
    [InlineData(true, "1")]
    [InlineData(false, "2")]
    public void TheSeedObject_IsBuiltOnlyWhenASourceIsNull_AndOnlyOnce(bool filled, string constructions)
    {
        var assembly = GeneratorTestHelper.CompileAndLoad(Source);

        assembly.Call<string>("MyApp.Probe", "ConstructionsFor", filled).Should().Be(constructions);
    }

    [Fact]
    public void AnInitOnlyMember_StaysAsItIs_OnAnExistingObject()
    {
        var assembly = GeneratorTestHelper.CompileAndLoad(Source);

        assembly.Call<string>("MyApp.Probe", "MixedOntoExisting").Should().Be("True|2|old");
    }

    [Theory]
    [InlineData(true, "2|req|set")]
    [InlineData(false, "2|null|seed")]
    public void AnInitOnlyMemberBesideARequiredOne_KeepsItsInitializerValue(bool filled, string expected)
    {
        var assembly = GeneratorTestHelper.CompileAndLoad(Source);

        assembly.Call<string>("MyApp.Probe", "RequiredBeside", filled).Should().Be(expected);
    }

    [Theory]
    [InlineData("RequiredSettable")]
    [InlineData("RequiredInit")]
    public void ARequiredMember_TakesTheNull_InANewObject(string probe)
    {
        var assembly = GeneratorTestHelper.CompileAndLoad(Source);

        assembly.Call<string>("MyApp.Probe", probe).Should().Be("null");
    }

    [Theory]
    [InlineData(true, "2|set")]
    [InlineData(false, "2|seed")]
    public void AnInitOnlyMemberOfAStruct_KeepsItsInitializerValue(bool filled, string expected)
    {
        var assembly = GeneratorTestHelper.CompileAndLoad(Source);

        assembly.Call<string>("MyApp.Probe", "Struct", filled).Should().Be(expected);
    }

    [Theory]
    [InlineData(true, "2|req|set")]
    [InlineData(false, "2|ctor|seed")]
    public void AConstructorThatSetsTheRequiredMembers_LeavesThemAndTheInitOnlyMembersTheirValues_ForANullSource(bool filled, string expected)
    {
        var assembly = GeneratorTestHelper.CompileAndLoad(Source);

        assembly.Call<string>("MyApp.Probe", "SetsRequired", filled).Should().Be(expected);
    }

    [Theory]
    [InlineData(true, "2|req|set")]
    [InlineData(false, "2|null|seed")]
    public void AnInitOnlyMemberOfAStructWithARequiredMember_KeepsItsInitializerValue(bool filled, string expected)
    {
        var assembly = GeneratorTestHelper.CompileAndLoad(Source);

        assembly.Call<string>("MyApp.Probe", "RequiredStruct", filled).Should().Be(expected);
    }

    [Theory]
    [InlineData(true, "2|set")]
    [InlineData(false, "2|seed")]
    public void ADestinationMemberNamedLikeTheSeed_StillKeepsItsInitializerValue(bool filled, string expected)
    {
        var assembly = GeneratorTestHelper.CompileAndLoad(Source);

        assembly.Call<string>("MyApp.Probe", "SeedNamed", filled).Should().Be(expected);
    }

    [Fact]
    public void AnInitOnlyMemberWithNoReadableGetter_TakesTheNull()
    {
        var assembly = GeneratorTestHelper.CompileAndLoad(Source);

        assembly.Call<string>("MyApp.Probe", "SetOnly").Should().Be("null");
    }

    [Theory]
    [InlineData(true, "High")]
    [InlineData(false, "Low")]
    public void AnInitOnlyEnumMemberWithNoReadableGetter_TakesTheDefault_ForANullSource(bool filled, string expected)
    {
        var assembly = GeneratorTestHelper.CompileAndLoad(Source);

        assembly.Call<string>("MyApp.Probe", "SetOnlyEnum", filled).Should().Be(expected);
    }
}
