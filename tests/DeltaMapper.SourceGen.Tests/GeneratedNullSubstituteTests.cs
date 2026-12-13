using DeltaMapper.SourceGen.Tests.Helpers;
using FluentAssertions;
using Xunit;

namespace DeltaMapper.SourceGen.Tests;

/// <summary>[NullSubstitute] on a member that differs only by nullability gives the runtime's result.</summary>
public class GeneratedNullSubstituteTests
{
    private const string Source = """
        using System.Collections.Generic;
        using DeltaMapper;

        namespace MyApp
        {
            public enum Level { Unknown = -1, Low = 1, High = 2 }

            public class Flat
            {
                public int Id { get; set; }
                public int? Quantity { get; set; }
                public Level? Grade { get; set; }
                public bool? Active { get; set; }
            }

            public class FlatDto
            {
                public int Id { get; set; }
                public int Quantity { get; set; }
                public Level Grade { get; set; }
                public bool Active { get; set; }
            }

            public class Wide
            {
                public int? Quantity { get; set; }
                public Level? Grade { get; set; }
                public List<int> Tags { get; set; } = new();
            }

            public class WideDto
            {
                public int Quantity { get; set; }
                public Level Grade { get; set; }
                public List<int> Tags { get; set; } = new();
            }

            public class Blank { public Level? Grade { get; set; } }

            public class BlankDto { public Level? Grade { get; set; } }

            public class Gauge { public Level? Grade { get; set; } }

            public class GaugeDto { public Level Grade { get; set; } }

            [GenerateMap(typeof(Flat), typeof(FlatDto))]
            [GenerateMap(typeof(Wide), typeof(WideDto))]
            [GenerateMap(typeof(Blank), typeof(BlankDto))]
            [GenerateMap(typeof(Gauge), typeof(GaugeDto))]
            [NullSubstitute(typeof(Blank), typeof(BlankDto), "Grade", null)]
            [NullSubstitute(typeof(Gauge), typeof(GaugeDto), "Grade", Level.Unknown)]
            [NullSubstitute(typeof(Flat), typeof(FlatDto), "Quantity", -1)]
            [NullSubstitute(typeof(Flat), typeof(FlatDto), "Grade", Level.High)]
            [NullSubstitute(typeof(Flat), typeof(FlatDto), "Active", true)]
            [NullSubstitute(typeof(Wide), typeof(WideDto), "Quantity", -1)]
            [NullSubstitute(typeof(Wide), typeof(WideDto), "Grade", Level.High)]
            public partial class P { }

            public class RuntimeProfile : Profile
            {
                public RuntimeProfile()
                {
                    CreateMap<Flat, FlatDto>()
                        .ForMember(d => d.Quantity, o => o.NullSubstitute(-1))
                        .ForMember(d => d.Grade, o => o.NullSubstitute(Level.High))
                        .ForMember(d => d.Active, o => o.NullSubstitute(true));
                    CreateMap<Wide, WideDto>()
                        .ForMember(d => d.Quantity, o => o.NullSubstitute(-1))
                        .ForMember(d => d.Grade, o => o.NullSubstitute(Level.High));
                    CreateMap<Blank, BlankDto>().ForMember(d => d.Grade, o => o.NullSubstitute(null));
                    CreateMap<Gauge, GaugeDto>().ForMember(d => d.Grade, o => o.NullSubstitute(Level.Unknown));
                }
            }

            public static class Probe
            {
                private static IMapper Runtime => MapperConfiguration.Create(c => c.AddProfile<RuntimeProfile>()).CreateMapper();

                private static Flat FlatSource(bool filled) => filled
                    ? new Flat { Id = 4, Quantity = 7, Grade = Level.Low, Active = false }
                    : new Flat { Id = 4 };

                private static Wide WideSource(bool filled) => filled
                    ? new Wide { Quantity = 7, Grade = Level.Low }
                    : new Wide();

                public static string FlatGenerated(bool filled) => Describe(P.MapFlatToFlatDto(FlatSource(filled)));
                public static string FlatRuntime(bool filled) => Describe(Runtime.Map<Flat, FlatDto>(FlatSource(filled)));
                public static string WideGenerated(bool filled) => Describe(P.MapWideToWideDto(WideSource(filled)));
                public static string WideRuntime(bool filled) => Describe(Runtime.Map<Wide, WideDto>(WideSource(filled)));

                private static Blank BlankSource(bool filled) => filled
                    ? new Blank { Grade = Level.Low }
                    : new Blank();

                public static string BlankGenerated(bool filled) => Describe(P.MapBlankToBlankDto(BlankSource(filled)));
                public static string BlankRuntime(bool filled) => Describe(Runtime.Map<Blank, BlankDto>(BlankSource(filled)));

                private static Gauge GaugeSource(bool filled) => filled
                    ? new Gauge { Grade = Level.Low }
                    : new Gauge();

                public static string GaugeGenerated(bool filled) => $"{P.MapGaugeToGaugeDto(GaugeSource(filled)).Grade}";
                public static string GaugeRuntime(bool filled) => $"{Runtime.Map<Gauge, GaugeDto>(GaugeSource(filled)).Grade}";

                private static string Describe(BlankDto d) => $"{d.Grade}";
                private static string Describe(FlatDto d) => $"{d.Id}|{d.Quantity}|{d.Grade}|{d.Active}";
                private static string Describe(WideDto d) => $"{d.Quantity}|{d.Grade}";
            }
        }
        """;

