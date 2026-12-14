using FluentAssertions;
using Xunit;
using static DeltaMapper.UnitTests.PatchTestKit;

namespace DeltaMapper.UnitTests;

public class PatchTemporalTests
{
    public static TheoryData<string, object?, object?> ChangedValues => new()
    {
        { nameof(TemporalValues.Duration), TimeSpan.FromMinutes(90), TimeSpan.FromMinutes(95) },
        { nameof(TemporalValues.Day), new DateOnly(2026, 1, 15), new DateOnly(2026, 2, 20) },
        { nameof(TemporalValues.Time), new TimeOnly(9, 30), new TimeOnly(17, 45) },
        { nameof(TemporalValues.NullableDuration), TimeSpan.FromMinutes(90), TimeSpan.FromMinutes(95) },
        { nameof(TemporalValues.NullableDay), new DateOnly(2026, 1, 15), new DateOnly(2026, 2, 20) },
        { nameof(TemporalValues.NullableTime), new TimeOnly(9, 30), new TimeOnly(17, 45) },
        { nameof(TemporalValues.NullableDuration), null, TimeSpan.FromMinutes(95) },
        { nameof(TemporalValues.NullableDay), new DateOnly(2026, 1, 15), null },
        { nameof(TemporalValues.NullableTime), null, new TimeOnly(17, 45) },
    };

    [Theory]
    [MemberData(nameof(ChangedValues))]
    public void Patch_ChangedTemporalMember_ReportsOneModifiedEntryAtTheMember(string member, object? from, object? to)
    {
        var source = new TemporalValues();
        var destination = new TemporalValues();
        typeof(TemporalValues).GetProperty(member)!.SetValue(source, to);
        typeof(TemporalValues).GetProperty(member)!.SetValue(destination, from);

        var diff = Patch(source, destination);

        var change = diff.Changes.Should().ContainSingle().Subject;
        change.PropertyName.Should().Be(member);
        change.Kind.Should().Be(ChangeKind.Modified);
        change.From.Should().Be(from);
        change.To.Should().Be(to);
    }

    [Fact]
    public void Patch_UnchangedTemporalMembers_ReportsNoChanges()
    {
        var source = new TemporalValues
        {
            Duration = TimeSpan.FromMinutes(90),
            Day = new DateOnly(2026, 1, 15),
            Time = new TimeOnly(9, 30),
            NullableDuration = TimeSpan.FromMinutes(90),
            NullableDay = new DateOnly(2026, 1, 15),
            NullableTime = new TimeOnly(9, 30),
        };
        var destination = new TemporalValues
        {
            Duration = TimeSpan.FromMinutes(90),
            Day = new DateOnly(2026, 1, 15),
            Time = new TimeOnly(9, 30),
            NullableDuration = TimeSpan.FromMinutes(90),
            NullableDay = new DateOnly(2026, 1, 15),
            NullableTime = new TimeOnly(9, 30),
        };

        Patch(source, destination).HasChanges.Should().BeFalse();
    }

    public sealed class TemporalValues
    {
        public TimeSpan Duration { get; set; }

        public DateOnly Day { get; set; }

        public TimeOnly Time { get; set; }

        public TimeSpan? NullableDuration { get; set; }

        public DateOnly? NullableDay { get; set; }

        public TimeOnly? NullableTime { get; set; }
    }
}
