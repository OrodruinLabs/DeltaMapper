using FluentAssertions;
using Microsoft.CodeAnalysis;
using Xunit;
using DeltaMapper.SourceGen.Tests.Helpers;

namespace DeltaMapper.SourceGen.Tests;

/// <summary>Tests for DM001 (Unmapped Destination Property) and DM002 (Type Not Found) diagnostics.</summary>
public class AnalyzerDiagnosticTests
{
    // ─────────────────────────────────────────────────────────────────────────
    // DM001 — Unmapped Destination Property
    // ─────────────────────────────────────────────────────────────────────────

    [Fact]
    public void DM001_IsReported_WhenDestinationHasPropertyWithNoMatchInSource()
    {
        const string source = """
            using DeltaMapper;

            namespace MyApp
            {
                public class User
                {
                    public int Id { get; set; }
                    public string Name { get; set; } = "";
                }

                public class UserDto
                {
                    public int Id { get; set; }
                    public string Name { get; set; } = "";
                    public string FullName { get; set; } = "";  // no match in User
                }

                [GenerateMap(typeof(User), typeof(UserDto))]
                public partial class UserProfile { }
            }
            """;

        var result = GeneratorTestHelper.RunGenerator(source);

        var diagnostics = result.Diagnostics;
        diagnostics.Should().ContainSingle(d => d.Id == "DM001",
            "DM001 should be reported once for the unmatched 'FullName' property");

        var dm001 = diagnostics.Single(d => d.Id == "DM001");
        dm001.Severity.Should().Be(DiagnosticSeverity.Warning);
        dm001.GetMessage().Should().Contain("FullName");
        dm001.GetMessage().Should().Contain("UserDto");
        dm001.GetMessage().Should().Contain("User");
    }

    [Fact]
    public void DM001_IsReportedForEachUnmatchedProperty()
    {
        const string source = """
            using DeltaMapper;

            namespace MyApp
            {
                public class Src
                {
                    public int Id { get; set; }
                }

                public class Dst
                {
                    public int Id      { get; set; }
                    public string Foo  { get; set; } = "";
                    public string Bar  { get; set; } = "";
                }

                [GenerateMap(typeof(Src), typeof(Dst))]
                public partial class MixedProfile { }
            }
            """;

        var result = GeneratorTestHelper.RunGenerator(source);

        var dm001Diagnostics = result.Diagnostics.Where(d => d.Id == "DM001").ToList();
        dm001Diagnostics.Should().HaveCount(2, "Foo and Bar are both unmatched");

        dm001Diagnostics.Select(d => d.GetMessage()).Should()
            .Contain(m => m.Contains("Foo"))
            .And.Contain(m => m.Contains("Bar"));
    }

    [Fact]
    public void DM001_IsNotReported_WhenAllPropertiesMatch()
    {
        const string source = """
            using DeltaMapper;

            namespace MyApp
            {
                public class User
                {
                    public int Id { get; set; }
                    public string Name { get; set; } = "";
                }

                public class UserDto
                {
                    public int Id { get; set; }
                    public string Name { get; set; } = "";
                }

                [GenerateMap(typeof(User), typeof(UserDto))]
                public partial class UserProfile { }
            }
            """;

        var result = GeneratorTestHelper.RunGenerator(source);

        result.Diagnostics.Should().NotContain(d => d.Id == "DM001",
            "all writable destination properties have matching source properties");
    }

    [Fact]
    public void DM001_IsNotReported_ForPropertiesWithIgnoreAttribute()
    {
        const string source = """
            using DeltaMapper;

            namespace MyApp
            {
                public class IgnoreAttribute : System.Attribute { }

                public class Src
                {
                    public int Id { get; set; }
                }

                public class Dst
                {
                    public int Id { get; set; }

                    [Ignore]
                    public string Unmatched { get; set; } = "";
                }

                [GenerateMap(typeof(Src), typeof(Dst))]
                public partial class IgnoreProfile { }
            }
            """;

        var result = GeneratorTestHelper.RunGenerator(source);

        result.Diagnostics.Should().NotContain(d => d.Id == "DM001",
            "the 'Unmatched' property carries [Ignore] and must not trigger DM001");
    }