    [Theory]
    [InlineData(false, "4|-1|High|True")]
    [InlineData(true, "4|7|Low|False")]
    public void FlatMap_BuiltByAnInitializer_GivesWhatTheRuntimeMapGives(bool filled, string expected)
    {
        var assembly = GeneratorTestHelper.CompileAndLoad(Source);

        assembly.Call<string>("MyApp.Probe", "FlatRuntime", filled).Should().Be(expected);
        assembly.Call<string>("MyApp.Probe", "FlatGenerated", filled).Should().Be(expected);
    }

    [Theory]
    [InlineData(false, "-1|High")]
    [InlineData(true, "7|Low")]
    public void MapWithACollection_BuiltByAssignments_GivesWhatTheRuntimeMapGives(bool filled, string expected)
    {
        var assembly = GeneratorTestHelper.CompileAndLoad(Source);

        assembly.Call<string>("MyApp.Probe", "WideRuntime", filled).Should().Be(expected);
        assembly.Call<string>("MyApp.Probe", "WideGenerated", filled).Should().Be(expected);
    }

    [Theory]
    [InlineData(false, "")]
    [InlineData(true, "Low")]
    public void ANullSubstituteValueOnANullableEnum_GivesWhatTheRuntimeMapGives(bool filled, string expected)
    {
        var assembly = GeneratorTestHelper.CompileAndLoad(Source);

        assembly.Call<string>("MyApp.Probe", "BlankRuntime", filled).Should().Be(expected);
        assembly.Call<string>("MyApp.Probe", "BlankGenerated", filled).Should().Be(expected);
    }

    [Theory]
    [InlineData(false, "Unknown")]
    [InlineData(true, "Low")]
    public void ANegativeEnumSubstitute_GivesWhatTheRuntimeMapGives(bool filled, string expected)
    {
        var assembly = GeneratorTestHelper.CompileAndLoad(Source);

        assembly.Call<string>("MyApp.Probe", "GaugeRuntime", filled).Should().Be(expected);
        assembly.Call<string>("MyApp.Probe", "GaugeGenerated", filled).Should().Be(expected);
    }

    [Fact]
    public void TheSubstitute_RaisesNoDM001()
    {
        GeneratorTestHelper.Dm001Messages(Source).Should().BeEmpty();
    }

    [Fact]
    public void Precondition_FlatUsesAnInitializerAndWideUsesAssignments()
    {
        var result = GeneratorTestHelper.RunGenerator(Source);
        string FactoryText(string pair) => result.GeneratedTrees
            .Single(t => t.FilePath.Contains(pair) && t.FilePath.Contains("Factory")).GetText().ToString();

        FactoryText("MyApp.Flat-MyApp.FlatDto").Should().Contain("=> new()");
        FactoryText("MyApp.Wide-MyApp.WideDto").Should().Contain("var dst = new");
    }
}
