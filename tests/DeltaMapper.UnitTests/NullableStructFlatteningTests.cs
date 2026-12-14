using DeltaMapper.Configuration;
using FluentAssertions;
using Xunit;
using static DeltaMapper.UnitTests.TestMappers;

namespace DeltaMapper.UnitTests;

/// <summary>A destination named for a path through a nullable struct binds to it in Map and ProjectTo.</summary>
public class NullableStructFlatteningTests
{
    public struct Core { public int Level { get; set; } }

    public class CoreSource { public Core? Core { get; set; } }
    public class CoreLevelDestination { public int CoreLevel { get; set; } }
    public class CoreLevelOnly { public int CoreLevel { get; set; } }

    public class StampSource { public DateTime? Created { get; set; } }
    public class StampDestination { public int CreatedYear { get; set; } }

    public class QuantitySource { public int? Quantity { get; set; } }
    public class QuantityWrapperDestination { public bool QuantityHasValue { get; set; } public int QuantityValue { get; set; } }

    public struct Reading { public int Value { get; set; } public bool HasValue { get; set; } }
    public class ReadingSource { public Reading? Reading { get; set; } }
    public class ReadingWrapperDestination { public bool ReadingHasValue { get; set; } public Reading ReadingValue { get; set; } }

    public class CoreLevelInitialized { public int CoreLevel { get; set; } = 9; }

    public struct Pane { public int Level { get; set; } }
    public struct Frame { public Pane? Pane { get; set; } }
    public class FrameSource { public Frame? Frame { get; set; } }
    public class FramePaneLevelDestination { public int FramePaneLevel { get; set; } }

    public class Extra { public int CoreLevel { get; set; } }
    public class ExtraSource { public Core? Core { get; set; } public Extra? Body { get; set; } }

    public static TheoryData<Core?, int> CoreCases => new()
    {
        { new Core { Level = 4 }, 4 },
        { null, 0 },
    };

    [Theory]
    [MemberData(nameof(CoreCases))]
    public void Map_and_ProjectTo_read_a_member_of_a_nullable_struct_alike(Core? core, int expectedLevel)
    {
        var config = ConfigurationFor(p => p.Add<CoreSource, CoreLevelDestination>());
        var source = new CoreSource { Core = core };

        var mapped = config.CreateMapper().Map<CoreSource, CoreLevelDestination>(source);
        var projected = config.GetProjection<CoreSource, CoreLevelDestination>().Compile()(source);

        mapped.CoreLevel.Should().Be(expectedLevel);
        projected.CoreLevel.Should().Be(expectedLevel);
    }

    [Theory]
    [InlineData(2020, 2020)]
    [InlineData(null, 0)]
    public void Map_and_ProjectTo_read_a_member_of_a_nullable_BCL_struct_alike(int? year, int expectedYear)
    {
        var config = ConfigurationFor(p => p.Add<StampSource, StampDestination>());
        var source = new StampSource { Created = year is { } y ? new DateTime(y, 1, 1) : null };

        var mapped = config.CreateMapper().Map<StampSource, StampDestination>(source);
        var projected = config.GetProjection<StampSource, StampDestination>().Compile()(source);

        mapped.CreatedYear.Should().Be(expectedYear);
        projected.CreatedYear.Should().Be(expectedYear);
    }

    [Fact]
    public void The_wrapper_members_HasValue_and_Value_of_a_nullable_still_bind()
    {
        var config = ConfigurationFor(p => p.Add<QuantitySource, QuantityWrapperDestination>());
        var source = new QuantitySource { Quantity = 5 };

        var mapped = config.CreateMapper().Map<QuantitySource, QuantityWrapperDestination>(source);
        var projected = config.GetProjection<QuantitySource, QuantityWrapperDestination>().Compile()(source);

        (mapped.QuantityHasValue, mapped.QuantityValue).Should().Be((true, 5));
        (projected.QuantityHasValue, projected.QuantityValue).Should().Be((true, 5));
        config.AssertConfigurationIsValid();
    }

    [Fact]
    public void The_wrapper_members_bind_ahead_of_same_named_members_of_the_struct()
    {
        var config = ConfigurationFor(p => p.Add<ReadingSource, ReadingWrapperDestination>());
        var source = new ReadingSource { Reading = new Reading { Value = 3, HasValue = false } };

        var mapped = config.CreateMapper().Map<ReadingSource, ReadingWrapperDestination>(source);
        var projected = config.GetProjection<ReadingSource, ReadingWrapperDestination>().Compile()(source);

        (mapped.ReadingHasValue, mapped.ReadingValue.Value).Should().Be((true, 3));
        (projected.ReadingHasValue, projected.ReadingValue.Value).Should().Be((true, 3));
    }

    [Theory]
    [InlineData(0, 0, 0)]
    [InlineData(null, 9, 0)]
    public void A_null_nullable_struct_leaves_Map_the_initializer_and_ProjectTo_the_type_default(
        int? level, int mappedLevel, int projectedLevel)
    {
        var config = ConfigurationFor(p => p.Add<CoreSource, CoreLevelInitialized>());
        var source = new CoreSource { Core = level is { } l ? new Core { Level = l } : null };

        var mapped = config.CreateMapper().Map<CoreSource, CoreLevelInitialized>(source);
        var projected = config.GetProjection<CoreSource, CoreLevelInitialized>().Compile()(source);

        mapped.CoreLevel.Should().Be(mappedLevel);
        projected.CoreLevel.Should().Be(projectedLevel);
    }

