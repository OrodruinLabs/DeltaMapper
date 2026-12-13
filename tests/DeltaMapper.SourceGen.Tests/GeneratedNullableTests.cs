using DeltaMapper.SourceGen.Tests.Helpers;
using FluentAssertions;
using Xunit;

namespace DeltaMapper.SourceGen.Tests;

/// <summary>A null source collection maps to a null destination collection, as it did in 1.2.0.</summary>
public class GeneratedNullableTests
{
    private const string CollectionSource = """
        #nullable enable
        using System.Collections.Generic;
        using DeltaMapper;

        namespace MyApp
        {
            public class ItemSource { public int Id { get; set; } }
            public class ItemDest { public int Id { get; set; } }

            public class Src
            {
                public List<ItemSource>? Items { get; set; }
                public List<int>? Numbers { get; set; }
                public ItemSource[]? Parts { get; set; }
            }

            public class Dst
            {
                public List<ItemDest> Items { get; set; } = new();
                public List<int> Numbers { get; set; } = new();
                public ItemDest[] Parts { get; set; } = new ItemDest[0];
            }

            [GenerateMap(typeof(ItemSource), typeof(ItemDest))]
            [GenerateMap(typeof(Src), typeof(Dst))]
            public partial class P { }

            public static class Probe
            {
                public static bool[] NullCollectionsMapToNull()
                {
                    var dst = P.MapSrcToDst(new Src());
                    return new[] { dst.Items is null, dst.Numbers is null, dst.Parts is null };
                }
            }
        }
        """;

    [Fact]
    public void ANullSourceCollection_MapsToANullDestinationCollection()
    {
        var assembly = GeneratorTestHelper.CompileAndLoad(CollectionSource);

        assembly.Call<bool[]>("MyApp.Probe", "NullCollectionsMapToNull").Should().Equal(true, true, true);
    }
}
