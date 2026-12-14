using DeltaMapper.SourceGen.Tests.Helpers;
using FluentAssertions;
using Microsoft.CodeAnalysis;
using Xunit;

namespace DeltaMapper.SourceGen.Tests;

/// <summary>A map written with nullable annotations on can pass null as a null substitute.</summary>
public class NullSubstituteNullableAnnotationTests
{
    private const string ProfileSource = """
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

    private const string AttributeSource = """
        #nullable enable
        using DeltaMapper;

        namespace MyApp
        {
            public class Src { public int? Count { get; set; } }
            public class Dst { public int? Count { get; set; } }

            [GenerateMap(typeof(Src), typeof(Dst))]
            [NullSubstitute(typeof(Src), typeof(Dst), "Count", null)]
            public partial class P { }
        }
        """;

    [Theory]
    [InlineData(ProfileSource)]
    [InlineData(AttributeSource)]
    public void PassingNullAsTheSubstitute_CompilesWithoutCS8625OrAnError(string source)
    {
        var (_, output) = GeneratorTestHelper.RunGeneratorWithCompilation(source);

        var problems = output.GetDiagnostics()
            .Where(d => d.Id == "CS8625" || d.Severity == DiagnosticSeverity.Error)
            .Select(d => d.ToString());

        string.Join("\n", problems).Should().BeEmpty();
    }
}
