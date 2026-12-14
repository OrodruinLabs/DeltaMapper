using DeltaMapper.SourceGen.Tests.Helpers;
using FluentAssertions;
using Microsoft.CodeAnalysis;
using Xunit;

namespace DeltaMapper.SourceGen.Tests;

/// <summary>An edit that changes no generated file leaves the pipeline cached, and one that does regenerates.</summary>
public class GeneratorIncrementalityTests
{
    private const int DtoTree = 0;
    private const int UnrelatedTree = 2;

    private static readonly IncrementalStepRunReason[] ReusedReasons =
        [IncrementalStepRunReason.Unchanged, IncrementalStepRunReason.Cached];

    private static string Dtos(string mappedName = "Name", string unmappedName = "Internal") => $$"""
        namespace MyApp
        {
            public class Person { public int Id { get; set; } public string {{mappedName}} { get; set; } = ""; public int {{unmappedName}} { get; set; } }
            public class PersonDto { public int Id { get; set; } public string {{mappedName}} { get; set; } = ""; }
        }
        """;

    private const string Profile = """
        using DeltaMapper;

        namespace MyApp
        {
            [GenerateMap(typeof(Person), typeof(PersonDto))]
            public partial class Profile { }
        }
        """;

    private static string Unrelated(string body) => $$"""
        namespace MyApp
        {
            public static class Unrelated { public static int Value() => {{body}}; }
        }
        """;

    private const string ReportingTypes = """
        namespace MyApp
        {
            public class Person { public int Id { get; set; } }
            public class PersonDto { public int Id { get; set; } public string Other { get; set; } = ""; }

            public class Tag { }
            public class Order { public int Id { get; set; } public Tag Label { get; set; } = new(); }
            public class OrderDto { public int Id { get; set; } public decimal Balance { get; set; } }

            public class Parcel { public int Id { get; set; } }
            public class ParcelDto { public int Id { get; set; } public required string Extra { get; set; } }
        }
        """;

    private const string UnmappedProfile = """
        [GenerateMap(typeof(Person), typeof(PersonDto))]
        public partial class UnmappedProfile { }
        """;

    private const string IncompatibleProfile = """
        [GenerateMap(typeof(Order), typeof(OrderDto))]
        [MapMember(typeof(Order), typeof(OrderDto), "Balance", "Label")]
        public partial class IncompatibleProfile { }
        """;

    private const string UnconstructibleProfile = """
        [GenerateMap(typeof(Parcel), typeof(ParcelDto))]
        public partial class UnconstructibleProfile { }
        """;

    private static string ProfilesNamespace(params string[] profiles) => $$"""
        using DeltaMapper;

        namespace MyApp
        {
        {{string.Join("\n", profiles)}}
        }
        """;

    private static IncrementalGeneratorRun Project()
        => new(Dtos(), Profile, Unrelated("1"));

    private static IncrementalGeneratorRun ReportingProject(params string[] profiles)
        => new(ReportingTypes, ProfilesNamespace(profiles), Unrelated("1"));

    [Fact]
    public void An_edit_to_an_unrelated_file_leaves_the_profile_output_and_the_sources_reused()
    {
        var run = Project();
        run.Run();

        run.Edit(UnrelatedTree, Unrelated("2"));
        var result = run.Run();

        IncrementalGeneratorRun.Reasons(result, TrackingNames.ProfileOutput).Should().OnlyContain(r => ReusedReasons.Contains(r));
        IncrementalGeneratorRun.Reasons(result, TrackingNames.GeneratedSources).Should().OnlyContain(r => r == IncrementalStepRunReason.Cached);
    }

    [Fact]
    public void Renaming_a_member_the_map_does_not_use_leaves_the_sources_unchanged()
    {
        var run = Project();
        var first = run.Run();

        run.Edit(DtoTree, Dtos(unmappedName: "Renamed"));
        var second = run.Run();

        second.GeneratedSources.Select(s => s.SourceText.ToString())
            .Should().Equal(first.GeneratedSources.Select(s => s.SourceText.ToString()));
        IncrementalGeneratorRun.Reasons(second, TrackingNames.ProfileOutput).Should().OnlyContain(r => ReusedReasons.Contains(r));
        IncrementalGeneratorRun.Reasons(second, TrackingNames.GeneratedSources).Should().OnlyContain(r => r == IncrementalStepRunReason.Cached);
    }

    [Fact]
    public void Renaming_a_mapped_property_regenerates_the_file_with_the_new_name()
    {
        var run = Project();
        var first = run.Run();

        run.Edit(DtoTree, Dtos(mappedName: "Title"));
        var second = run.Run();

        var before = ProfileSources(first);
        var after = ProfileSources(second);
        before.Should().Contain("Name").And.NotContain("Title");
        after.Should().Contain("Title").And.NotContain("Name");
        IncrementalGeneratorRun.Reasons(second, TrackingNames.ProfileOutput).Should().Contain(IncrementalStepRunReason.Modified);
        IncrementalGeneratorRun.Reasons(second, TrackingNames.GeneratedSources).Should().Contain(IncrementalStepRunReason.Modified);
    }

    [Theory]
    [InlineData("DM001", UnmappedProfile)]
    [InlineData("DM004", IncompatibleProfile)]
    [InlineData("DM005", UnconstructibleProfile)]
    public void An_edit_to_an_unrelated_file_leaves_the_diagnostics_of_a_reporting_profile_reused(string diagnosticId, string profile)
    {
        var run = ReportingProject(profile);
        var first = run.Run();

        run.Edit(UnrelatedTree, Unrelated("2"));
        var second = run.Run();

        first.Diagnostics.Select(d => d.Id).Should().Contain(diagnosticId);
        second.Diagnostics.Select(d => d.GetMessage()).Should().Equal(first.Diagnostics.Select(d => d.GetMessage()));
        IncrementalGeneratorRun.Reasons(second, TrackingNames.ProfileOutput).Should().OnlyContain(r => ReusedReasons.Contains(r));
        IncrementalGeneratorRun.Reasons(second, TrackingNames.Diagnostics).Should().OnlyContain(r => ReusedReasons.Contains(r));
    }

    [Theory]
    [InlineData(TrackingNames.ProfileOutput)]
    [InlineData(TrackingNames.Diagnostics)]
    [InlineData(TrackingNames.GeneratedSources)]
    public void A_tracked_step_output_holds_no_compilation_and_no_symbol(string stepName)
    {
        var result = ReportingProject(UnmappedProfile, IncompatibleProfile, UnconstructibleProfile).Run();

        IncrementalGeneratorRun.RoslynObjectsHeldBy(result, stepName).Should().BeEmpty();
    }

    private static string ProfileSources(GeneratorRunResult result)
        => string.Join("\n", result.GeneratedSources.Where(s => s.HintName.StartsWith("MyApp.Profile-", StringComparison.Ordinal)).Select(s => s.SourceText.ToString()));
}
