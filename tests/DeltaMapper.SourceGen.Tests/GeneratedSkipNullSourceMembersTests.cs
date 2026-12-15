using DeltaMapper.SourceGen.Tests.Helpers;
using FluentAssertions;
using Microsoft.CodeAnalysis;
using Xunit;

namespace DeltaMapper.SourceGen.Tests;

/// <summary>[SkipNullSourceMembers] leaves a destination member as it is when its source member reads null.</summary>
public class GeneratedSkipNullSourceMembersTests
{
    private const string Source = """
        #nullable enable
        using System.Collections.Generic;
        using System.Linq;
        using DeltaMapper;

        namespace MyApp
        {
            public enum Level { Low, High }
            public enum Tier { Low, High }
            public class Address { public string City { get; set; } = ""; }
            public class AddressDto { public string City { get; set; } = ""; }
            public class Customer { public string Name { get; set; } = ""; }
            public class Box<T> { public T? Value { get; set; } }

            public class Src
            {
                public int? Age { get; set; }
                public string? Nickname { get; set; }
                public string? Title { get; set; }
                public Level? Rank { get; set; }
                public List<string>? Tags { get; set; }
                public Address? Home { get; set; }
                public Customer? Customer { get; set; }
                public List<Address>? Others { get; set; }
                public int? Score { get; set; }
                public int Visits { get; set; }
                public Box<string?>? Wrapped { get; set; }
            }

            public class Dst
            {
                public int Age { get; set; } = 30;
                public string? Nickname { get; set; } = "seed";
                public string Title { get; set; } = "";
                public Tier? Rank { get; set; } = Tier.High;
                public List<string> Tags { get; set; } = new() { "seed" };
                public AddressDto? Home { get; set; } = new() { City = "seed" };
                public string? CustomerName { get; set; } = "seed";
                public List<AddressDto> Others { get; set; } = new() { new() { City = "seed" } };
                public int? Score { get; set; } = 9;
                public int Visits { get; set; }
                public Box<string> Wrapped { get; set; } = new();
            }

            public class Plain { public string? Label { get; set; } }
            public class PlainDto { public string? Label { get; set; } = "seed"; }

            [GenerateMap(typeof(Src), typeof(Dst))]
            [GenerateMap(typeof(Address), typeof(AddressDto))]
            [GenerateMap(typeof(Plain), typeof(PlainDto))]
            [SkipNullSourceMembers(typeof(Src), typeof(Dst), AllowNull = new[] { "Nickname" })]
            [NullSubstitute(typeof(Src), typeof(Dst), "Title", "untitled")]
            public partial class P { }

            public static class Probe
            {
                private static Src Filled() => new Src
                {
                    Age = 18, Nickname = "Bob", Title = "Dr", Rank = Level.Low, Tags = new() { "a", "b" },
                    Home = new Address { City = "Oslo" }, Customer = new Customer { Name = "Ann" },
                    Others = new() { new Address { City = "Rome" } }, Score = 4, Visits = 3,
                };

                private static Src Sparse() => new Src { Visits = 7 };

                private static Dst Existing() => new Dst
                {
                    Age = 41, Nickname = "old", Title = "old", Rank = Tier.Low, Tags = new() { "old" },
                    Home = new AddressDto { City = "old" }, CustomerName = "old",
                    Others = new() { new AddressDto { City = "old" } }, Score = 8, Visits = 1,
                };

                private static IMapper Mapper() => MapperConfiguration.Create(c => c.UseGeneratedMaps()).CreateMapper();

                public static string New(bool filled) => Describe(P.MapSrcToDst(filled ? Filled() : Sparse()));

                public static string OntoExisting(bool filled)
                {
                    var existing = Existing();
                    var result = Mapper().Map(filled ? Filled() : Sparse(), existing);
                    return ReferenceEquals(result, existing) + "|" + Describe(existing);
                }

                public static string OntoExistingWithAnEmptyList()
                {
                    var existing = Existing();
                    Mapper().Map(new Src { Tags = new List<string>() }, existing);
                    return string.Join(",", existing.Tags) + "|" + existing.Tags.Count;
                }

                public static bool HomeIsTheOldObject(bool filled)
                {
                    var existing = Existing();
                    var oldHome = existing.Home;
                    Mapper().Map(filled ? Filled() : Sparse(), existing);
                    return ReferenceEquals(oldHome, existing.Home);
                }

                public static string PlainNew() => PlainProbeDescribe(P.MapPlainToPlainDto(new Plain()));

                private static string PlainProbeDescribe(PlainDto dto) => dto.Label ?? "null";

                private static string Describe(Dst d)
                    => $"{d.Age}|{d.Nickname}|{d.Title}|{d.Rank}|{string.Join(",", d.Tags)}|{d.Home?.City}|{d.CustomerName}|{string.Join(",", d.Others.Select(o => o.City))}|{d.Score}|{d.Visits}";
            }
        }
        """;