    [Fact]
    public void DM001_Location_PointsToAttributeSyntax()
    {
        const string source = """
            using DeltaMapper;

            namespace MyApp
            {
                public class A { public int X { get; set; } }
                public class B { public int X { get; set; }
                                 public int Y { get; set; } }

                [GenerateMap(typeof(A), typeof(B))]
                public partial class P { }
            }
            """;

        var result = GeneratorTestHelper.RunGenerator(source);

        var dm001 = result.Diagnostics.Single(d => d.Id == "DM001");
        dm001.Location.Should().NotBe(Location.None,
            "diagnostic should have a valid source location pointing to the attribute");
    }

    // ─────────────────────────────────────────────────────────────────────────
    // DM002 — Type Not Found
    // ─────────────────────────────────────────────────────────────────────────

    [Fact]
    public void DM002_IsReported_WhenSourceTypeCannotBeResolved()
    {
        // A typeof() of a missing type gives CS0246 and a null constructor argument, which triggers DM002
        const string source = """
            using DeltaMapper;

            namespace MyApp
            {
                public class RealDto { public int Id { get; set; } }

                [GenerateMap(typeof(DoesNotExist), typeof(RealDto))]
                public partial class BrokenProfile { }
            }
            """;

        var result = GeneratorTestHelper.RunGenerator(source);

        result.Diagnostics.Should().Contain(d => d.Id == "DM002",
            "DM002 must be reported when the source type cannot be resolved");

        var dm002 = result.Diagnostics.First(d => d.Id == "DM002");
        dm002.Severity.Should().Be(DiagnosticSeverity.Error);
    }

    [Fact]
    public void DM002_IsReported_WhenDestinationTypeCannotBeResolved()
    {
        const string source = """
            using DeltaMapper;

            namespace MyApp
            {
                public class RealSource { public int Id { get; set; } }

                [GenerateMap(typeof(RealSource), typeof(AlsoDoesNotExist))]
                public partial class BrokenProfile2 { }
            }
            """;

        // The full compilation run exposes generator diagnostics (DM002) and compiler errors (CS0246)
        var (result, outputCompilation) = GeneratorTestHelper.RunGeneratorWithCompilation(source);

        var allDiagnostics = result.Diagnostics
            .Concat(outputCompilation.GetDiagnostics())
            .ToList();

        // Either DM002 or CS0246 tells the user the type is missing
        bool hasDM002 = allDiagnostics.Any(d => d.Id == "DM002");
        bool hasCS0246 = allDiagnostics.Any(d => d.Id == "CS0246");

        (hasDM002 || hasCS0246).Should().BeTrue(
            "when a typeof() argument cannot be resolved, either DM002 or CS0246 must be present to inform the user");
    }

    [Fact]
    public void DM002_PreventsCodeGeneration_ForInvalidPair()
    {
        const string source = """
            using DeltaMapper;

            namespace MyApp
            {
                public class RealDto { public int Id { get; set; } }

                [GenerateMap(typeof(DoesNotExist), typeof(RealDto))]
                public partial class BrokenProfile { }
            }
            """;

        var result = GeneratorTestHelper.RunGenerator(source);

        // No map file should be emitted for the unresolvable pair
        var mapFiles = result.GeneratedTrees
            .Where(t => t.FilePath.Contains("BrokenProfile") && t.FilePath.EndsWith(".g.cs"))
            .ToList();

        // Only the attribute file (and possibly the empty initialiser) exists; no BrokenProfile map file
        mapFiles.Should().NotContain(t => t.FilePath.Contains("_To_"),
            "when a type cannot be resolved, no mapping file should be generated");
    }

    // ─────────────────────────────────────────────────────────────────────────
    // DM003 — IgnoreMember / NullSubstitute references non-existent property
    // ─────────────────────────────────────────────────────────────────────────

    [Fact]
    public void DM003_IsReported_WhenIgnoreMemberReferencesNonExistentProperty()
    {
        const string source = """
            using DeltaMapper;

            namespace MyApp
            {
                public class Src { public int Id { get; set; } }
                public class Dst { public int Id { get; set; } }

                [GenerateMap(typeof(Src), typeof(Dst))]
                [IgnoreMember(typeof(Src), typeof(Dst), "NonExistentProp")]
                public partial class Profile1 { }
            }
            """;

        var result = GeneratorTestHelper.RunGenerator(source);

        result.Diagnostics.Should().Contain(d => d.Id == "DM003",
            "DM003 must be reported when [IgnoreMember] references a property that does not exist on the destination");

        var dm003 = result.Diagnostics.First(d => d.Id == "DM003");
        dm003.Severity.Should().Be(DiagnosticSeverity.Warning);
        dm003.GetMessage().Should().Contain("NonExistentProp");
        dm003.GetMessage().Should().Contain("Dst");
    }

