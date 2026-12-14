using DeltaMapper.Diff;
using FluentAssertions;
using Xunit;

namespace DeltaMapper.UnitTests;

/// <summary>Pins how a snapshot comparison treats a value by the type its property is declared with.</summary>
public class PatchDeclaredTypeTests
{
    public enum Level { Low, High }

    public struct Point
    {
        public int X { get; set; }
    }

    public class Tag { public string Label { get; set; } = ""; }

    public sealed class SealedTag { public string Label { get; set; } = ""; }

    public sealed class DerivedTag : Tag { public int Extra { get; set; } }

    public class Probe
    {
        public int? Count { get; set; }
        public Level Level { get; set; }
        public decimal Price { get; set; }
        public DateTime? Stamp { get; set; }
        public string? Name { get; set; }
        public object? Any { get; set; }
        public IComparable? Comparable { get; set; }
        public Point Point { get; set; }
        public Tag? Tag { get; set; }
        public SealedTag? Sealed { get; set; }
        public int[]? Scores { get; set; }
        public Point? Corner { get; set; }
    }

    public class HidableProbe
    {
        public object? Hidden { get; set; }
        public object? Other { get; set; }
    }

    public class HidingProbe : HidableProbe
    {
        public new int Hidden { get; set; }
        public new SealedTag? Other { get; set; }
    }

    private static List<PropertyChange> Compare<T>(T before, T after)
        where T : notnull
    {
        var beforeSnapshot = SnapshotLayout.For(typeof(T)).Read(before);
        var afterSnapshot = SnapshotLayout.For(typeof(T)).Read(after);
        return DiffEngine.Compare(beforeSnapshot, afterSnapshot, before, after);
    }

    [Fact]
    public void Compare_SimpleValuesBoxedAnew_ReportsOnlyTheOnesThatDiffer()
    {
        var stamp = new DateTime(2026, 1, 1);
        var before = new Probe { Count = 5, Level = Level.Low, Price = 1.50m, Stamp = stamp, Name = "a" };
        var after = new Probe { Count = 5, Level = Level.High, Price = 1.50m, Stamp = stamp, Name = "b" };

        var changes = Compare(before, after);

        changes.Should().Equal(
            new PropertyChange("Level", Level.Low, Level.High, ChangeKind.Modified),
            new PropertyChange("Name", "a", "b", ChangeKind.Modified));
    }

    [Fact]
    public void Compare_ANullableGoesFromNullToAValue_IsOneModifiedChange()
    {
        var changes = Compare(new Probe { Count = null }, new Probe { Count = 6 });

        changes.Should().Equal(new PropertyChange("Count", null, 6, ChangeKind.Modified));
    }

    [Fact]
    public void Compare_AnObjectPropertyHoldsASimpleValue_ComparesItByValue()
    {
        var changes = Compare(new Probe { Any = 1, Comparable = "a" }, new Probe { Any = 1, Comparable = "b" });

        changes.Should().Equal(new PropertyChange("Comparable", "a", "b", ChangeKind.Modified));
    }

    [Fact]
    public void Compare_AnObjectPropertyHoldsAComplexValue_ComparesItByItsProperties()
    {
        var changes = Compare(
            new Probe { Any = new Tag { Label = "a" } },
            new Probe { Any = new Tag { Label = "b" } });

        changes.Should().Equal(new PropertyChange("Any.Label", "a", "b", ChangeKind.Modified));
    }

    [Fact]
    public void Compare_AnObjectPropertyChangesFromASimpleToAComplexValue_IsOneModifiedChange()
    {
        var tag = new Tag { Label = "a" };

        var changes = Compare(new Probe { Any = 1 }, new Probe { Any = tag });

        changes.Should().Equal(new PropertyChange("Any", 1, tag, ChangeKind.Modified));
    }

    [Fact]
    public void Compare_ABaseClassPropertyHoldsADerivedValue_ComparesTheMembersOfTheBoxedType()
    {
        var changes = Compare(
            new Probe { Tag = new DerivedTag { Label = "a", Extra = 1 } },
            new Probe { Tag = new DerivedTag { Label = "a", Extra = 2 } });

        changes.Should().Equal(new PropertyChange("Tag.Extra", 1, 2, ChangeKind.Modified));
    }

    [Fact]
    public void Compare_AStructAndASealedClass_AreComparedByTheirProperties()
    {
        var changes = Compare(
            new Probe { Point = new Point { X = 1 }, Sealed = new SealedTag { Label = "a" } },
            new Probe { Point = new Point { X = 2 }, Sealed = new SealedTag { Label = "b" } });

        changes.Should().Equal(
            new PropertyChange("Point.X", 1, 2, ChangeKind.Modified),
            new PropertyChange("Sealed.Label", "a", "b", ChangeKind.Modified));
    }

    /// <summary>Characterization pin: an array property is compared entry by entry.</summary>
    [Fact]
    public void Compare_AnArrayProperty_ComparesItsEntriesByPosition()
    {
        var changes = Compare(new Probe { Scores = [1, 2] }, new Probe { Scores = [1, 3] });

        changes.Should().Equal(new PropertyChange("Scores[1]", 2, 3, ChangeKind.Modified));
    }

    /// <summary>Characterization pin: a nullable struct property is compared member by member.</summary>
    [Fact]
    public void Compare_ANullableStructProperty_ComparesItByItsProperties()
    {
        var changes = Compare(
            new Probe { Corner = new Point { X = 1 } },
            new Probe { Corner = new Point { X = 2 } });

        changes.Should().Equal(new PropertyChange("Corner.X", 1, 2, ChangeKind.Modified));
    }

    /// <summary>Characterization pin: a property redeclared as int compares as a value.</summary>
    [Fact]
    public void Compare_AHiddenPropertyRedeclaredAsInt_DecidesByTheLastDeclarationItReads()
    {
        var before = new HidingProbe();
        var after = new HidingProbe();
        ((HidableProbe)before).Hidden = new Tag { Label = "a" };
        ((HidableProbe)after).Hidden = new Tag { Label = "b" };

        var changes = Compare(before, after);

        changes.Should().Equal(new PropertyChange("Hidden.Label", "a", "b", ChangeKind.Modified));
    }

    /// <summary>Characterization pin: a property redeclared as a sealed class compares by its members.</summary>
    [Fact]
    public void Compare_AHiddenPropertyRedeclaredAsSealedClass_DecidesByTheLastDeclarationItReads()
    {
        var before = new HidingProbe();
        var after = new HidingProbe();
        ((HidableProbe)before).Other = 1;
        ((HidableProbe)after).Other = 2;

        var changes = Compare(before, after);

        changes.Should().Equal(new PropertyChange("Other", 1, 2, ChangeKind.Modified));
    }
}
