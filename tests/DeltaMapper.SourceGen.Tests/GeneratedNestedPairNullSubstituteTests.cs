using DeltaMapper.SourceGen.Tests.Helpers;
using FluentAssertions;
using Xunit;

namespace DeltaMapper.SourceGen.Tests;

/// <summary>A runtime NullSubstitute member converts its source through a pair only the generator registers.</summary>
public class GeneratedNestedPairNullSubstituteTests
{
    private const string Source = """
        #nullable enable
        using DeltaMapper;

        namespace MyApp
        {
            public class Inner { public string Name { get; set; } = ""; }
            public class InnerDto { public string Name { get; set; } = ""; }
            public class Outer { public Inner? Inner { get; set; } }
            public class OuterDto { public InnerDto? Inner { get; set; } }

            [GenerateMap(typeof(Inner), typeof(InnerDto))]
            public partial class P { }

            public class RuntimeProfile : Profile
            {
                public RuntimeProfile() => CreateMap<Outer, OuterDto>()
                    .ForMember(d => d.Inner, o => o.NullSubstitute(new InnerDto { Name = "none" }));
            }

            public static class Probe
            {
                private static readonly IMapper Runtime = MapperConfiguration.Create(c => c.AddProfile<RuntimeProfile>()).CreateMapper();

                public static string InnerName()
                    => Runtime.Map<Outer, OuterDto>(new Outer { Inner = new Inner { Name = "x" } }).Inner!.Name;
            }
        }
        """;

    [Fact]
    public void ANonNullNestedSourceMapsThroughTheGeneratedPair()
    {
        var assembly = GeneratorTestHelper.CompileAndLoad(Source);

        assembly.Call<string>("MyApp.Probe", "InnerName").Should().Be("x");
    }
}
