using DeltaMapper.Configuration;
using FluentAssertions;
using Xunit;

namespace DeltaMapper.UnitTests;

/// <summary>
/// MemberList.Both checks the destination side and the source side of a map in one pass.
/// </summary>
public class MemberListBothTests
{
    public class Src { public int Id { get; set; } public string Name { get; set; } = ""; }
    public class Dst { public int Id { get; set; } public string Name { get; set; } = ""; }
    public class SrcExtra { public int Id { get; set; } public string Extra { get; set; } = ""; }
    public class DstMissing { public int Id { get; set; } public string Missing { get; set; } = ""; }
    public record InitRec(int Id) { public string? Missing { get; init; } }
    public class Named { public string Name { get; set; } = ""; }
    public record Labelled(string Label);
    public class Born { public DateTime When { get; set; } }
    public class BornText { public string When { get; set; } = ""; }

    private sealed class MapsProfile : Profile
    {
        public MapsProfile(Action<MapsProfile> configure) => configure(this);
        public IMappingExpression<TSrc, TDst> Add<TSrc, TDst>(MemberList list) => CreateMap<TSrc, TDst>(list);
    }

    private static MapperConfiguration Config(Action<MapsProfile> maps, Action<MapperConfigurationBuilder>? builder = null)
        => MapperConfiguration.Create(cfg =>
        {
            builder?.Invoke(cfg);
            cfg.AddProfile(new MapsProfile(maps));
        });

    [Fact]
    public void Both_IsLastValue_OthersUnchanged()
    {
        ((int)MemberList.Destination).Should().Be(0);
        ((int)MemberList.Source).Should().Be(1);
        ((int)MemberList.None).Should().Be(2);
        ((int)MemberList.Both).Should().Be(3);
    }

    [Fact]
    public void Both_ReportsBothSides()
    {
        var config = Config(p => p.Add<SrcExtra, DstMissing>(MemberList.Both));

        var act = () => config.AssertConfigurationIsValid();

        act.Should().Throw<DeltaMapperException>()
            .WithMessage("Configuration validation failed with 2 errors:*")
            .WithMessage("*Unmapped property 'Missing' on destination type 'DstMissing' (source: 'SrcExtra').*")
            .WithMessage("*Unconsumed source property 'Extra' on source type 'SrcExtra' (destination: 'DstMissing').*");
    }

    [Fact]
    public void Both_Passes_WhenAllLinesUp()
    {
        var config = Config(p => p.Add<Src, Dst>(MemberList.Both));

        config.Invoking(c => c.AssertConfigurationIsValid()).Should().NotThrow();
    }

    [Fact]
    public void Both_CoversCtorParametersAndInitProperties()
    {
        var config = Config(p => p.Add<Src, InitRec>(MemberList.Both).ForMember(d => d.Id, o => o.MapFrom(s => s.Id + s.Name.Length)));

        var act = () => config.AssertConfigurationIsValid();

        act.Should().Throw<DeltaMapperException>()
            .WithMessage("Configuration validation failed with 1 error:*")
            .WithMessage("*Unmapped property 'Missing' on destination type 'InitRec'*");
    }

    [Fact]
    public void MapFrom_OnCtorParameter_ConsumesItsSource()
    {
        var config = Config(p => p.Add<Named, Labelled>(MemberList.Source).ForMember(d => d.Label, o => o.MapFrom(s => s.Name)));

        config.Invoking(c => c.AssertConfigurationIsValid()).Should().NotThrow();
    }

    [Fact]
    public void Validation_DoesNotBuildProjections()
    {
        var config = Config(
            p => p.Add<Born, BornText>(MemberList.Both),
            cfg => cfg.CreateTypeConverter<DateTime, string>(d => d.ToString("O")));

        config.Invoking(c => c.AssertConfigurationIsValid()).Should().NotThrow();
        config.Invoking(c => c.GetProjection<Born, BornText>()).Should().Throw<DeltaMapperException>();
    }
}
