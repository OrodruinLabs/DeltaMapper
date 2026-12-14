using DeltaMapper.SourceGen.Tests.Helpers;
using FluentAssertions;
using Xunit;

namespace DeltaMapper.SourceGen.Tests;

/// <summary>A profile written with nullable annotations on can pass null as a null substitute.</summary>
public class NullSubstituteNullableAnnotationTests
{
    private const string Source = """
        #nullable enable
        using DeltaMapper;

        namespace MyApp
        {
            public class Src { public int? Count { get; set; } }
            public class Dst { public int? Count { get; set; } }

            public class NullSubstituteProfile : Profile
            {
                public NullSubstituteProfile()
                    => CreateMap<Src, Dst>().ForMember(d => d.Count, o => o.NullSubstitute(null));
            }
        }
        """;

    [Fact]
    public void PassingNullAsTheSubstitute_CompilesWithoutANullLiteralWarning()
    {
        var (_, output) = GeneratorTestHelper.RunGeneratorWithCompilation(Source);

        var diagnostics = output.GetDiagnostics().Where(d => d.Id == "CS8625").Select(d => d.ToString());

        string.Join("\n", diagnostics).Should().BeEmpty();
    }
}
