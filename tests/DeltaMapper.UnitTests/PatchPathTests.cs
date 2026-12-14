using FluentAssertions;
using Xunit;
using static DeltaMapper.UnitTests.PatchTestKit;

namespace DeltaMapper.UnitTests;

/// <summary>The path of a change is the same however deep and however mixed the segments above it.</summary>
public class PatchPathTests
{
    private const int ShallowDepth = 1_000;
    private const int DeepDepth = 2 * ShallowDepth;
    private const int StackForDeepPatch = 4 * SmallStack.OneMegabyte;
    private const double LinearGrowthCeiling = 3.0;

    public class Link { public int V { get; set; } public Link? Next { get; set; } }

    public class Tile { public string Name { get; set; } = ""; }

    public class Row { public Tile[,] Cells { get; set; } = new Tile[0, 0]; }

    public class Shelf { public Dictionary<string, List<Row>> Rows { get; set; } = new(); }

    public class Store { public Shelf Shelf { get; set; } = new(); }

    [Fact]
    public void Patch_ChangeBelowMemberDictionaryListAndArray_JoinsEverySegmentInOrder()
    {
        var diff = Patch(Stocked("new"), Stocked("old"));

        diff.Changes.Should().Equal(
            new PropertyChange("Shelf.Rows[a][1].Cells[1,0].Name", "old", "new", ChangeKind.Modified));
    }

    [Fact]
    public void Patch_DeepChainWithNoChange_AllocatesInProportionToItsDepth()
    {
        var shallow = BytesOfPatchingChains(ShallowDepth);
        var deep = BytesOfPatchingChains(DeepDepth);

        ((double)deep / shallow).Should().BeLessThan(
            LinearGrowthCeiling,
            "doubling the depth must grow the allocated bytes less than {0}-fold: no level builds its full path",
            LinearGrowthCeiling);
    }

    private static Store Stocked(string name) => new()
    {
        Shelf = new Shelf
        {
            Rows = new()
            {
                ["a"] =
                [
                    new Row(),
                    new Row { Cells = new[,] { { new Tile { Name = "x" } }, { new Tile { Name = name } } } },
                ],
            },
        },
    };

    /// <summary>Bytes one patch allocates on a thread of its own, measured after one warm-up patch.</summary>
    private static long BytesOfPatchingChains(int depth) => SmallStack.Run(
        () =>
        {
            var mapper = MapperConfiguration.Create(c => c.AddProfile<SharedLinkProfile>()).CreateMapper();
            mapper.Patch(ChainOf(depth), ChainOf(depth));
            var source = ChainOf(depth);
            var destination = ChainOf(depth);

            var before = GC.GetAllocatedBytesForCurrentThread();
            mapper.Patch(source, destination);
            return GC.GetAllocatedBytesForCurrentThread() - before;
        },
        StackForDeepPatch);

    private static Link ChainOf(int depth)
    {
        var head = new Link();
        for (var level = 1; level < depth; level++)
            head = new Link { Next = head };
        return head;
    }

    /// <summary>Copies the next link by reference, so the map is shallow and only the comparison goes deep.</summary>
    private sealed class SharedLinkProfile : Profile
    {
        public SharedLinkProfile() => CreateMap<Link, Link>().ForMember(d => d.Next, o => o.MapFrom(s => s.Next));
    }
}
