using FluentAssertions;
using Xunit;

namespace DeltaMapper.UnitTests;

public class NullableCoercionTests
{
    private class Source
    {
        public Guid? TrackingId { get; set; }
        public int? Count { get; set; }
        public DateTime? CreatedAt { get; set; }
        public bool? IsActive { get; set; }
    }

    private class Dest
    {
        public Guid TrackingId { get; set; }
        public int Count { get; set; }
        public DateTime CreatedAt { get; set; }
        public bool IsActive { get; set; }
    }

    private class NullableCoercionProfile : Profile
    {
        public NullableCoercionProfile()
        {
            CreateMap<Source, Dest>();
        }
    }

    [Fact]
    public void NullableGuid_to_Guid_with_value_maps_value()
    {
        var mapper = MapperConfiguration.Create(cfg => cfg.AddProfile<NullableCoercionProfile>()).CreateMapper();
        var id = Guid.NewGuid();
        var result = mapper.Map<Source, Dest>(new Source { TrackingId = id });
        Assert.Equal(id, result.TrackingId);
    }

    [Fact]
    public void NullableGuid_to_Guid_with_null_maps_default()
    {
        var mapper = MapperConfiguration.Create(cfg => cfg.AddProfile<NullableCoercionProfile>()).CreateMapper();
        var result = mapper.Map<Source, Dest>(new Source { TrackingId = null });
        Assert.Equal(Guid.Empty, result.TrackingId);
    }

    [Fact]
    public void NullableInt_to_int_with_null_maps_zero()
    {
        var mapper = MapperConfiguration.Create(cfg => cfg.AddProfile<NullableCoercionProfile>()).CreateMapper();
        var result = mapper.Map<Source, Dest>(new Source { Count = null });
        Assert.Equal(0, result.Count);
    }

    [Fact]
    public void NullableDateTime_to_DateTime_with_null_maps_default()
    {
        var mapper = MapperConfiguration.Create(cfg => cfg.AddProfile<NullableCoercionProfile>()).CreateMapper();
        var result = mapper.Map<Source, Dest>(new Source { CreatedAt = null });
        Assert.Equal(default(DateTime), result.CreatedAt);
    }

    [Fact]
    public void NullableBool_to_bool_with_null_maps_false()
    {
        var mapper = MapperConfiguration.Create(cfg => cfg.AddProfile<NullableCoercionProfile>()).CreateMapper();
        var result = mapper.Map<Source, Dest>(new Source { IsActive = null });
        Assert.False(result.IsActive);
    }

    [Fact]
    public void NullableInt_to_int_with_value_maps_value()
    {
        var mapper = MapperConfiguration.Create(cfg => cfg.AddProfile<NullableCoercionProfile>()).CreateMapper();
        var result = mapper.Map<Source, Dest>(new Source { Count = 42 });
        Assert.Equal(42, result.Count);
    }

    // ── A widened nullable numeric: null gives default, as the same-type pair does ─

    private class WidenSource { public int? Count { get; set; } }
    private class WidenSettable { public long Count { get; set; } }
    private record WidenPositional(long Count);
    private enum Level { None = 0, High = 5 }
    private class LevelDest { public Level Count { get; set; } }
    private class WidenBody { public int? Count { get; set; } }
    private class WidenEnvelope { public WidenBody? Body { get; set; } = new(); }

    private static IMapper WideningMapper() => MapperConfiguration.Create(cfg => cfg.AddProfile(new WideningProfile())).CreateMapper();

    private class WideningProfile : Profile
    {
        public WideningProfile()
        {
            CreateMap<WidenSource, WidenSettable>();
            CreateMap<WidenSource, WidenPositional>();
            CreateMap<WidenSource, LevelDest>();
            CreateMap<WidenEnvelope, WidenSettable>().IncludeMembers(s => s.Body!);
        }
    }

    [Fact]
    public void NullableInt_to_long_on_a_settable_property_with_null_maps_zero()
    {
        var result = WideningMapper().Map<WidenSource, WidenSettable>(new WidenSource { Count = null });

        result.Count.Should().Be(0);
    }

    [Fact]
    public void NullableInt_to_long_on_a_constructor_parameter_with_null_maps_zero()
    {
        var result = WideningMapper().Map<WidenSource, WidenPositional>(new WidenSource { Count = null });

        result.Count.Should().Be(0);
    }

    [Fact]
    public void NullableInt_to_long_on_an_included_member_with_null_maps_zero()
    {
        var result = WideningMapper().Map<WidenEnvelope, WidenSettable>(new WidenEnvelope { Body = new WidenBody { Count = null } });

        result.Count.Should().Be(0);
    }

    [Fact]
    public void NullableInt_to_an_enum_with_null_maps_default()
    {
        var result = WideningMapper().Map<WidenSource, LevelDest>(new WidenSource { Count = null });

        result.Count.Should().Be(Level.None);
    }

    // ── Pairs only a cast converts: Map leaves them unmapped; ProjectTo casts them ─

    private class FlagSource { public bool? Flag { get; set; } }
    private class FlagDest { public int Flag { get; set; } }

    [Theory]
    [InlineData(null)]
    [InlineData(true)]
    public void NullableBool_to_int_is_left_unmapped_by_Map(bool? flag)
    {
        var mapper = MapperConfiguration.Create(cfg => cfg.AddProfile(new FlagProfile())).CreateMapper();

        mapper.Map<FlagSource, FlagDest>(new FlagSource { Flag = flag }).Flag.Should().Be(0);
    }

    private class FlagProfile : Profile
    {
        public FlagProfile() => CreateMap<FlagSource, FlagDest>();
    }
}
