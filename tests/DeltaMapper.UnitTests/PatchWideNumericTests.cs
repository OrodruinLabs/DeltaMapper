using FluentAssertions;
using Xunit;
using static DeltaMapper.UnitTests.PatchTestKit;

namespace DeltaMapper.UnitTests;

public class PatchWideNumericTests
{
    public static TheoryData<string, object?, object?> ChangedValues => new()
    {
        { nameof(WideNumbers.Signed), (Int128)5, (Int128)6 },
        { nameof(WideNumbers.Unsigned), (UInt128)5, (UInt128)6 },
        { nameof(WideNumbers.Float16), (Half)1.5, (Half)2.5 },
        { nameof(WideNumbers.NullableSigned), (Int128)5, (Int128)6 },
        { nameof(WideNumbers.NullableUnsigned), (UInt128)5, (UInt128)6 },
        { nameof(WideNumbers.NullableFloat16), (Half)1.5, (Half)2.5 },
        { nameof(WideNumbers.NullableSigned), null, (Int128)6 },
        { nameof(WideNumbers.NullableUnsigned), (UInt128)5, null },
        { nameof(WideNumbers.NullableFloat16), null, (Half)2.5 },
    };

    [Theory]
    [MemberData(nameof(ChangedValues))]
    public void Patch_ChangedWideNumericMember_ReportsOneModifiedEntryAtTheMember(string member, object? from, object? to)
    {
        var source = new WideNumbers();
        var destination = new WideNumbers();
        typeof(WideNumbers).GetProperty(member)!.SetValue(source, to);
        typeof(WideNumbers).GetProperty(member)!.SetValue(destination, from);

        var diff = Patch(source, destination);

        var change = diff.Changes.Should().ContainSingle().Subject;
        change.PropertyName.Should().Be(member);
        change.Kind.Should().Be(ChangeKind.Modified);
        change.From.Should().Be(from);
        change.To.Should().Be(to);
    }

    [Fact]
    public void Patch_UnchangedWideNumericMembers_ReportsNoChanges()
    {
        var source = new WideNumbers { Signed = 5, Unsigned = 5, Float16 = (Half)1.5, NullableSigned = 5 };
        var destination = new WideNumbers { Signed = 5, Unsigned = 5, Float16 = (Half)1.5, NullableSigned = 5 };

        Patch(source, destination).HasChanges.Should().BeFalse();
    }

    public sealed class WideNumbers
    {
        public Int128 Signed { get; set; }

        public UInt128 Unsigned { get; set; }

        public Half Float16 { get; set; }

        public Int128? NullableSigned { get; set; }

        public UInt128? NullableUnsigned { get; set; }

        public Half? NullableFloat16 { get; set; }
    }
}
