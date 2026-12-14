using System.Reflection;
using FluentAssertions;
using Xunit;
using static DeltaMapper.UnitTests.TestMappers;

namespace DeltaMapper.UnitTests;

/// <summary>Pins what a Patch snapshot of a destination reports, however the properties are read.</summary>
public class PatchSnapshotTests
{
    private static readonly InvalidOperationException Thrown = new("thrown on purpose");

    public class Named { public string Name { get; set; } = ""; }

    public class ThrowingGetterDestination
    {
        public string Name { get; set; } = "";
        public int Failing => throw Thrown;
    }

    [Fact]
    public void Patch_AGetterThrows_ThrowsTargetInvocationExceptionAroundTheSameInstance()
    {
        var mapper = MapperFor(p => p.Add<Named, ThrowingGetterDestination>());

        var act = () => mapper.Patch(new Named { Name = "a" }, new ThrowingGetterDestination());

        act.Should().Throw<TargetInvocationException>().Which.InnerException.Should().BeSameAs(Thrown);
    }

    public class HidingBase
    {
        public int Value { get; set; }
        public int Later { get; set; }
    }

    public class HidingDestination : HidingBase
    {
        private string _value = "";

        public int First { get; set; }

        public new string Value
        {
            get => _value;
            set
            {
                _value = value;
                base.Value = value.Length;
            }
        }
    }

    [Fact]
    public void Patch_APropertyHidesABaseOne_ReportsOneEntryAtTheFirstPositionWithTheLastValue()
    {
        var mapper = MapperFor(p => p.Add<HidingDestination, HidingDestination>());
        var destination = new HidingDestination { First = 1, Later = 1 };
        destination.Value = "old";
        ((HidingBase)destination).Value = 1;
        var source = new HidingDestination { First = 2, Value = "new", Later = 2 };

        var diff = mapper.Patch(source, destination);

        diff.Changes.Select(c => c.PropertyName).Should().Equal("First", "Value", "Later");
        diff.Changes.Single(c => c.PropertyName == "Value").Should().Match<PropertyChange>(
            c => Equals(c.From, 1) && Equals(c.To, 3), "the base property is read last, so its values win");
    }

    public class HidingThrowingDestination : HidingBase
    {
        public string Name { get; set; } = "";
        public new string Value => throw Thrown;
    }

    [Fact]
    public void Patch_AHiddenGetterThrows_ThrowsAsReflectionDid()
    {
        var mapper = MapperFor(p => p.Add<Named, HidingThrowingDestination>());

        var act = () => mapper.Patch(new Named { Name = "a" }, new HidingThrowingDestination());

        act.Should().Throw<TargetInvocationException>().Which.InnerException.Should().BeSameAs(Thrown);
    }

    public class PrivateGetSource { public int Secret { get; set; } }

    public class PrivateGetDestination { public int Secret { private get; set; } }

    [Fact]
    public void Patch_APropertyHasAPrivateGetter_StillComparesIt()
    {
        var mapper = MapperFor(p => p.Add<PrivateGetSource, PrivateGetDestination>());

        var diff = mapper.Patch(new PrivateGetSource { Secret = 2 }, new PrivateGetDestination { Secret = 1 });

        diff.Changes.Should().ContainSingle(c => c.PropertyName == "Secret" && Equals(c.From, 1) && Equals(c.To, 2));
    }

    public class RefLikeDestination
    {
        public string Name { get; set; } = "";
        public ReadOnlySpan<char> Chars => Name;
    }

    [Fact]
    public void Patch_APropertyIsRefLike_ThrowsNotSupportedExceptionFromReflection()
    {
        var mapper = MapperFor(p => p.Add<Named, RefLikeDestination>());

        var act = () => mapper.Patch(new Named { Name = "a" }, new RefLikeDestination { Name = "b" });

        act.Should().Throw<NotSupportedException>();
    }

    public class RefDestination
    {
        private int _count = 7;

        public string Name { get; set; } = "";
        public ref int Count => ref _count;
    }

    [Fact]
    public void Patch_APropertyReturnsByRef_ReadsItsValueAsReflectionDid()
    {
        var mapper = MapperFor(p => p.Add<Named, RefDestination>());

        var diff = mapper.Patch(new Named { Name = "b" }, new RefDestination { Name = "a" });

        diff.Changes.Should().ContainSingle(c => c.PropertyName == "Name" && Equals(c.To, "b"));
    }

    public class Holder { public object? Value { get; set; } }

    public class Wide
    {
        public string Name { get; set; } = "";
        public int Count { get; set; }
    }

    public class Reordered
    {
        public string Extra { get; set; } = "";
        public string Name { get; set; } = "";
    }

    [Fact]
    public void Patch_ANestedValueChangesRuntimeType_MatchesMembersByNameAndReportsAMissingOneAgainstNull()
    {
        var mapper = MapperFor(p => p.Add<Holder, Holder>());
        var before = new Wide { Name = "a", Count = 5 };
        var after = new Reordered { Extra = "x", Name = "b" };

        var diff = mapper.Patch(new Holder { Value = after }, new Holder { Value = before });

        diff.Changes.Should().Equal(
            new PropertyChange("Value.Name", "a", "b", ChangeKind.Modified),
            new PropertyChange("Value.Count", 5, null, ChangeKind.Modified));
    }

    public class HidingNested : HidingBase
    {
        public new string Value { get; set; } = "";
    }

    [Fact]
    public void Patch_ANestedValueHidesAPropertyAndChangesRuntimeType_ComparesTheLastValueOfTheName()
    {
        var mapper = MapperFor(p => p.Add<Holder, Holder>());
        var before = new HidingNested { Value = "hidden" };
        ((HidingBase)before).Value = 4;
        var after = new Reordered { Name = "x" };

        var diff = mapper.Patch(new Holder { Value = after }, new Holder { Value = before });

        diff.Changes.Should().Equal(
            new PropertyChange("Value.Value", 4, null, ChangeKind.Modified),
            new PropertyChange("Value.Later", 0, null, ChangeKind.Modified));
    }
}
