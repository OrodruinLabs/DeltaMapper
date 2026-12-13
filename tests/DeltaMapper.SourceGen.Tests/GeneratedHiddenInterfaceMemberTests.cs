using DeltaMapper.SourceGen.Tests.Helpers;
using FluentAssertions;
using Xunit;

namespace DeltaMapper.SourceGen.Tests;

/// <summary>A set-only member of a derived interface hides the readable one it redeclares, as at runtime.</summary>
public class GeneratedHiddenInterfaceMemberTests
{
    private const string Source = """
        using DeltaMapper;

        namespace MyApp
        {
            public interface IA { string X { get; } }
            public interface IB : IA { new string X { set; } }
            public class Impl : IB
            {
                string IA.X => "read";
                public string X { set { } }
            }
            public class Dst { public string X { get; set; } = "unset"; }

            [GenerateMap(typeof(IB), typeof(Dst))]
            public partial class P { }

            public class RuntimeProfile : Profile
            {
                public RuntimeProfile() { CreateMap<IB, Dst>(); }
            }

            public static class Probe
            {
                public static string Generated() => P.MapIBToDst(new Impl()).X;

                public static string Runtime()
                    => MapperConfiguration.Create(c => c.AddProfile<RuntimeProfile>()).CreateMapper().Map<IB, Dst>(new Impl()).X;
            }
        }
        """;

    [Fact]
    public void SetOnlyRedeclaration_HidesTheInheritedGetter_InTheGeneratedMapAndAtRuntime()
    {
        var assembly = GeneratorTestHelper.CompileAndLoad(Source);

        assembly.Call<string>("MyApp.Probe", "Runtime").Should().Be("unset");
        assembly.Call<string>("MyApp.Probe", "Generated").Should().Be("unset");
    }
}
