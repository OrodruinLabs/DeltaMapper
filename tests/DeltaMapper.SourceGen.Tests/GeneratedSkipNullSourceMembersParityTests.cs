using System.Reflection;
using DeltaMapper.Runtime;
using DeltaMapper.SourceGen.Tests.Helpers;
using FluentAssertions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Xunit;

namespace DeltaMapper.SourceGen.Tests;

/// <summary>A runtime profile and a generated map skip null source members alike, on the same types.</summary>
public class GeneratedSkipNullSourceMembersParityTests(GeneratedSkipNullSourceMembersParityTests.Assemblies assemblies)
    : IClassFixture<GeneratedSkipNullSourceMembersParityTests.Assemblies>
{
    private static readonly (string Source, string Destination)[] Pairs =
    [
        ("ScalarSrc", "ScalarDst"), ("ListSrc", "ListDst"), ("Address", "AddressDto"), ("NestSrc", "NestDst"),
        ("FlatSrc", "FlatDst"), ("SubstituteSrc", "SubstituteDst"), ("MixedSrc", "MixedDst"), ("RequiredSrc", "RequiredDst"),
    ];

    private const string Types = """
        #nullable enable
        using System.Collections.Generic;
        using DeltaMapper;

        namespace MyApp
        {
            public enum Level { Low, High }
            public enum Tier { Low, High }
            public class Address { public string City { get; set; } = ""; }
            public class AddressDto { public string City { get; set; } = ""; }
            public class Customer { public string? Name { get; set; } public int? Age { get; set; } }
            public struct Mark { public string? Label { get; set; } }

            public class ScalarSrc { public string? Name { get; set; } public int? Count { get; set; } public Level? Grade { get; set; } public Level? Rank { get; set; } }
            public class ScalarDst
            {
                public string? Name { get; set; } = "seed";
                public int Count { get; set; } = 30;
                public Level? Grade { get; set; } = Level.High;
                public Tier Rank { get; set; } = Tier.High;
            }

            public class ListSrc { public List<string>? Tags { get; set; } }
            public class ListDst { public List<string> Tags { get; set; } = new() { "seed" }; }

            public class NestSrc { public Address? Home { get; set; } }
            public class NestDst { public AddressDto? Home { get; set; } = new() { City = "seed" }; }

            public class FlatSrc { public Customer? Customer { get; set; } public Mark? Mark { get; set; } }
            public class FlatDst
            {
                public string? CustomerName { get; set; } = "seed";
                public int CustomerAge { get; set; } = 5;
                public string? MarkLabel { get; set; } = "seed";
            }

            public class SubstituteSrc { public string? Title { get; set; } public string? Nickname { get; set; } public string? Plain { get; set; } }
            public class SubstituteDst
            {
                public string Title { get; set; } = "seed";
                public string? Nickname { get; set; } = "seed";
                public string? Plain { get; set; } = "seed";
            }

            public class MixedSrc { public int Id { get; set; } public string? Label { get; set; } public int? Age { get; set; } public string? Note { get; set; } }
            public class MixedDst
            {
                public int Id { get; set; }
                public string? Label { get; init; } = "seed";
                public int Age { get; init; } = 30;
                public string? Note { get; set; } = "seed";
            }

            public class RequiredSrc { public int Id { get; set; } public string? Req { get; set; } public Level? Rank { get; set; } }
            public class RequiredDst { public int Id { get; set; } public required string? Req { get; set; } public required Tier Rank { get; set; } }

            public static class Probe
            {
                public static string Scalar(string variant, bool onto)
                {
                    var src = variant == "set" ? new ScalarSrc { Name = "Bob", Count = 18, Grade = Level.Low, Rank = Level.Low } : new ScalarSrc();
                    var existing = new ScalarDst { Name = "old", Count = 41, Grade = Level.Low, Rank = Tier.Low };
                    var d = onto ? Maps.Onto(src, existing) : Maps.New(src);
                    return $"{d.Name}|{d.Count}|{d.Grade}|{d.Rank}";
                }

                public static string List(string variant, bool onto)
                {
                    var src = new ListSrc { Tags = variant switch { "empty" => new List<string>(), "filled" => new List<string> { "a", "b" }, _ => null } };
                    var d = onto ? Maps.Onto(src, new ListDst { Tags = new() { "old" } }) : Maps.New(src);
                    return $"{string.Join(",", d.Tags)}#{d.Tags.Count}";
                }

                public static string Nested(string variant, bool onto)
                {
                    var src = new NestSrc { Home = variant == "set" ? new Address { City = "Oslo" } : null };
                    var oldHome = new AddressDto { City = "old" };
                    var d = onto ? Maps.Onto(src, new NestDst { Home = oldHome }) : Maps.New(src);
                    return $"{d.Home?.City}|{(onto ? ReferenceEquals(d.Home, oldHome).ToString() : "-")}";
                }

                public static string Flattened(string variant, bool onto)
                {
                    var src = variant switch
                    {
                        "nullLink" => new FlatSrc(),
                        "nullLeaf" => new FlatSrc { Customer = new Customer(), Mark = new Mark() },
                        _ => new FlatSrc { Customer = new Customer { Name = "Ann", Age = 33 }, Mark = new Mark { Label = "tag" } },
                    };
                    var existing = new FlatDst { CustomerName = "old", CustomerAge = 41, MarkLabel = "old" };
                    var d = onto ? Maps.Onto(src, existing) : Maps.New(src);
                    return $"{d.CustomerName}|{d.CustomerAge}|{d.MarkLabel}";
                }

                public static string Substitute(string variant, bool onto)
                {
                    var src = variant == "set" ? new SubstituteSrc { Title = "Dr", Nickname = "Bob", Plain = "p" } : new SubstituteSrc();
                    var existing = new SubstituteDst { Title = "old", Nickname = "old", Plain = "old" };
                    var d = onto ? Maps.Onto(src, existing) : Maps.New(src);
                    return $"{d.Title}|{d.Nickname}|{d.Plain}";
                }

                public static string Mixed(string variant, bool onto)
                {
                    var src = variant == "set" ? new MixedSrc { Id = 2, Label = "set", Age = 18, Note = "n" } : new MixedSrc { Id = 2 };
                    var existing = new MixedDst { Id = 1, Label = "old", Age = 41, Note = "old" };
                    var d = onto ? Maps.Onto(src, existing) : Maps.New(src);
                    return $"{d.Id}|{d.Label}|{d.Age}|{d.Note}";
                }

                public static string Required(string variant, bool onto)
                {
                    var d = Maps.New(variant == "set"
                        ? new RequiredSrc { Id = 2, Req = "req", Rank = Level.High }
                        : new RequiredSrc { Id = 2 });
                    return $"{d.Id}|{d.Req ?? "null"}|{d.Rank}";
                }
            }
        }
        """;

    private const string RuntimeProfile = """

        namespace MyApp
        {
            public class RuntimeProfile : Profile
            {
                public RuntimeProfile()
                {
                    CreateMap<ScalarSrc, ScalarDst>().SkipNullSourceMembers();
                    CreateMap<ListSrc, ListDst>().SkipNullSourceMembers();
                    CreateMap<Address, AddressDto>().SkipNullSourceMembers();
                    CreateMap<NestSrc, NestDst>().SkipNullSourceMembers();
                    CreateMap<FlatSrc, FlatDst>().SkipNullSourceMembers();
                    CreateMap<SubstituteSrc, SubstituteDst>().SkipNullSourceMembers()
                        .ForMember(d => d.Title, o => o.NullSubstitute("untitled"))
                        .ForMember(d => d.Nickname, o => o.AllowNull());
                    CreateMap<MixedSrc, MixedDst>().SkipNullSourceMembers();
                    CreateMap<RequiredSrc, RequiredDst>().SkipNullSourceMembers();
                }
            }
        }
        """;

    private const string AllowAndSubstitute = """
        [SkipNullSourceMembers(typeof(SubstituteSrc), typeof(SubstituteDst), AllowNull = new[] { "Nickname" })]
        [NullSubstitute(typeof(SubstituteSrc), typeof(SubstituteDst), "Title", "untitled")]
        """;

    /// <summary>A runtime-profile assembly built without the generator, and one with generated maps.</summary>
    public sealed class Assemblies
    {
        public Assembly Runtime { get; } = GeneratorTestHelper.Load(CompileWithoutGenerator(RuntimeSource()));

        public Assembly Generated { get; } = GeneratorTestHelper.CompileAndLoad(GeneratedSource());

        private static CSharpCompilation CompileWithoutGenerator(string source)
            => CSharpCompilation.Create(
                "RuntimeSide",
                [CSharpSyntaxTree.ParseText(source)],
                GeneratorTestHelper.References,
                new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
    }

    private static string RuntimeSource() => Types + RuntimeProfile + $$"""

        namespace MyApp
        {
            public static class Maps
            {
                private static readonly IMapper Mapper = MapperConfiguration.Create(c => c.AddProfile<RuntimeProfile>()).CreateMapper();

        {{string.Join("\n", Pairs.Select(p => $"        public static {p.Destination} New({p.Source} s) => Mapper.Map<{p.Source}, {p.Destination}>(s);"))}}
        {{string.Join("\n", Pairs.Select(p => $"        public static {p.Destination} Onto({p.Source} s, {p.Destination} d) => Mapper.Map(s, d);"))}}
            }
        }
        """;

    private static string GeneratedSource() => Types + $$"""

        namespace MyApp
        {
        {{string.Join("\n", Pairs.Select(p => $"    [GenerateMap(typeof({p.Source}), typeof({p.Destination}))]"))}}
        {{string.Join("\n", Pairs.Where(p => p.Source != "SubstituteSrc").Select(p => $"    [SkipNullSourceMembers(typeof({p.Source}), typeof({p.Destination}))]"))}}
            {{AllowAndSubstitute}}
            public partial class P { }

            public static class Maps
            {
                private static readonly IMapper Mapper = MapperConfiguration.Create(c => c.UseGeneratedMaps()).CreateMapper();

        {{string.Join("\n", Pairs.Select(p => $"        public static {p.Destination} New({p.Source} s) => P.Map{p.Source}To{p.Destination}(s);"))}}
        {{string.Join("\n", Pairs.Select(p => $"        public static {p.Destination} Onto({p.Source} s, {p.Destination} d) => Mapper.Map(s, d);"))}}
            }
        }
        """;

    [Fact]
    public void TheRuntimeSide_HasNoGeneratedMap_AndTheGeneratedSide_HasOneForEveryPair()
    {
        foreach (var (source, destination) in Pairs)
        {
            GeneratedMapRegistry.HasMapping(TypeIn(assemblies.Runtime, source), TypeIn(assemblies.Runtime, destination))
                .Should().BeFalse($"the runtime side must map {source} to {destination} with its own profile");
            GeneratedMapRegistry.HasMapping(TypeIn(assemblies.Generated, source), TypeIn(assemblies.Generated, destination))
                .Should().BeTrue($"the generated side must map {source} to {destination} with a generated map");
        }
    }

    // Mixed onto an existing object takes a null source only: the runtime builds a new object, the generator fills.
    [Theory]
    [InlineData("Scalar", "null", false, "seed|30|High|High")]
    [InlineData("Scalar", "set", false, "Bob|18|Low|Low")]
    [InlineData("Scalar", "null", true, "old|41|Low|Low")]
    [InlineData("Scalar", "set", true, "Bob|18|Low|Low")]
    [InlineData("List", "null", false, "seed#1")]
    [InlineData("List", "empty", false, "#0")]
    [InlineData("List", "filled", false, "a,b#2")]
    [InlineData("List", "null", true, "old#1")]
    [InlineData("List", "empty", true, "#0")]
    [InlineData("List", "filled", true, "a,b#2")]
    [InlineData("Nested", "null", false, "seed|-")]
    [InlineData("Nested", "set", false, "Oslo|-")]
    [InlineData("Nested", "null", true, "old|True")]
    [InlineData("Nested", "set", true, "Oslo|False")]
    [InlineData("Flattened", "nullLink", false, "seed|5|seed")]
    [InlineData("Flattened", "nullLeaf", false, "seed|5|seed")]
    [InlineData("Flattened", "set", false, "Ann|33|tag")]
    [InlineData("Flattened", "nullLink", true, "old|41|old")]
    [InlineData("Flattened", "nullLeaf", true, "old|41|old")]
    [InlineData("Flattened", "set", true, "Ann|33|tag")]
    [InlineData("Substitute", "null", false, "untitled||seed")]
    [InlineData("Substitute", "set", false, "Dr|Bob|p")]
    [InlineData("Substitute", "null", true, "untitled||old")]
    [InlineData("Substitute", "set", true, "Dr|Bob|p")]
    [InlineData("Mixed", "null", false, "2|seed|30|seed")]
    [InlineData("Mixed", "set", false, "2|set|18|n")]
    [InlineData("Mixed", "null", true, "2|old|41|old")]
    [InlineData("Required", "null", false, "2|null|Low")]
    [InlineData("Required", "set", false, "2|req|High")]
    public void BothPaths_GiveTheSameResult(string group, string variant, bool onto, string expected)
    {
        var runtime = assemblies.Runtime.Call<string>("MyApp.Probe", group, variant, onto);
        var generated = assemblies.Generated.Call<string>("MyApp.Probe", group, variant, onto);

        generated.Should().Be(runtime, "the generated map and the runtime map follow one rule");
        runtime.Should().Be(expected);
    }

    private static Type TypeIn(Assembly assembly, string name) => assembly.GetType($"MyApp.{name}", throwOnError: true)!;
}
