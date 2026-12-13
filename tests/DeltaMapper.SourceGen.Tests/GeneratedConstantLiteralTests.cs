using DeltaMapper.SourceGen.Tests.Helpers;
using FluentAssertions;
using Xunit;

namespace DeltaMapper.SourceGen.Tests;

/// <summary>A [NullSubstitute] constant reaches the generated code as the value the runtime map substitutes.</summary>
public class GeneratedConstantLiteralTests
{
    public static TheoryData<string, string> Constants => new()
    {
        { "string", "\"a\\r\\nb\\tc \\\"q\\\" \\\\ \\0 \\a \\u0085 \\u2028 \\uD83D\\uDE00 {0}\"" },
        { "string", "\"\\uD83D\"" },
        { "char", "'\\n'" },
        { "char", "'\\u2028'" },
        { "float", "float.NaN" },
        { "float", "float.PositiveInfinity" },
        { "double", "double.NaN" },
        { "double", "double.NegativeInfinity" },
    };

    private static string SourceFor(string type, string constant) => $$"""
        using System;
        using System.Linq;
        using DeltaMapper;

        namespace MyApp
        {
            public class Holder { public {{type}}{{(type == "string" ? "" : "?")}} Value { get; set; } }

            public class HolderDto { public {{type}} Value { get; set; } }

            [GenerateMap(typeof(Holder), typeof(HolderDto))]
            [NullSubstitute(typeof(Holder), typeof(HolderDto), "Value", {{constant}})]
            public partial class P { }

            public class RuntimeProfile : Profile
            {
                public RuntimeProfile()
                {
                    CreateMap<Holder, HolderDto>().ForMember(d => d.Value, o => o.NullSubstitute({{constant}}));
                }
            }

            public static class Probe
            {
                public static string Generated() => Show(P.MapHolderToHolderDto(new Holder()).Value);

                public static string Runtime()
                    => Show(MapperConfiguration.Create(c => c.AddProfile<RuntimeProfile>()).CreateMapper().Map<Holder, HolderDto>(new Holder()).Value);

                private static string Show(object value) => value switch
                {
                    string s => string.Join(",", s.Select(c => (int)c)),
                    char c => ((int)c).ToString(),
                    float f => BitConverter.SingleToInt32Bits(f).ToString(),
                    double d => BitConverter.DoubleToInt64Bits(d).ToString(),
                    _ => throw new NotSupportedException(),
                };
            }
        }
        """;

    [Theory]
    [MemberData(nameof(Constants))]
    public void AConstantThatNeedsEscapingOrIsNonFinite_GivesTheRuntimeValue(string type, string constant)
    {
        var assembly = GeneratorTestHelper.CompileAndLoad(SourceFor(type, constant));

        assembly.Call<string>("MyApp.Probe", "Generated").Should().Be(assembly.Call<string>("MyApp.Probe", "Runtime"));
    }
}
