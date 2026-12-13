using DeltaMapper.SourceGen.Tests.Helpers;
using FluentAssertions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Xunit;

namespace DeltaMapper.SourceGen.Tests;

/// <summary>A consumer that requires XML docs on public types still builds cleanly with the generator on.</summary>
public class GeneratedDocumentationTests
{
    private const string Profile = """
        using DeltaMapper;

        namespace MyApp
        {
            /// <summary>A source.</summary>
            public class Src
            {
                /// <summary>An id.</summary>
                public int Id { get; set; }
            }

            /// <summary>A destination.</summary>
            public class Dst
            {
                /// <summary>An id.</summary>
                public int Id { get; set; }
            }

            /// <summary>The profile.</summary>
            [GenerateMap(typeof(Src), typeof(Dst))]
            [IgnoreMember(typeof(Src), typeof(Dst), "Id")]
            [MapMember(typeof(Src), typeof(Dst), "Id", "Id")]
            [NullSubstitute(typeof(Src), typeof(Dst), "Id", 0)]
            public partial class P { }

            public class UndocumentedControl { }
        }
        """;

    [Fact]
    public void GeneratedCode_RaisesNoCS1591_WhereAnUndocumentedPublicTypeOfTheConsumerDoes()
    {
        var diagnostics = GeneratorTestHelper.CompileDiagnostics(
            Profile, new CSharpParseOptions(documentationMode: DocumentationMode.Diagnose));

        var missingDocs = diagnostics.Where(d => d.Id == "CS1591").ToList();
        missingDocs.Where(d => !d.IsInGeneratedCode()).Should().ContainSingle(
            "the harness must report a missing doc, or a clean result for generated code proves nothing");
        missingDocs.Where(d => d.IsInGeneratedCode()).Select(d => d.GetMessage()).Should().BeEmpty();
    }

    private const string GenericProfile = """
        using DeltaMapper;

        namespace MyApp
        {
            /// <summary>A source holder.</summary>
            public class G<T>
            {
                /// <summary>A value.</summary>
                public T Value { get; set; } = default!;
            }

            /// <summary>A destination holder.</summary>
            public class H<T>
            {
                /// <summary>A value.</summary>
                public T Value { get; set; } = default!;
            }

            /// <summary>An argument.</summary>
            public class Item { }

            /// <summary>The profile.</summary>
            [GenerateMap(typeof(G<Item>), typeof(H<Item>))]
            public partial class P { }

            public class UndocumentedControl { }
        }
        """;

    [Fact]
    public void GeneratedCode_RaisesNoDocumentationWarning_ForAGenericPair()
    {
        var diagnostics = GeneratorTestHelper.CompileDiagnostics(
            GenericProfile, new CSharpParseOptions(documentationMode: DocumentationMode.Diagnose));

        diagnostics.Where(d => d.Id == "CS1591" && !d.IsInGeneratedCode()).Should().ContainSingle(
            "the harness must report a missing doc, or a clean result for generated code proves nothing");
        diagnostics.Where(d => d.IsInGeneratedCode() && d.Severity >= DiagnosticSeverity.Warning)
            .Select(d => d.ToString()).Should().BeEmpty();
    }
}
