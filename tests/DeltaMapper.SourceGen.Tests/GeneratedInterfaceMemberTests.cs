using DeltaMapper.SourceGen.Tests.Helpers;
using FluentAssertions;
using Xunit;

namespace DeltaMapper.SourceGen.Tests;

/// <summary>A generated map leaves a member declared as an interface unset; only the runtime map fills it.</summary>
public class GeneratedInterfaceMemberTests
{
    private const string InterfaceMemberSource = """
        using DeltaMapper;

        namespace MyApp
        {
            public interface IPlace { string City { get; } }
            public class Place : IPlace { public string City { get; set; } = ""; }
            public class PlaceDto { public string City { get; set; } = ""; }
            public class Visit { public IPlace Place { get; set; } = new Place(); }
            public class VisitDto { public PlaceDto? Place { get; set; } }

            [GenerateMap(typeof(Place), typeof(PlaceDto))]
            [GenerateMap(typeof(Visit), typeof(VisitDto))]
            public partial class P { }

            public static class Probe
            {
                public static bool PlaceIsLeftUnset() => P.MapVisitToVisitDto(new Visit { Place = new Place { City = "Lima" } }).Place is null;
            }
        }
        """;

    [Fact]
    public void AMemberDeclaredAsAnInterface_IsLeftUnsetByTheGeneratedMap()
    {
        var assembly = GeneratorTestHelper.CompileAndLoad(InterfaceMemberSource);

        assembly.Call<bool>("MyApp.Probe", "PlaceIsLeftUnset").Should().BeTrue();
    }
}
