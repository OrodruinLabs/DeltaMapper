using FluentAssertions;
using Xunit;

namespace DeltaMapper.UnitTests;

public class NullSubstituteNullValueTests
{
    private class Source { public int? Count { get; set; } public string? Name { get; set; } }
    private class SettableDest { public int Count { get; set; } }
    private record PositionalDest(int Count);
    private class NoSourceDest { public int Extra { get; set; } = 5; }
    private class NullableDest { public int? Count { get; set; } public string? Name { get; set; } }

    private class NullSubstituteProfile : Profile
    {
        public NullSubstituteProfile()
        {
            // Null is passed on purpose: the substitute is a null value.
            CreateMap<Source, SettableDest>().ForMember(d => d.Count, o => o.NullSubstitute(null!));
            CreateMap<Source, PositionalDest>().ForMember(d => d.Count, o => o.NullSubstitute(null!));
            CreateMap<Source, NoSourceDest>().ForMember(d => d.Extra, o => o.NullSubstitute(null!));
            CreateMap<Source, NullableDest>()
                .ForMember(d => d.Count, o => o.NullSubstitute(null!))
                .ForMember(d => d.Name, o => o.NullSubstitute(null!));
        }
    }

    private static IMapper Mapper() => MapperConfiguration.Create(cfg => cfg.AddProfile<NullSubstituteProfile>()).CreateMapper();

    [Fact]
    public void Null_source_with_a_null_substitute_gives_default_on_a_settable_property()
    {
        var result = Mapper().Map<Source, SettableDest>(new Source { Count = null });

        result.Count.Should().Be(0);
    }

    [Fact]
    public void Null_source_with_a_null_substitute_resets_the_property_of_an_existing_destination()
    {
        var existing = new SettableDest { Count = 5 };

        Mapper().Map(new Source { Count = null }, existing);

        existing.Count.Should().Be(0);
    }

    [Fact]
    public void Null_source_with_a_null_substitute_gives_default_to_a_constructor_parameter()
    {
        var result = Mapper().Map<Source, PositionalDest>(new Source { Count = null });

        result.Count.Should().Be(0);
    }

    [Fact]
    public void Present_source_value_wins_over_a_null_substitute()
    {
        var result = Mapper().Map<Source, SettableDest>(new Source { Count = 7 });

        result.Count.Should().Be(7);
    }

    [Fact]
    public void A_null_substitute_on_a_member_with_no_source_gives_default()
    {
        var result = Mapper().Map<Source, NoSourceDest>(new Source());

        result.Extra.Should().Be(0);
    }

    [Fact]
    public void A_null_substitute_keeps_a_nullable_value_member_null()
    {
        var result = Mapper().Map<Source, NullableDest>(new Source { Count = null });

        result.Count.Should().BeNull();
    }

    [Fact]
    public void A_null_substitute_keeps_a_reference_member_null()
    {
        var result = Mapper().Map<Source, NullableDest>(new Source { Name = null });

        result.Name.Should().BeNull();
    }
}