    [Theory]
    [InlineData("New", true, "18|Bob|Dr|Low|a,b|Oslo|Ann|Rome|4|3")]
    [InlineData("New", false, "30||untitled|High|seed|seed|seed|seed|9|7")]
    [InlineData("OntoExisting", true, "True|18|Bob|Dr|Low|a,b|Oslo|Ann|Rome|4|3")]
    [InlineData("OntoExisting", false, "True|41||untitled|Low|old|old|old|old|8|7")]
    public void ANullSourceMember_LeavesTheDestinationMember_AsItIs(string probe, bool filled, string expected)
    {
        var assembly = GeneratorTestHelper.CompileAndLoad(Source);

        assembly.Call<string>("MyApp.Probe", probe, filled).Should().Be(expected);
    }

    [Fact]
    public void AnEmptyList_ClearsTheDestinationList_WhileANullListKeepsIt()
    {
        var assembly = GeneratorTestHelper.CompileAndLoad(Source);

        assembly.Call<string>("MyApp.Probe", "OntoExistingWithAnEmptyList").Should().Be("|0");
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void ANestedObject_IsMappedToANewObject_AndANullOneKeepsTheOldObject(bool filled, bool keptTheOldObject)
    {
        var assembly = GeneratorTestHelper.CompileAndLoad(Source);

        assembly.Call<bool>("MyApp.Probe", "HomeIsTheOldObject", filled).Should().Be(keptTheOldObject);
    }

    [Fact]
    public void APairWithoutTheAttribute_StillCopiesNull_OverTheInitializerValue()
    {
        var assembly = GeneratorTestHelper.CompileAndLoad(Source);

        assembly.Call<string>("MyApp.Probe", "PlainNew").Should().Be("null");
    }

    [Fact]
    public void APairWithoutTheAttribute_KeepsItsObjectInitializerFactory()
    {
        var result = GeneratorTestHelper.RunGenerator(Source);

        var factory = result.GeneratedTrees.Single(t => t.FilePath.Contains("MyApp.P-MyApp.Plain-MyApp.PlainDto-Factory.g.cs"));
        factory.GetText().ToString().Should().Contain("=> new()").And.NotContain("is not null");
    }

    [Fact]
    public void TheGeneratedCode_CompilesWithoutWarnings()
    {
        var (_, output) = GeneratorTestHelper.RunGeneratorWithCompilation(Source);

        output.GetDiagnostics().Where(d => d.IsInGeneratedCode() && d.Severity >= DiagnosticSeverity.Warning)
            .Should().BeEmpty();
    }

    [Fact]
    public void AnAllowNullNameThatIsNoMemberOfTheDestination_ReportsDm003()
    {
        const string source = """
            using DeltaMapper;

            namespace MyApp
            {
                public class Src { public string? Name { get; set; } }
                public class Dst { public string? Name { get; set; } }

                [GenerateMap(typeof(Src), typeof(Dst))]
                [SkipNullSourceMembers(typeof(Src), typeof(Dst), AllowNull = new[] { "Nmae" })]
                public partial class P { }
            }
            """;

        var diagnostic = GeneratorTestHelper.RunGenerator(source).Diagnostics.Single(d => d.Id == "DM003");

        diagnostic.GetMessage().Should().Contain("Nmae").And.Contain("Dst");
    }

    [Fact]
    public void ADestinationFilledOnlyByItsInitializer_ReportsDm010()
    {
        const string source = """
            using DeltaMapper;

            namespace MyApp
            {
                public class Src { public int Id { get; set; } public string? Name { get; set; } }
                public class Dst { public int Id { get; init; } public string? Name { get; init; } }

                [GenerateMap(typeof(Src), typeof(Dst))]
                [SkipNullSourceMembers(typeof(Src), typeof(Dst))]
                public partial class P { }
            }
            """;

        var diagnostic = GeneratorTestHelper.RunGenerator(source).Diagnostics.Single(d => d.Id == "DM010");

        diagnostic.Severity.Should().Be(DiagnosticSeverity.Error);
        diagnostic.GetMessage().Should().Contain("Dst");
    }

    [Fact]
    public void ADestinationWithASettableMember_ReportsNoDm010()
    {
        var result = GeneratorTestHelper.RunGenerator(Source);

        result.Diagnostics.Should().NotContain(d => d.Id == "DM010");
    }
}
