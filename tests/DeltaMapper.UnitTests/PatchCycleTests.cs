using FluentAssertions;
using Xunit;

namespace DeltaMapper.UnitTests;

public class PatchCycleTests
{
    private static MappingDiff<T> Patch<T>(T source, T destination)
        where T : class
        => MapperConfiguration.Create(cfg => cfg.AddProfile<SelfProfile<T>>())
            .CreateMapper()
            .Patch(source, destination);

    [Fact]
    public void Patch_LinkedListMember_Terminates()
    {
        var diff = Patch(
            new Chain { Links = new LinkedList<int>(new[] { 1, 2, 3 }) },
            new Chain { Links = new LinkedList<int>(new[] { 1, 9, 3 }) });

        diff.Changes.Should().NotBeEmpty();
    }

    [Fact]
    public void Patch_ObjectReferencingItself_ReportsTheChangedMemberOnce()
    {
        var source = new Node { Name = "new" };
        source.Next = source;
        var destination = new Node { Name = "old" };
        destination.Next = destination;

        var diff = Patch(source, destination);

        diff.Changes.Should().Equal(new PropertyChange("Name", "old", "new", ChangeKind.Modified));
    }

    [Fact]
    public void Patch_TwoObjectsReferencingEachOther_ReportsEachChangedMemberOnce()
    {
        var sourceHead = new Node { Name = "new" };
        sourceHead.Next = new Node { Name = "tail-new", Next = sourceHead };
        var destinationHead = new Node { Name = "old" };
        destinationHead.Next = new Node { Name = "tail-old", Next = destinationHead };

        var diff = Patch(sourceHead, destinationHead);

        diff.Changes.Should().Equal(
            new PropertyChange("Name", "old", "new", ChangeKind.Modified),
            new PropertyChange("Next.Name", "tail-old", "tail-new", ChangeKind.Modified));
    }

    [Fact]
    public void Patch_ChildWithBackReferenceToChangedRoot_ReportsTheRootMemberOnce()
    {
        var source = new Parent { Name = "new" };
        source.Children.Add(new Child { Name = "new", Owner = source });
        var destination = new Parent { Name = "old" };
        destination.Children.Add(new Child { Name = "old", Owner = destination });

        var diff = Patch(source, destination);

        diff.Changes.Should().Equal(
            new PropertyChange("Name", "old", "new", ChangeKind.Modified),
            new PropertyChange("Children[0].Name", "old", "new", ChangeKind.Modified));
    }

    [Fact]
    public void Patch_BuiltRootWhoseEntriesLinkBackToIt_ReportsTheRootMemberOnce()
    {
        var source = new Account("new");
        source.Entries.Add(new Entry { Amount = 2, Owner = source });
        var destination = new Account("old");
        destination.Entries.Add(new Entry { Amount = 1, Owner = destination });

        var diff = MapperConfiguration.Create(cfg => cfg.AddProfile<RelinkingProfile>())
            .CreateMapper()
            .Patch(source, destination);

        diff.Changes.Should().Equal(
            new PropertyChange("Holder", "old", "new", ChangeKind.Modified),
            new PropertyChange("Entries[0].Amount", 1, 2, ChangeKind.Modified));
    }

    [Fact]
    public void Patch_SamePairUnderTwoMembers_ReportsEachMember()
    {
        var sharedSource = new Leaf { Label = "new" };
        var sharedDestination = new Leaf { Label = "old" };
        var source = new Pair { Left = sharedSource, Right = sharedSource };
        var destination = new Pair { Left = sharedDestination, Right = sharedDestination };

        var diff = Patch(source, destination);

        diff.Changes.Should().Equal(
            new PropertyChange("Left.Label", "old", "new", ChangeKind.Modified),
            new PropertyChange("Right.Label", "old", "new", ChangeKind.Modified));
    }

    private sealed class SelfProfile<T> : Profile
    {
        public SelfProfile() => CreateMap<T, T>();
    }

    private sealed class RelinkingProfile : Profile
    {
        public RelinkingProfile() => CreateMap<Account, Account>()
            .AfterMap((_, built) => built.Entries.ForEach(entry => entry.Owner = built));
    }

    private sealed class Chain
    {
        public LinkedList<int> Links { get; set; } = new();
    }

    private sealed class Node
    {
        public string Name { get; set; } = "";

        public Node? Next { get; set; }
    }

    private sealed class Parent
    {
        public string Name { get; set; } = "";

        public List<Child> Children { get; set; } = new();
    }

    private sealed class Child
    {
        public string Name { get; set; } = "";

        public Parent? Owner { get; set; }
    }

    private sealed class Account
    {
        public Account(string holder) => Holder = holder;

        public string Holder { get; }

        public List<Entry> Entries { get; set; } = new();
    }

    private sealed class Entry
    {
        public int Amount { get; set; }

        public Account? Owner { get; set; }
    }

    private sealed class Leaf
    {
        public string Label { get; set; } = "";
    }

    private sealed class Pair
    {
        public Leaf? Left { get; set; }

        public Leaf? Right { get; set; }
    }
}
