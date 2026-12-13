using DeltaMapper.SourceGen.Tests.Helpers;
using FluentAssertions;
using Xunit;

namespace DeltaMapper.SourceGen.Tests;

/// <summary>Members generated code can reach map as in 1.2.0; members it cannot assign never break a build.</summary>
public class GeneratedMapAccessTests
{
    private const string InternalAccessSource = """
        using DeltaMapper;

        namespace MyApp
        {
            public class Src
            {
                public int InternalSet { get; set; }
                public int InternalGet { internal get; set; }
                public int ProtectedInternalGet { protected internal get; set; }
                internal int WholeInternal { get; set; }
                public void SeedWhole(int value) => WholeInternal = value;
            }

            public class Dst
            {
                public int InternalSet { get; internal set; }
                public int InternalGet { get; set; }
                public int ProtectedInternalGet { get; set; }
                internal int WholeInternal { get; set; }
                public int ReadWhole() => WholeInternal;
            }

            [GenerateMap(typeof(Src), typeof(Dst))]
            public partial class P { }

            public static class Probe
            {
                public static int[] Run()
                {
                    var src = new Src { InternalSet = 2, InternalGet = 3, ProtectedInternalGet = 4 };
                    src.SeedWhole(5);
                    var dst = P.MapSrcToDst(src);
                    return new[] { dst.InternalSet, dst.InternalGet, dst.ProtectedInternalGet, dst.ReadWhole() };
                }
            }
        }
        """;

    [Fact]
    public void MembersAccessibleFromTheProfile_AreMapped_ThroughInternalAccessorsAndInternalProperties()
    {
        var assembly = GeneratorTestHelper.CompileAndLoad(InternalAccessSource);

        assembly.Call<int[]>("MyApp.Probe", "Run").Should().Equal(2, 3, 4, 5);
    }

    [Fact]
    public void MembersAccessibleFromTheProfile_RaiseNoDM001()
    {
        GeneratorTestHelper.Dm001Messages(InternalAccessSource).Should().BeEmpty();
    }

    private const string InitOnlySource = """
        using DeltaMapper;

        namespace MyApp
        {
            public class Src
            {
                public int Open { get; set; }
                public int WithSource { get; set; }
                public int Renamed { get; set; }
            }

            public class Dst
            {
                public int Open { get; set; }
                public int WithSource { get; init; }
                public int WithoutSource { get; init; }
                public int Target { get; init; }
            }

            [GenerateMap(typeof(Src), typeof(Dst))]
            [MapMember(typeof(Src), typeof(Dst), "Target", "Renamed")]
            public partial class P { }

            public static class Probe
            {
                public static int[] Run()
                {
                    var dst = P.MapSrcToDst(new Src { Open = 1, WithSource = 2, Renamed = 3 });
                    return new[] { dst.Open, dst.WithSource, dst.Target };
                }
            }
        }
        """;

    [Fact]
    public void InitOnlyDestination_IsAssigned_ThroughTheObjectInitializer()
    {
        var assembly = GeneratorTestHelper.CompileAndLoad(InitOnlySource);

        assembly.Call<int[]>("MyApp.Probe", "Run").Should().Equal(1, 2, 3);
    }

    [Fact]
    public void InitOnlyDestination_WithASource_RaisesNoDM001_ButWithoutOneStillDoes()
    {
        GeneratorTestHelper.Dm001Messages(InitOnlySource).Should().ContainSingle()
            .Which.Should().Contain("WithoutSource");
    }

    private const string InheritedDestinationSource = """
        using System;
        using DeltaMapper;

        namespace MyApp
        {
            public class Src
            {
                public string Name { get; set; } = "";
                public DateTime Stamp { get; set; }
            }

            public class AuditDto
            {
                public DateTime Stamp { get; set; }
                public DateTime CreatedAt { get; set; }
            }

            public class NameDto : AuditDto
            {
                public string Name { get; set; } = "";
            }

            [GenerateMap(typeof(Src), typeof(NameDto))]
            public partial class P { }

            public static class Probe
            {
                public static long Run()
                    => P.MapSrcToNameDto(new Src { Name = "a", Stamp = new DateTime(2026, 12, 13) }).Stamp.Ticks;
            }
        }
        """;

    [Fact]
    public void InheritedDestinationMember_WithoutASource_RaisesNoDM001()
    {
        GeneratorTestHelper.Dm001Messages(InheritedDestinationSource).Should().BeEmpty(
            "DM001 covers the destination's declared members, as in 1.2.0");
    }

    [Fact]
    public void InheritedDestinationMember_WithASource_IsMapped()
    {
        var assembly = GeneratorTestHelper.CompileAndLoad(InheritedDestinationSource);

        assembly.Call<long>("MyApp.Probe", "Run").Should().Be(new DateTime(2026, 12, 13).Ticks);
    }

    private const string HiddenBaseMemberSource = """
        using DeltaMapper;

        namespace MyApp
        {
            public class BaseSrc
            {
                public int Id { get; set; }
            }

            public class DerivedSrc : BaseSrc
            {
                private new int Id { get; set; }
            }

            public class IdDto
            {
                public int Id { get; set; }
            }

            [GenerateMap(typeof(DerivedSrc), typeof(IdDto))]
            public partial class P { }

            public static class Probe
            {
                public static int Run() => P.MapDerivedSrcToIdDto(new DerivedSrc { Id = 7 }).Id;
            }
        }
        """;

    [Fact]
    public void InaccessibleMember_DoesNotHideTheAccessibleBaseMember()
    {
        var assembly = GeneratorTestHelper.CompileAndLoad(HiddenBaseMemberSource);

        assembly.Call<int>("MyApp.Probe", "Run").Should().Be(7);
        GeneratorTestHelper.Dm001Messages(HiddenBaseMemberSource).Should().BeEmpty();
    }

    [Fact]
    public void MapMember_OntoAMemberGeneratedCodeCannotAssign_IsReported_ExceptInitOnly()
    {
        const string source = """
            using DeltaMapper;

            namespace MyApp
            {
                public class Src { public int Renamed { get; set; } public int InitRenamed { get; set; } }

                public class Dst
                {
                    public int Locked { get; private set; }
                    public int InitTarget { get; init; }
                }

                [GenerateMap(typeof(Src), typeof(Dst))]
                [MapMember(typeof(Src), typeof(Dst), "Locked", "Renamed")]
                [MapMember(typeof(Src), typeof(Dst), "InitTarget", "InitRenamed")]
                public partial class P { }
            }
            """;

        GeneratorTestHelper.Dm001Messages(source).Should().ContainSingle()
            .Which.Should().Contain("Locked");
    }
}