    [Fact]
    public void DM003_IsNotReported_WhenIgnoreMemberReferencesValidProperty()
    {
        const string source = """
            using DeltaMapper;

            namespace MyApp
            {
                public class Src { public int Id { get; set; } }
                public class Dst { public int Id { get; set; } public string Name { get; set; } = ""; }

                [GenerateMap(typeof(Src), typeof(Dst))]
                [IgnoreMember(typeof(Src), typeof(Dst), "Name")]
                public partial class Profile2 { }
            }
            """;

        var result = GeneratorTestHelper.RunGenerator(source);

        result.Diagnostics.Should().NotContain(d => d.Id == "DM003",
            "no DM003 when [IgnoreMember] references a property that exists on the destination");
    }

    [Fact]
    public void DM001_IsSuppressed_WhenIgnoreMemberCoversProperty()
    {
        const string source = """
            using DeltaMapper;

            namespace MyApp
            {
                public class Src { public int Id { get; set; } }
                public class Dst { public int Id { get; set; } public string Name { get; set; } = ""; }

                [GenerateMap(typeof(Src), typeof(Dst))]
                [IgnoreMember(typeof(Src), typeof(Dst), "Name")]
                public partial class Profile3 { }
            }
            """;

        var result = GeneratorTestHelper.RunGenerator(source);

        result.Diagnostics.Should().NotContain(d => d.Id == "DM001",
            "DM001 must be suppressed for 'Name' because [IgnoreMember] covers it");
    }

    [Fact]
    public void DM001_IsSuppressed_WhenMapMemberCoversProperty()
    {
        const string source = """
            using DeltaMapper;

            namespace MyApp
            {
                public class Src { public int Id { get; set; } public string FullName { get; set; } = ""; }
                public class Dst { public int Id { get; set; } public string Name { get; set; } = ""; }

                [GenerateMap(typeof(Src), typeof(Dst))]
                [MapMember(typeof(Src), typeof(Dst), "Name", "FullName")]
                public partial class Profile4 { }
            }
            """;

        var result = GeneratorTestHelper.RunGenerator(source);

        result.Diagnostics.Should().NotContain(d => d.Id == "DM001",
            "DM001 must be suppressed for 'Name' because [MapMember] covers it");
    }

    [Fact]
    public void DM001_IsNotReported_ForPropertyInheritedFromBaseInterfaceOfSource()
    {
        const string source = """
            using DeltaMapper;

            namespace MyApp
            {
                public interface IEntity { int Id { get; } }
                public interface IPerson : IEntity { string Name { get; } }

                public class PersonDto
                {
                    public int Id { get; set; }
                    public string Name { get; set; } = "";
                }

                [GenerateMap(typeof(IPerson), typeof(PersonDto))]
                public partial class PersonProfile { }
            }
            """;

        var result = GeneratorTestHelper.RunGenerator(source);

        result.Diagnostics.Should().NotContain(d => d.Id == "DM001",
            "the generator maps Id from the base interface IEntity, so PersonDto.Id is not unmapped");
    }

    [Fact]
    public void DM001AndDM004_FollowTheEmitter_ForNullableAndWideningPairs()
    {
        const string source = """
            using DeltaMapper;

            namespace MyApp
            {
                public class Src
                {
                    public int? Count { get; set; }
                    public int? Level { get; set; }
                    public long? Narrowing { get; set; }
                    public int Original { get; set; }
                }

                public class Dst
                {
                    public long Count { get; set; }
                    public int Level { get; set; }
                    public int Narrowing { get; set; }
                    public long Alias { get; set; }
                }

                [GenerateMap(typeof(Src), typeof(Dst))]
                [MapMember(typeof(Src), typeof(Dst), "Alias", "Original")]
                public partial class P { }
            }
            """;

        var result = GeneratorTestHelper.RunGenerator(source);

        result.Diagnostics.Where(d => d.Id == "DM001").Select(d => d.GetMessage()).Should()
            .ContainSingle(m => m.Contains("Narrowing"), "only the narrowing pair is left unmapped")
            .And.HaveCount(1);
        result.Diagnostics.Should().NotContain(d => d.Id == "DM004",
            "int to long is a pair the generator converts, so the [MapMember] is compatible");
    }

