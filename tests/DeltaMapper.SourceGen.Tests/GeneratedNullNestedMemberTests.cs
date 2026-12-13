using Microsoft.CodeAnalysis;
using DeltaMapper.SourceGen.Tests.Helpers;
using FluentAssertions;
using Xunit;

namespace DeltaMapper.SourceGen.Tests;

/// <summary>A null nested source member gives null, or keeps a struct's value, as the runtime Map does.</summary>
public class GeneratedNullNestedMemberTests
{
    private const string Source = """
        #nullable enable
        using System.Collections.Generic;
        using System.Diagnostics.CodeAnalysis;
        using DeltaMapper;

        namespace MyApp
        {
            public class Address { public string City { get; set; } = ""; }
            public class AddressDto { public string City { get; set; } = ""; }
            public class Pin { public int X { get; set; } }
            public struct PinDto { public int X { get; set; } }

            public class Src
            {
                public string Label { get; set; } = "";
                public Dictionary<string, string?>? Meta { get; set; }
                public Address? Home { get; set; }
                public Address? Same { get; set; }
                public Pin? Spot { get; set; }
            }

            public class CtorDst
            {
                [SetsRequiredMembers] public CtorDst() { Home = new AddressDto { City = "ctor" }; }
                public required AddressDto Home { get; set; }
            }

            public class InitializerDst
            {
                public AddressDto Home { get; set; } = new() { City = "initializer" };
                public Address Same { get; set; } = new() { City = "initializer" };
                public Dictionary<string, string> Meta { get; set; } = new();
            }

            public class StructDst
            {
                public PinDto Spot { get; set; } = new() { X = 5 };
            }

            public class InitStructDst
            {
                public PinDto Spot { get; init; } = new() { X = 5 };
                public Dictionary<string, string> Meta { get; init; } = new();
            }

            [GenerateMap(typeof(Address), typeof(AddressDto))]
            [GenerateMap(typeof(Pin), typeof(PinDto))]
            [GenerateMap(typeof(Src), typeof(CtorDst))]
            [GenerateMap(typeof(Src), typeof(InitializerDst))]
            [GenerateMap(typeof(Src), typeof(StructDst))]
            [GenerateMap(typeof(Src), typeof(InitStructDst))]
            public partial class P { }

            public class RuntimeProfile : Profile
            {
                public RuntimeProfile()
                {
                    CreateMap<Address, AddressDto>();
                    CreateMap<Pin, PinDto>();
                    CreateMap<Src, CtorDst>();
                    CreateMap<Src, InitializerDst>();
                    CreateMap<Src, StructDst>();
                    CreateMap<Src, InitStructDst>();
                }
            }

            public class Unrelated { public int Id { get; set; } }
            public class UnrelatedDto { public int Id { get; set; } }

            public class UnrelatedProfile : Profile
            {
                public UnrelatedProfile() => CreateMap<Unrelated, UnrelatedDto>();
            }

            public static class Probe
            {
                private static readonly IMapper Runtime = MapperConfiguration.Create(c => c.AddProfile<RuntimeProfile>()).CreateMapper();

                private static readonly IMapper Generated = MapperConfiguration.Create(c => c.AddProfile<UnrelatedProfile>()).CreateMapper();

                private static Src Filled() => new() { Home = new Address { City = "Oslo" }, Same = new Address { City = "Rome" }, Spot = new Pin { X = 9 } };

                public static string RuntimeCtor(bool filled) => Describe(Runtime.Map<Src, CtorDst>(Pick(filled)));

                public static string GeneratedCtor(bool filled) => Describe(P.MapSrcToCtorDst(Pick(filled)));

                public static string RuntimeInitializer(bool filled) => Describe(Runtime.Map<Src, InitializerDst>(Pick(filled)));

                public static string GeneratedInitializer(bool filled) => Describe(P.MapSrcToInitializerDst(Pick(filled)));

                public static string RuntimeStruct(bool filled) => Describe(Runtime.Map<Src, StructDst>(Pick(filled)));

                public static string GeneratedStruct(bool filled) => Describe(P.MapSrcToStructDst(Pick(filled)));

                public static string RuntimeInitStruct(bool filled) => Describe(Runtime.Map<Src, InitStructDst>(Pick(filled)));

                public static string GeneratedInitStruct(bool filled) => Describe(P.MapSrcToInitStructDst(Pick(filled)));

                public static string RuntimeExisting(bool filled) => Describe(Runtime.Map(Pick(filled), Existing()));

                public static string GeneratedExisting(bool filled) => Describe(Generated.Map(Pick(filled), Existing()));

                public static string RuntimeExistingStruct(bool filled) => Describe(Runtime.Map(Pick(filled), new StructDst()));

                public static string GeneratedExistingStruct(bool filled) => Describe(Generated.Map(Pick(filled), new StructDst()));

                private static Src Pick(bool filled) => filled ? Filled() : new Src();

                private static InitializerDst Existing()
                    => new() { Home = new AddressDto { City = "existing" }, Same = new Address { City = "existing" } };

                private static string Describe(CtorDst dst) => dst.Home?.City ?? "null";

                private static string Describe(InitializerDst dst) => $"{dst.Home?.City ?? "null"}|{dst.Same?.City ?? "null"}";

                private static string Describe(StructDst dst) => dst.Spot.X.ToString();

                private static string Describe(InitStructDst dst) => dst.Spot.X.ToString();
            }
        }
        """;

    public static TheoryData<string, bool, string> Cases => new()
    {
        { "Ctor", false, "null" },
        { "Ctor", true, "Oslo" },
        { "Initializer", false, "null|null" },
        { "Initializer", true, "Oslo|Rome" },
        { "Struct", false, "5" },
        { "Struct", true, "9" },
        { "InitStruct", true, "9" },
        { "Existing", false, "null|null" },
        { "Existing", true, "Oslo|Rome" },
        { "ExistingStruct", false, "5" },
        { "ExistingStruct", true, "9" },
    };

    [Theory]
    [MemberData(nameof(Cases))]
    public void NullNestedSource_GivesWhatTheRuntimeMapGives(string destination, bool filled, string expected)
    {
        var assembly = GeneratorTestHelper.CompileAndLoad(Source);

        assembly.Call<string>("MyApp.Probe", "Runtime" + destination, filled).Should().Be(expected);
        assembly.Call<string>("MyApp.Probe", "Generated" + destination, filled).Should().Be(expected);
    }

    [Fact]
    public void InitOnlyStructMember_WithANullNestedSource_GivesDefaultWhereMapKeepsTheInitializerValue()
    {
        // #54 line: generated init-only struct member gives default where Map keeps the ctor/initializer value.
        var assembly = GeneratorTestHelper.CompileAndLoad(Source);

        assembly.Call<string>("MyApp.Probe", "RuntimeInitStruct", false).Should().Be("5");
        assembly.Call<string>("MyApp.Probe", "GeneratedInitStruct", false).Should().Be("0");
    }

    [Fact]
    public void GeneratedMaps_CompileWithoutWarningsUnderNullableEnable()
    {
        var (_, output) = GeneratorTestHelper.RunGeneratorWithCompilation(Source);

        var warnings = output.GetDiagnostics()
            .Where(d => d.IsInGeneratedCode() && d.Severity >= DiagnosticSeverity.Warning)
            .Select(d => d.ToString());

        string.Join("\n", warnings).Should().BeEmpty();
    }
}
