using DeltaMapper.SourceGen.Tests.Helpers;
using FluentAssertions;
using Xunit;

namespace DeltaMapper.SourceGen.Tests;

/// <summary>A null [NullSubstitute] value gives a string or numeric member what the runtime map gives.</summary>
public class NullSubstituteNullParityTests
{
    private const string Source = """
        #nullable enable
        using DeltaMapper;

        namespace MyApp
        {
            public class Named { public string? Name { get; set; } }
            public class NamedDto { public string? Name { get; set; } }

            public class Counted { public int? Count { get; set; } }
            public class CountedDto { public int? Count { get; set; } }

            public class Tallied { public int? Count { get; set; } }
            public class TalliedDto { public int Count { get; set; } }

            [GenerateMap(typeof(Named), typeof(NamedDto))]
            [GenerateMap(typeof(Counted), typeof(CountedDto))]
            [GenerateMap(typeof(Tallied), typeof(TalliedDto))]
            [NullSubstitute(typeof(Named), typeof(NamedDto), "Name", null)]
            [NullSubstitute(typeof(Counted), typeof(CountedDto), "Count", null)]
            [NullSubstitute(typeof(Tallied), typeof(TalliedDto), "Count", null)]
            public partial class P { }

            public class RuntimeProfile : Profile
            {
                public RuntimeProfile()
                {
                    CreateMap<Named, NamedDto>().ForMember(d => d.Name, o => o.NullSubstitute(null));
                    CreateMap<Counted, CountedDto>().ForMember(d => d.Count, o => o.NullSubstitute(null));
                    CreateMap<Tallied, TalliedDto>().ForMember(d => d.Count, o => o.NullSubstitute(null));
                }
            }

            public static class Probe
            {
                private static IMapper Runtime => MapperConfiguration.Create(c => c.AddProfile<RuntimeProfile>()).CreateMapper();

                public static string NamedGenerated(bool filled) => $"{P.MapNamedToNamedDto(new Named { Name = filled ? "Ana" : null }).Name ?? "<null>"}";
                public static string NamedRuntime(bool filled) => $"{Runtime.Map<Named, NamedDto>(new Named { Name = filled ? "Ana" : null }).Name ?? "<null>"}";
                public static string CountedGenerated(bool filled) => $"{P.MapCountedToCountedDto(new Counted { Count = filled ? 7 : null }).Count?.ToString() ?? "<null>"}";
                public static string CountedRuntime(bool filled) => $"{Runtime.Map<Counted, CountedDto>(new Counted { Count = filled ? 7 : null }).Count?.ToString() ?? "<null>"}";
                public static string TalliedGenerated(bool filled) => $"{P.MapTalliedToTalliedDto(new Tallied { Count = filled ? 7 : null }).Count}";
                public static string TalliedRuntime(bool filled) => $"{Runtime.Map<Tallied, TalliedDto>(new Tallied { Count = filled ? 7 : null }).Count}";
            }
        }
        """;

    [Theory]
    [InlineData("Named", false, "<null>")]
    [InlineData("Named", true, "Ana")]
    [InlineData("Counted", false, "<null>")]
    [InlineData("Counted", true, "7")]
    [InlineData("Tallied", false, "0")]
    [InlineData("Tallied", true, "7")]
    public void ANullSubstituteValue_GivesAStringOrNumericMemberWhatTheRuntimeMapGives(string pair, bool filled, string expected)
    {
        var assembly = GeneratorTestHelper.CompileAndLoad(Source);

        assembly.Call<string>("MyApp.Probe", pair + "Runtime", filled).Should().Be(expected);
        assembly.Call<string>("MyApp.Probe", pair + "Generated", filled).Should().Be(expected);
    }

    private const string EnumSource = """
        #nullable enable
        using DeltaMapper;

        namespace MyApp
        {
            public enum Grade { None, High }
            public class Rated { public Grade? Level { get; set; } }
            public class RatedDto { public Grade Level { get; set; } }

            [GenerateMap(typeof(Rated), typeof(RatedDto))]
            [NullSubstitute(typeof(Rated), typeof(RatedDto), "Level", null)]
            public partial class P { }

            public class RuntimeProfile : Profile
            {
                public RuntimeProfile()
                {
                    CreateMap<Rated, RatedDto>().ForMember(d => d.Level, o => o.NullSubstitute(null));
                }
            }

            public static class Probe
            {
                public static string Generated() => P.MapRatedToRatedDto(new Rated { Level = Grade.High }).Level.ToString();
                public static string Runtime() => MapperConfiguration.Create(c => c.AddProfile<RuntimeProfile>()).CreateMapper()
                    .Map<Rated, RatedDto>(new Rated { Level = Grade.High }).Level.ToString();
            }
        }
        """;

    [Fact]
    public void ANullSubstituteValueOnANullableEnumIntoAnEnum_IsSkippedByTheGeneratorButCopiedByTheRuntimeMap()
    {
        GeneratorTestHelper.Dm001Messages(EnumSource).Should().ContainSingle(m => m.Contains("'Level'"));

        var assembly = GeneratorTestHelper.CompileAndLoad(EnumSource);

        assembly.Call<string>("MyApp.Probe", "Runtime").Should().Be("High");
        assembly.Call<string>("MyApp.Probe", "Generated").Should().Be("None");
    }
}