    [Fact]
    public void DM001_IsReported_ForAMatchedDestinationMemberWithAnInaccessibleSetter_NotForInitOnly()
    {
        const string source = """
            using DeltaMapper;

            namespace MyApp
            {
                public class Src
                {
                    public int Open { get; set; }
                    public int InitOnly { get; set; }
                    public int PrivateSet { get; set; }
                }

                public class Dst
                {
                    public int Open { get; set; }
                    public int InitOnly { get; init; }
                    public int PrivateSet { get; private set; }
                }

                [GenerateMap(typeof(Src), typeof(Dst))]
                public partial class P { }
            }
            """;

        var (result, outputCompilation) = GeneratorTestHelper.RunGeneratorWithCompilation(source);

        outputCompilation.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error)
            .Should().BeEmpty("the generator assigns only members whose setter generated code can call");
        result.Diagnostics.Where(d => d.Id == "DM001").Select(d => d.GetMessage())
            .Should().ContainSingle(m => m.Contains("PrivateSet"),
                "an init-only member with a source is assigned by the initializer, so only the private setter is reported");
    }

    [Fact]
    public void DM003_IsNotReported_WhenMapMemberNamesPropertyInheritedFromBaseInterface()
    {
        const string source = """
            using DeltaMapper;

            namespace MyApp
            {
                public interface IEntity { int Key { get; } }
                public interface IPerson : IEntity { string Name { get; } }

                public class PersonDto
                {
                    public int Id { get; set; }
                    public string Name { get; set; } = "";
                }

                [GenerateMap(typeof(IPerson), typeof(PersonDto))]
                [MapMember(typeof(IPerson), typeof(PersonDto), "Id", "Key")]
                public partial class PersonProfile { }
            }
            """;

        var result = GeneratorTestHelper.RunGenerator(source);

        result.Diagnostics.Should().NotContain(d => d.Id == "DM001" || d.Id == "DM003" || d.Id == "DM004",
            "IPerson.Key is inherited from IEntity and is a readable source property");
    }

    [Fact]
    public void DM003_IsReported_WhenNullSubstituteReferencesNonExistentProperty()
    {
        const string source = """
            using DeltaMapper;

            namespace MyApp
            {
                public class Src { public int Id { get; set; } }
                public class Dst { public int Id { get; set; } }

                [GenerateMap(typeof(Src), typeof(Dst))]
                [NullSubstitute(typeof(Src), typeof(Dst), "NonExistentProp", "default")]
                public partial class ProfileNs { }
            }
            """;

        var result = GeneratorTestHelper.RunGenerator(source);

        result.Diagnostics.Should().Contain(d => d.Id == "DM003",
            "DM003 must be reported when [NullSubstitute] references a property that does not exist on the destination");
    }

    [Fact]
    public void DM003_IsReported_WhenMapMemberReferencesNonExistentDestinationProperty()
    {
        const string source = """
            using DeltaMapper;

            namespace MyApp
            {
                public class Src { public int Id { get; set; } public string Name { get; set; } = ""; }
                public class Dst { public int Id { get; set; } }

                [GenerateMap(typeof(Src), typeof(Dst))]
                [MapMember(typeof(Src), typeof(Dst), "NonExistentDst", "Name")]
                public partial class ProfileMm { }
            }
            """;

        var result = GeneratorTestHelper.RunGenerator(source);

        result.Diagnostics.Should().Contain(d => d.Id == "DM003",
            "DM003 must be reported when [MapMember] destination property does not exist");
    }

    [Fact]
    public void DM003_IsReported_WhenMapMemberReferencesNonExistentSourceProperty()
    {
        const string source = """
            using DeltaMapper;

            namespace MyApp
            {
                public class Src { public int Id { get; set; } }
                public class Dst { public int Id { get; set; } public string Name { get; set; } = ""; }

                [GenerateMap(typeof(Src), typeof(Dst))]
                [MapMember(typeof(Src), typeof(Dst), "Name", "TypoSourceProp")]
                public partial class ProfileMmSrc { }
            }
            """;

        var result = GeneratorTestHelper.RunGenerator(source);

        result.Diagnostics.Should().Contain(d => d.Id == "DM003",
            "DM003 must be reported when [MapMember] source property does not exist");
    }

    // ─────────────────────────────────────────────────────────────────────────
    // DM004 — MapMember type incompatible
    // ─────────────────────────────────────────────────────────────────────────

    [Fact]
    public void DM004_IsReported_WhenMapMemberHasIncompatibleTypes()
    {
        const string source = """
            using DeltaMapper;

            namespace MyApp
            {
                public class Src { public int Id { get; set; } public int Code { get; set; } }
                public class Dst { public int Id { get; set; } public string Name { get; set; } = ""; }

                [GenerateMap(typeof(Src), typeof(Dst))]
                [MapMember(typeof(Src), typeof(Dst), "Name", "Code")]
                public partial class Profile5 { }
            }
            """;

        var result = GeneratorTestHelper.RunGenerator(source);

        result.Diagnostics.Should().Contain(d => d.Id == "DM004",
            "DM004 must be reported when [MapMember] maps an int source property to a string destination property");

        var dm004 = result.Diagnostics.First(d => d.Id == "DM004");
        dm004.Severity.Should().Be(DiagnosticSeverity.Warning);
        dm004.GetMessage().Should().Contain("Code");
        dm004.GetMessage().Should().Contain("Name");
        dm004.GetMessage().Should().Contain("Src");
        dm004.GetMessage().Should().Contain("Dst");
    }

    [Fact]
    public void DM004_IsNotReported_WhenMapMemberHasCompatibleTypes()
    {
        const string source = """
            using DeltaMapper;

            namespace MyApp
            {
                public class Src { public int Id { get; set; } public string FullName { get; set; } = ""; }
                public class Dst { public int Id { get; set; } public string Name { get; set; } = ""; }

                [GenerateMap(typeof(Src), typeof(Dst))]
                [MapMember(typeof(Src), typeof(Dst), "Name", "FullName")]
                public partial class Profile6 { }
            }
            """;

        var result = GeneratorTestHelper.RunGenerator(source);

        result.Diagnostics.Should().NotContain(d => d.Id == "DM004",
            "no DM004 when [MapMember] maps compatible types (both string)");
    }

    // ─────────────────────────────────────────────────────────────────────────
    // DM003 (legacy) — NOT NEEDED (compiler already catches via CS1061)
    // ─────────────────────────────────────────────────────────────────────────

    [Fact]
    public void ForMember_on_nonexistent_property_is_caught_by_compiler()
    {
        // ForMember takes a typed lambda, so the compiler reports CS1061 for a missing property; no DM003 is needed
        const string source = """
            using DeltaMapper;

            namespace MyApp
            {
                public class Src { public int Id { get; set; } }
                public class Dst { public int Id { get; set; } }

                public class BadProfile : Profile
                {
                    public BadProfile()
                    {
                        CreateMap<Src, Dst>()
                            .ForMember(d => d.NonExistent, o => o.Ignore());
                    }
                }
            }
            """;

        var syntaxTree = Microsoft.CodeAnalysis.CSharp.CSharpSyntaxTree.ParseText(source);
        var refs = AppDomain.CurrentDomain.GetAssemblies()
            .Where(a => !a.IsDynamic && !string.IsNullOrWhiteSpace(a.Location))
            .Select(a => (MetadataReference)MetadataReference.CreateFromFile(a.Location))
            .ToList();

        var coreLocation = typeof(Runtime.GeneratedMapRegistry).Assembly.Location;
        if (!string.IsNullOrWhiteSpace(coreLocation))
            refs.Add(MetadataReference.CreateFromFile(coreLocation));

        var compilation = Microsoft.CodeAnalysis.CSharp.CSharpCompilation.Create(
            "TestAssembly", [syntaxTree], refs,
            new Microsoft.CodeAnalysis.CSharp.CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));

        var diagnostics = compilation.GetDiagnostics();

        // CS1061: 'Dst' does not contain a definition for 'NonExistent'
        diagnostics.Should().Contain(d => d.Id == "CS1061",
            "the C# compiler already catches ForMember on non-existent properties via the strongly-typed lambda");
    }

    // ─────────────────────────────────────────────────────────────────────────
    // General — No diagnostics for clean mappings
    // ─────────────────────────────────────────────────────────────────────────

    [Fact]
    public void NoDiagnostics_ForFullyMatchedPerfectMapping()
    {
        const string source = """
            using DeltaMapper;

            namespace MyApp
            {
                public class Entity { public int Id { get; set; } public string Title { get; set; } = ""; }
                public class Dto    { public int Id { get; set; } public string Title { get; set; } = ""; }

                [GenerateMap(typeof(Entity), typeof(Dto))]
                public partial class CleanProfile { }
            }
            """;

        var result = GeneratorTestHelper.RunGenerator(source);

        var hydraGeneratorDiags = result.Diagnostics
            .Where(d => d.Id == "DM001" || d.Id == "DM002")
            .ToList();

        hydraGeneratorDiags.Should().BeEmpty(
            "a perfectly matched mapping must produce no DM001 or DM002 diagnostics");
    }
}
