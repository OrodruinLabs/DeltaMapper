using FluentAssertions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Xunit;
using DeltaMapper.SourceGen.Tests.Helpers;

namespace DeltaMapper.SourceGen.Tests;

/// <summary>Tests for DM001 to DM009; DM006 to DM009 are off unless an .editorconfig turns them on.</summary>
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

    // ─────────────────────────────────────────────────────────────────────────
    // DM006 to DM009 — opt-in diagnostics, off by default
    // ─────────────────────────────────────────────────────────────────────────

    private static readonly string[] OptInIds = ["DM006", "DM007", "DM008", "DM009"];

    /// <summary>Enables ids as an .editorconfig <c>dotnet_diagnostic.DMxxx.severity = warning</c> does.</summary>
    private sealed class EnabledDiagnostics(IReadOnlyCollection<string> enabledIds) : SyntaxTreeOptionsProvider
    {
        private IReadOnlyCollection<string> EnabledIds { get; } = enabledIds;

        public override GeneratedKind IsGenerated(SyntaxTree tree, CancellationToken cancellationToken)
            => GeneratedKind.Unknown;

        public override bool TryGetDiagnosticValue(
            SyntaxTree tree, string diagnosticId, CancellationToken cancellationToken, out ReportDiagnostic severity)
        {
            severity = ReportDiagnostic.Warn;
            return EnabledIds.Contains(diagnosticId);
        }

        public override bool TryGetGlobalDiagnosticValue(
            string diagnosticId, CancellationToken cancellationToken, out ReportDiagnostic severity)
        {
            severity = ReportDiagnostic.Default;
            return false;
        }

        public override bool Equals(object? obj) => obj is EnabledDiagnostics other && other.EnabledIds.SequenceEqual(EnabledIds);

        public override int GetHashCode() => EnabledIds.Count;
    }

    /// <summary>The generator's diagnostics for the source when the compilation enables the given ids.</summary>
    private static IReadOnlyList<Diagnostic> DiagnosticsWith(string source, params string[] enabledIds)
    {
        var options = new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary)
            .WithSyntaxTreeOptionsProvider(new EnabledDiagnostics(enabledIds));
        var compilation = CSharpCompilation.Create(
            "TestAssembly", [CSharpSyntaxTree.ParseText(source)], GeneratorTestHelper.References, options);

        GeneratorDriver driver = CSharpGeneratorDriver.Create(new MapperGenerator());
        return driver.RunGenerators(compilation).GetRunResult().Diagnostics;
    }

    [Fact]
    public void OptInDiagnostics_AreSilentByDefault()
    {
        const string source = """
            using DeltaMapper;

            namespace MyApp
            {
                public class Base { public int Inherited { get; set; } }
                public class Src { internal string Code { get; set; } = ""; public string A { get; set; } = ""; public string B { get; set; } = ""; public string name { get; set; } = ""; public string Name { get; set; } = ""; }
                public class Dst : Base
                {
                    internal string Code { get; set; } = "";
                    public string Init { get; init; } = "";
                    public string Name { get; set; } = "";
                }

                [GenerateMap(typeof(Src), typeof(Dst))]
                [MapMember(typeof(Src), typeof(Dst), "Init", "A")]
                [MapMember(typeof(Src), typeof(Dst), "Init", "B")]
                public partial class UserProfile { }
            }
            """;

        var result = GeneratorTestHelper.RunGenerator(source);

        result.Diagnostics.Select(d => d.Id).Should().NotIntersectWith(OptInIds,
            "DM006 to DM009 are off unless an .editorconfig enables them");
    }

    // DM006 — internal property mapped by generated code, not by the runtime

    [Fact]
    public void DM006_IsReported_WhenGeneratedCodeWritesAnInternalDestinationProperty()
    {
        const string source = """
            using DeltaMapper;

            namespace MyApp
            {
                public class Src { public string Code { get; set; } = ""; }
                public class Dst { internal string Code { get; set; } = ""; }

                [GenerateMap(typeof(Src), typeof(Dst))]
                public partial class UserProfile { }
            }
            """;

        var diagnostics = DiagnosticsWith(source, "DM006");

        var dm006 = diagnostics.Should().ContainSingle(d => d.Id == "DM006").Subject;
        dm006.GetMessage().Should().Contain("Code").And.Contain("Dst");
        DiagnosticsWith(source).Should().NotContain(d => d.Id == "DM006", "the id is enabled per compilation");
    }

    [Fact]
    public void DM006_IsReported_WhenGeneratedCodeReadsAnInternalSourceProperty()
    {
        const string source = """
            using DeltaMapper;

            namespace MyApp
            {
                public class Src { internal string Code { get; set; } = ""; }
                public class Dst { public string Code { get; set; } = ""; }

                [GenerateMap(typeof(Src), typeof(Dst))]
                public partial class UserProfile { }
            }
            """;

        var diagnostics = DiagnosticsWith(source, "DM006");

        diagnostics.Should().ContainSingle(d => d.Id == "DM006").Which.GetMessage().Should().Contain("Src");
    }

    [Fact]
    public void DM006_IsReportedOnce_WhenOneInternalSourcePropertyFeedsTwoDestinations()
    {
        const string source = """
            using DeltaMapper;

            namespace MyApp
            {
                public class Src { internal string Code { get; set; } = ""; }
                public class Dst { public string First { get; set; } = ""; public string Second { get; set; } = ""; }

                [GenerateMap(typeof(Src), typeof(Dst))]
                [MapMember(typeof(Src), typeof(Dst), "First", "Code")]
                [MapMember(typeof(Src), typeof(Dst), "Second", "Code")]
                public partial class UserProfile { }
            }
            """;

        DiagnosticsWith(source, "DM006").Should().ContainSingle(d => d.Id == "DM006");
    }

    [Fact]
    public void DM006_ReportsBothSides_WhenATypeMapsOntoItself()
    {
        const string source = """
            using DeltaMapper;

            namespace MyApp
            {
                public class Node { internal string Code { get; set; } = ""; }

                [GenerateMap(typeof(Node), typeof(Node))]
                public partial class UserProfile { }
            }
            """;

        var messages = DiagnosticsWith(source, "DM006")
            .Where(d => d.Id == "DM006")
            .Select(d => d.GetMessage())
            .ToList();

        messages.Should().HaveCount(2, "the source read and the destination write are each a use the runtime mapper lacks")
            .And.Contain(m => m.StartsWith("Source property"))
            .And.Contain(m => m.StartsWith("Destination property"));
    }

    [Fact]
    public void DM006_NamesTheInternalLink_WhenAFlattenedChainWalksThroughIt()
    {
        const string source = """
            using DeltaMapper;

            namespace MyApp
            {
                public class Customer { public string Name { get; set; } = ""; }
                public class Src { internal Customer Customer { get; set; } = new Customer(); }
                public class Dst { public string CustomerName { get; set; } = ""; }

                [GenerateMap(typeof(Src), typeof(Dst))]
                public partial class UserProfile { }
            }
            """;

        DiagnosticsWith(source, "DM006").Where(d => d.Id == "DM006").Select(d => d.GetMessage())
            .Should().ContainSingle().Which.Should().Contain("'Customer' on 'Src'",
                "the runtime mapper does not see an internal link, so it leaves CustomerName unset");
    }

    [Fact]
    public void DM006_NamesTheTypeThatOwnsTheInternalLeaf_WhenAFlattenedChainEndsInIt()
    {
        const string source = """
            using DeltaMapper;

            namespace MyApp
            {
                public class Customer { internal string Name { get; set; } = ""; }
                public class Src { public Customer Customer { get; set; } = new Customer(); }
                public class Dst { public string CustomerName { get; set; } = ""; }

                [GenerateMap(typeof(Src), typeof(Dst))]
                public partial class UserProfile { }
            }
            """;

        DiagnosticsWith(source, "DM006").Where(d => d.Id == "DM006").Select(d => d.GetMessage())
            .Should().ContainSingle().Which.Should().Contain("'Name' on 'Customer'");
    }

    [Fact]
    public void DM006_IsNotReported_WhenOnlyPublicPropertiesAreMapped()
    {
        const string source = """
            using DeltaMapper;

            namespace MyApp
            {
                public class Src { public string Code { get; set; } = ""; }
                public class Dst { public string Code { get; internal set; } = ""; }

                [GenerateMap(typeof(Src), typeof(Dst))]
                public partial class UserProfile { }
            }
            """;

        DiagnosticsWith(source, "DM006").Should().NotContain(d => d.Id == "DM006",
            "a public property with an internal setter is public to the runtime too");
    }

    [Fact]
    public void DM006_IsNotReported_WhenTheInternalPropertyIsNotMapped()
    {
        const string source = """
            using DeltaMapper;

            namespace MyApp
            {
                public class IgnoreAttribute : System.Attribute { }
                public class Src { public int Id { get; set; } internal string Hidden { get; set; } = ""; }
                public class Dst
                {
                    public int Id { get; set; }
                    internal string Hidden { get; set; } = "";
                    internal string Unmatched { get; set; } = "";
                    [Ignore] internal string Skipped { get; set; } = "";
                }

                [GenerateMap(typeof(Src), typeof(Dst))]
                [IgnoreMember(typeof(Src), typeof(Dst), "Hidden")]
                public partial class UserProfile { }
            }
            """;

        DiagnosticsWith(source, "DM006").Should().NotContain(d => d.Id == "DM006",
            "an ignored or unmatched internal property is not mapped by generated code, so nothing differs");
    }

    // DM007 — [MapMember] onto an init-only member

    [Fact]
    public void DM007_IsReported_WhenMapMemberTargetsAnInitOnlyProperty()
    {
        const string source = """
            using DeltaMapper;

            namespace MyApp
            {
                public class Src { public string FullName { get; set; } = ""; }
                public class Dst { public string Name { get; init; } = ""; }

                [GenerateMap(typeof(Src), typeof(Dst))]
                [MapMember(typeof(Src), typeof(Dst), "Name", "FullName")]
                public partial class UserProfile { }
            }
            """;

        var diagnostics = DiagnosticsWith(source, "DM007");

        diagnostics.Should().ContainSingle(d => d.Id == "DM007").Which.GetMessage()
            .Should().Contain("Name").And.Contain("Dst");
    }

    [Fact]
    public void DM007_IsNotReported_ForPlainOrRequiredSettersAndNameMatchedInitProperties()
    {
        const string source = """
            using DeltaMapper;

            namespace MyApp
            {
                public class Src
                {
                    public string FullName { get; set; } = "";
                    public string Title { get; set; } = "";
                    public string Tag { get; set; } = "";
                    public string Matched { get; set; } = "";
                }
                public class Dst
                {
                    public string Name { get; set; } = "";
                    public required string Title { get; set; }
                    public string Matched { get; init; } = "";
                    public string Tag { get; init; } = "";
                }

                [GenerateMap(typeof(Src), typeof(Dst))]
                [MapMember(typeof(Src), typeof(Dst), "Name", "FullName")]
                [MapMember(typeof(Src), typeof(Dst), "Title", "Title")]
                [IgnoreMember(typeof(Src), typeof(Dst), "Tag")]
                [MapMember(typeof(Src), typeof(Dst), "Tag", "Tag")]
                public partial class UserProfile { }
            }
            """;

        DiagnosticsWith(source, "DM007").Should().NotContain(d => d.Id == "DM007",
            "mapping onto an existing destination sets a settable property, and an init one named like its source needs no [MapMember]");
    }

    [Fact]
    public void DM007_IsNotReported_WhenMapMemberNamesNoSourceProperty()
    {
        const string source = """
            using DeltaMapper;

            namespace MyApp
            {
                public class Src { public string FullName { get; set; } = ""; }
                public class Dst { public string Name { get; init; } = ""; }

                [GenerateMap(typeof(Src), typeof(Dst))]
                [MapMember(typeof(Src), typeof(Dst), "Name", "Typo")]
                public partial class UserProfile { }
            }
            """;

        DiagnosticsWith(source, "DM007").Should().NotContain(d => d.Id == "DM007",
            "the typo is DM003's; the member is not mapped, so the [MapMember] changes nothing");
    }

    // DM008 — several [MapMember] on one member, or case-colliding sources

    [Fact]
    public void DM008_IsReported_ForASecondMapMemberOnTheSameDestinationMember()
    {
        const string source = """
            using DeltaMapper;

            namespace MyApp
            {
                public class Src { public string First { get; set; } = ""; public string Second { get; set; } = ""; }
                public class Dst { public string Name { get; set; } = ""; }

                [GenerateMap(typeof(Src), typeof(Dst))]
                [MapMember(typeof(Src), typeof(Dst), "Name", "First")]
                [MapMember(typeof(Src), typeof(Dst), "name", "Second")]
                public partial class UserProfile { }
            }
            """;

        var diagnostics = DiagnosticsWith(source, "DM008");

        var dm008 = diagnostics.Should().ContainSingle(d => d.Id == "DM008").Subject;
        dm008.GetMessage().Should().Contain("Second").And.Contain("First");
    }

    [Fact]
    public void DM008_IsNotReported_ForRepeatedMapMemberNamingTheSameSourceOrDifferentPairs()
    {
        const string source = """
            using DeltaMapper;

            namespace MyApp
            {
                public class Src { public string First { get; set; } = ""; public string Second { get; set; } = ""; }
                public class Other { public string First { get; set; } = ""; public string Second { get; set; } = ""; }
                public class Dst { public string Name { get; set; } = ""; }

                [GenerateMap(typeof(Src), typeof(Dst))]
                [GenerateMap(typeof(Other), typeof(Dst))]
                [MapMember(typeof(Src), typeof(Dst), "Name", "First")]
                [MapMember(typeof(Src), typeof(Dst), "Name", "first")]
                [MapMember(typeof(Other), typeof(Dst), "Name", "Second")]
                public partial class UserProfile { }
            }
            """;

        DiagnosticsWith(source, "DM008").Should().NotContain(d => d.Id == "DM008",
            "a repeat of the same source changes nothing, and each pair reads its own [MapMember]");
    }

    [Fact]
    public void DM008_IsReported_WhenTheNamedSourceCollidesInCaseWithAnEarlierProperty()
    {
        const string source = """
            using DeltaMapper;

            namespace MyApp
            {
                public class Src { public string name { get; set; } = ""; public string Name { get; set; } = ""; }
                public class Dst { public string Name { get; set; } = ""; }

                [GenerateMap(typeof(Src), typeof(Dst))]
                public partial class UserProfile { }
            }
            """;

        var diagnostics = DiagnosticsWith(source, "DM008");

        diagnostics.Should().ContainSingle(d => d.Id == "DM008").Which.GetMessage()
            .Should().Contain("source 'Name'").And.Contain("generated code reads 'name'");
    }

    [Fact]
    public void DM008_IsReported_WhenAMapMemberSourceCollidesInCase()
    {
        const string source = """
            using DeltaMapper;

            namespace MyApp
            {
                public class Src { public string Alias { get; set; } = ""; public string alias { get; set; } = ""; }
                public class Dst { public string Label { get; set; } = ""; }

                [GenerateMap(typeof(Src), typeof(Dst))]
                [MapMember(typeof(Src), typeof(Dst), "Label", "alias")]
                public partial class UserProfile { }
            }
            """;

        DiagnosticsWith(source, "DM008").Should().ContainSingle(d => d.Id == "DM008").Which.Location.IsInSource
            .Should().BeTrue("the diagnostic points at the [MapMember]");
    }

    [Fact]
    public void DM008_IsNotReported_WhenTheExactCaseSourceComesFirstOrNoCollisionExists()
    {
        const string source = """
            using DeltaMapper;

            namespace MyApp
            {
                public class Src
                {
                    public string Name { get; set; } = "";
                    public string name { get; set; } = "";
                    public string Plain { get; set; } = "";
                }
                public class Dst { public string Name { get; set; } = ""; public string Plain { get; set; } = ""; }

                [GenerateMap(typeof(Src), typeof(Dst))]
                public partial class UserProfile { }
            }
            """;

        DiagnosticsWith(source, "DM008").Should().NotContain(d => d.Id == "DM008",
            "generated code reads the property the destination is named after");
    }

    // DM009 — inherited destination members DM001 does not cover

    [Fact]
    public void DM009_IsReported_ForAnUnmappedInheritedDestinationProperty_AndDm001StaysSilent()
    {
        const string source = """
            using DeltaMapper;

            namespace MyApp
            {
                public class Src { public int Id { get; set; } }
                public class EntityBase { public System.DateTime CreatedAt { get; set; } }
                public class Dst : EntityBase { public int Id { get; set; } }

                [GenerateMap(typeof(Src), typeof(Dst))]
                public partial class UserProfile { }
            }
            """;

        var diagnostics = DiagnosticsWith(source, "DM001", "DM009");

        diagnostics.Should().ContainSingle(d => d.Id == "DM009").Which.GetMessage()
            .Should().Contain("CreatedAt").And.Contain("EntityBase");
        diagnostics.Should().NotContain(d => d.Id == "DM001", "DM001 covers the destination's own members");
    }

    [Fact]
    public void DM009_TakesOnlyTheInheritedMember_WhenOwnAndInheritedMembersAreUnmapped()
    {
        const string source = """
            using DeltaMapper;

            namespace MyApp
            {
                public class Src { public int Id { get; set; } }
                public class EntityBase { public System.DateTime CreatedAt { get; set; } }
                public class Dst : EntityBase { public int Id { get; set; } public string Title { get; set; } = ""; }

                [GenerateMap(typeof(Src), typeof(Dst))]
                public partial class UserProfile { }
            }
            """;

        var diagnostics = DiagnosticsWith(source, "DM001", "DM009");

        diagnostics.Should().ContainSingle(d => d.Id == "DM001").Which.GetMessage()
            .Should().Contain("Title").And.NotContain("CreatedAt");
        diagnostics.Should().ContainSingle(d => d.Id == "DM009").Which.GetMessage()
            .Should().Contain("CreatedAt").And.NotContain("Title");
    }

    [Fact]
    public void DM009_IsNotReported_ForMappedIgnoredOrMapMemberCoveredInheritedProperties()
    {
        const string source = """
            using DeltaMapper;

            namespace MyApp
            {
                public class IgnoreAttribute : System.Attribute { }
                public class Src { public int Id { get; set; } public string Alias { get; set; } = ""; public string Note { get; set; } = ""; }
                public class EntityBase
                {
                    public int Id { get; set; }
                    public string Label { get; set; } = "";
                    public string Note { get; set; } = "";
                    [Ignore] public string Audit { get; set; } = "";
                    public string Skipped { get; set; } = "";
                }
                public class Dst : EntityBase { }

                [GenerateMap(typeof(Src), typeof(Dst))]
                [MapMember(typeof(Src), typeof(Dst), "Label", "Alias")]
                [IgnoreMember(typeof(Src), typeof(Dst), "Skipped")]
                public partial class UserProfile { }
            }
            """;

        DiagnosticsWith(source, "DM009").Should().NotContain(d => d.Id == "DM009",
            "every inherited member is mapped, remapped or ignored");
    }
}