    public static TheoryData<Frame?, int> FrameCases => new()
    {
        { new Frame { Pane = new Pane { Level = 4 } }, 4 },
        { new Frame { Pane = null }, 0 },
        { null, 0 },
    };

    [Theory]
    [MemberData(nameof(FrameCases))]
    public void A_path_through_two_nullable_structs_reads_alike_whichever_one_is_null(Frame? frame, int expectedLevel)
    {
        var config = ConfigurationFor(p => p.Add<FrameSource, FramePaneLevelDestination>());
        var source = new FrameSource { Frame = frame };

        var mapped = config.CreateMapper().Map<FrameSource, FramePaneLevelDestination>(source);
        var projected = config.GetProjection<FrameSource, FramePaneLevelDestination>().Compile()(source);

        mapped.FramePaneLevel.Should().Be(expectedLevel);
        projected.FramePaneLevel.Should().Be(expectedLevel);
    }

    [Fact]
    public void An_included_member_that_names_the_destination_keeps_the_binding_it_had_before_the_struct_path()
    {
        var config = ConfigurationFor(p => p.Add<ExtraSource, CoreLevelOnly>().IncludeMembers(s => s.Body));
        var source = new ExtraSource { Core = new Core { Level = 4 }, Body = new Extra { CoreLevel = 7 } };

        var mapped = config.CreateMapper().Map<ExtraSource, CoreLevelOnly>(source);
        var projected = config.GetProjection<ExtraSource, CoreLevelOnly>().Compile()(source);

        mapped.CoreLevel.Should().Be(7);
        projected.CoreLevel.Should().Be(7);
        config.AssertConfigurationIsValid();
    }

    public class CoreBody { public Core? Core { get; set; } }
    public class TwiceSource { public Core? Core { get; set; } public CoreBody? Body { get; set; } }
    public class TwoBodiesSource { public CoreBody? First { get; set; } public CoreBody? Second { get; set; } }

    public enum AmbiguousShape { OwnAndIncluded, TwoIncluded }

    public static TheoryData<AmbiguousShape, MemberList> AmbiguousShapes()
    {
        var data = new TheoryData<AmbiguousShape, MemberList>();
        foreach (var shape in Enum.GetValues<AmbiguousShape>())
            foreach (var memberList in new[] { MemberList.Destination, MemberList.Source, MemberList.None })
                data.Add(shape, memberList);
        return data;
    }

    private static MapperConfiguration ConfigureAmbiguous(AmbiguousShape shape, MemberList memberList)
        => shape == AmbiguousShape.OwnAndIncluded
            ? ConfigurationFor(p => p.Add<TwiceSource, CoreLevelInitialized>(memberList).IncludeMembers(s => s.Body))
            : ConfigurationFor(p => p.Add<TwoBodiesSource, CoreLevelInitialized>(memberList)
                .IncludeMembers(s => s.First, s => s.Second));

    private static readonly CoreBody BodyWithCore = new() { Core = new Core { Level = 4 } };

    [Theory]
    [MemberData(nameof(AmbiguousShapes))]
    public void A_name_two_paths_through_nullable_structs_feed_stays_unbound_as_on_1_3_1(
        AmbiguousShape shape, MemberList memberList)
    {
        var config = ConfigureAmbiguous(shape, memberList);

        var (mapped, projected) = shape == AmbiguousShape.OwnAndIncluded
            ? MapAndProject(config, new TwiceSource { Core = new Core { Level = 3 }, Body = BodyWithCore })
            : MapAndProject(config, new TwoBodiesSource { First = BodyWithCore, Second = BodyWithCore });

        mapped.CoreLevel.Should().Be(9);
        projected.CoreLevel.Should().Be(9);
    }

    private static (CoreLevelInitialized Mapped, CoreLevelInitialized Projected) MapAndProject<TSource>(
        MapperConfiguration config, TSource source)
        => (config.CreateMapper().Map<TSource, CoreLevelInitialized>(source),
            config.GetProjection<TSource, CoreLevelInitialized>().Compile()(source));

    [Theory]
    [InlineData(AmbiguousShape.OwnAndIncluded)]
    [InlineData(AmbiguousShape.TwoIncluded)]
    public void A_name_two_paths_through_nullable_structs_feed_is_reported_unmapped(AmbiguousShape shape)
    {
        var config = ConfigureAmbiguous(shape, MemberList.Destination);

        config.GetTypeMaps().Single().Members.Single(m => m.DestinationMember == "CoreLevel")
            .Should().Match<MemberMapInfo>(m => m.Kind == MemberMapKind.Unmapped && m.SourcePath == null);
        Action validate = config.AssertConfigurationIsValid;
        validate.Should().Throw<DeltaMapperException>().WithMessage("*CoreLevel*");
    }

    [Theory]
    [InlineData(MemberList.Destination)]
    [InlineData(MemberList.Source)]
    [InlineData(MemberList.Both)]
    public void Validation_accepts_a_path_through_a_nullable_struct(MemberList memberList)
    {
        var config = ConfigurationFor(p => p.Add<CoreSource, CoreLevelDestination>(memberList));

        config.AssertConfigurationIsValid();
    }
}
