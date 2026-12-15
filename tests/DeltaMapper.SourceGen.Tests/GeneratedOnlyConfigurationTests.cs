using DeltaMapper.SourceGen.Tests.Helpers;
using FluentAssertions;
using Xunit;

namespace DeltaMapper.SourceGen.Tests;

/// <summary>A configuration with no profile builds when generated code registers the maps.</summary>
public class GeneratedOnlyConfigurationTests
{
    private const string Source = """
        using DeltaMapper;

        namespace MyApp
        {
            public class Parcel { public int Id { get; set; } public string Label { get; set; } = ""; }
            public class ParcelDto { public int Id { get; init; } public string Label { get; init; } = ""; }

            [GenerateMap(typeof(Parcel), typeof(ParcelDto))]
            public partial class P { }

            public static class Probe
            {
                public static string MapThroughEmptyConfiguration()
                {
                    var mapper = MapperConfiguration.Create(builder => builder.UseGeneratedMaps()).CreateMapper();
                    var dto = mapper.Map<Parcel, ParcelDto>(new Parcel { Id = 5, Label = "fragile" });
                    return $"{dto.Id}|{dto.Label}";
                }
            }
        }
        """;

    [Fact]
    public void Build_WithOnlyGeneratedMaps_Succeeds()
    {
        var assembly = GeneratorTestHelper.CompileAndLoad(Source);

        assembly.Call<string>("MyApp.Probe", "MapThroughEmptyConfiguration").Should().Be("5|fragile");
    }
}
