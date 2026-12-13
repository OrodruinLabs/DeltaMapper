using DeltaMapper.Configuration;
using FluentAssertions;
using Xunit;

namespace DeltaMapper.UnitTests;

/// <summary>
/// Pins v1.2.0 behaviour that the member-plan refactor must keep and that no other test covers.
/// Every test here passed on v1.2.0 unchanged.
/// </summary>
public class RefactorCharacterizationTests
{
    private sealed class Inline<TSrc, TDst> : Profile
    {
        public Inline(Action<IMappingExpression<TSrc, TDst>>? configure = null)
        {
            var map = CreateMap<TSrc, TDst>();
            configure?.Invoke(map);
        }
    }

    private static IMapper MapperFor<TSrc, TDst>(
        Action<IMappingExpression<TSrc, TDst>>? configure = null,
        Action<MapperConfigurationBuilder>? builder = null)
        => ConfigFor(configure, builder).CreateMapper();

    private static MapperConfiguration ConfigFor<TSrc, TDst>(
        Action<IMappingExpression<TSrc, TDst>>? configure = null,
        Action<MapperConfigurationBuilder>? builder = null)
        => MapperConfiguration.Create(cfg =>
        {
            builder?.Invoke(cfg);
            cfg.AddProfile(new Inline<TSrc, TDst>(configure));
        });

    // ── CH01 ─────────────────────────────────────────────────────────────────
    private class Ch01Customer { public string Name { get; set; } = ""; public int Age { get; set; } }
    private class Ch01Source { public Ch01Customer? Customer { get; set; } }
    private class Ch01Dest
    {
        public int CustomerAge { get; set; } = 7;
        public string? CustomerName { get; set; } = "init";
    }

    [Fact]
    public void CH01_Flattened_NullIntermediate_KeepsValueTypeInitializer()
    {
        var result = MapperFor<Ch01Source, Ch01Dest>().Map<Ch01Source, Ch01Dest>(new Ch01Source { Customer = null });

        result.CustomerAge.Should().Be(7);      // assignment skipped, initializer kept
        result.CustomerName.Should().BeNull();  // reference member receives null
    }

    // ── CH02 ─────────────────────────────────────────────────────────────────
    private class Ch02Source { public int Id { get; set; } public string Name { get; set; } = ""; }
    private class Ch02Dest
    {
        private Ch02Dest() { }
        public Ch02Dest(int id) { Id = id; }
        public int Id { get; set; }
        public string Name { get; set; } = "";
    }

    [Fact]
    public void CH02_NonPublicParameterlessCtor_MapOntoExisting_UpdatesInPlace()
    {
        var mapper = MapperFor<Ch02Source, Ch02Dest>();
        var existing = new Ch02Dest(1);

        var returned = mapper.Map(new Ch02Source { Id = 5, Name = "updated" }, existing);

        returned.Should().BeSameAs(existing);
        existing.Id.Should().Be(5);
        existing.Name.Should().Be("updated");
    }

    [Fact]
    public void CH02b_NonPublicParameterlessCtor_MapToNew_Works()
    {
        var result = MapperFor<Ch02Source, Ch02Dest>().Map<Ch02Source, Ch02Dest>(new Ch02Source { Id = 5, Name = "n" });

        result.Id.Should().Be(5);
        result.Name.Should().Be("n");
    }

    // ── CH03 ─────────────────────────────────────────────────────────────────
    private class Ch03Source { public string Name { get; set; } = ""; }
    private class Ch03Dest { public string Name { get; set; } = ""; }

    [Fact]
    public void CH03_FirstForMemberWins()
    {
        var mapper = MapperFor<Ch03Source, Ch03Dest>(map => map
            .ForMember(d => d.Name, o => o.MapFrom(_ => "a"))
            .ForMember(d => d.Name, o => o.MapFrom(_ => "b")));

        mapper.Map<Ch03Source, Ch03Dest>(new Ch03Source { Name = "x" }).Name.Should().Be("a");
    }

    // ── CH04 ─────────────────────────────────────────────────────────────────
    [Fact]
    public void CH04_DirectlyAssignablePair_IgnoresTypeConverter_OnSettable()
    {
        var mapper = MapperFor<Ch03Source, Ch03Dest>(
            builder: cfg => cfg.CreateTypeConverter<string, string>(s => s.ToUpperInvariant()));

        mapper.Map<Ch03Source, Ch03Dest>(new Ch03Source { Name = "abc" }).Name.Should().Be("abc");
    }

    // ── CH05 ─────────────────────────────────────────────────────────────────
    private class Ch05Source { public int Id { get; set; } }
    private class Ch05Dest { public int Id { get; set; } public string Label { get; set; } = ""; }

    [Fact]
    public void CH05_NullSubstitute_NoSourceProperty_AssignsConstant()
    {
        var mapper = MapperFor<Ch05Source, Ch05Dest>(map => map.ForMember(d => d.Label, o => o.NullSubstitute("x")));

        mapper.Map<Ch05Source, Ch05Dest>(new Ch05Source { Id = 1 }).Label.Should().Be("x");
    }

    // ── CH06 ─────────────────────────────────────────────────────────────────
    private class Ch06Source { public string Status { get; set; } = "active"; }
    private class Ch06Dest { public int Status { get; set; } }

    [Fact]
    public void CH06_NameMatch_IncompatibleTypes_LeftAtDefault_ReportedUnmapped()
    {
        var config = ConfigFor<Ch06Source, Ch06Dest>();

        config.CreateMapper().Map<Ch06Source, Ch06Dest>(new Ch06Source()).Status.Should().Be(0);

        var act = () => config.AssertConfigurationIsValid();
        act.Should().Throw<DeltaMapperException>().WithMessage("*Unmapped property 'Status'*");
    }

    // ── CH07 ─────────────────────────────────────────────────────────────────
    private class Ch07Source { public int V { get; set; } }
    private record Ch07Dest(float V);

    [Fact]
    public void CH07_CtorParam_ReflectionWidening_StillWorks()
    {
        var config = ConfigFor<Ch07Source, Ch07Dest>();

        config.CreateMapper().Map<Ch07Source, Ch07Dest>(new Ch07Source { V = 3 }).V.Should().Be(3f);

        var act = () => config.AssertConfigurationIsValid();
        act.Should().NotThrow();
    }

    // ── CH08 ─────────────────────────────────────────────────────────────────
    private class Ch08Source { public int Id { get; set; } }
    private record Ch08Dest(int Id, string? Extra);

    [Fact]
    public void CH08_ConditionOnlyConfig_OnCtorParamWithoutSource_Builds()
    {
        var mapper = MapperFor<Ch08Source, Ch08Dest>(map => map.ForMember(d => d.Extra, o => o.Condition(_ => true)));

        var result = mapper.Map<Ch08Source, Ch08Dest>(new Ch08Source { Id = 4 });

        result.Id.Should().Be(4);
        result.Extra.Should().BeNull();
    }

    // ── CH09 ─────────────────────────────────────────────────────────────────
    private class Ch09Source { public int Id { get; set; } public string Name { get; set; } = ""; }
    private record Ch09Dest(int Id, string Name);

    [Fact]
    public void CH09_RecordDestination_MapOntoExisting_ReturnsNewInstance()
    {
        var mapper = MapperFor<Ch09Source, Ch09Dest>();
        var existing = new Ch09Dest(1, "old");

        var returned = mapper.Map(new Ch09Source { Id = 2, Name = "new" }, existing);

        returned.Should().NotBeSameAs(existing);
        returned.Should().Be(new Ch09Dest(2, "new"));
        existing.Should().Be(new Ch09Dest(1, "old"));
    }
}
