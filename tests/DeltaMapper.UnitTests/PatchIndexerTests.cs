using FluentAssertions;
using Xunit;

namespace DeltaMapper.UnitTests;

public class PatchIndexerTests
{
    private static IMapper CreateMapper()
        => MapperConfiguration.Create(cfg => cfg.AddProfile<IndexerProfile>()).CreateMapper();

    [Fact]
    public void Patch_DestinationDeclaresIndexer_DiffsOrdinaryPropertiesOnly()
    {
        var diff = CreateMapper().Patch(
            new LabelSource { Name = "New" },
            new LabeledDestination { Name = "Old" });

        diff.Changes.Should().ContainSingle(c => c.PropertyName == "Name" && Equals(c.To, "New"));
    }

    [Fact]
    public void Patch_NestedDestinationDeclaresIndexer_RecursesWithoutReadingIt()
    {
        var diff = CreateMapper().Patch(
            new HolderSource { Label = new LabelSource { Name = "New" } },
            new HolderDestination { Label = new LabeledDestination { Name = "Old" } });

        diff.Changes.Should().ContainSingle(c => c.PropertyName == "Label.Name" && Equals(c.To, "New"));
    }

    private sealed class IndexerProfile : Profile
    {
        public IndexerProfile()
        {
            CreateMap<LabelSource, LabeledDestination>();
            CreateMap<HolderSource, HolderDestination>();
        }
    }

    private sealed class LabelSource
    {
        public string Name { get; set; } = "";
    }

    private sealed class LabeledDestination
    {
        public string Name { get; set; } = "";

        public string this[int index]
        {
            get => Name + index;
            set { }
        }
    }

    private sealed class HolderSource
    {
        public LabelSource Label { get; set; } = new();
    }

    private sealed class HolderDestination
    {
        public LabeledDestination Label { get; set; } = new();
    }
}
