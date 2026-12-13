using FluentAssertions;
using Xunit;

namespace DeltaMapper.UnitTests;

public class NullSubstituteNullValueTests
{
    private class Source { public int? Count { get; set; } public int? Wide { get; set; } public Guid? Token { get; set; } public string? Name { get; set; } }
    private class SettableDest { public int Count { get; set; } }
    private record PositionalDest(int Count);
    private class WideDest { public long Wide { get; set; } }
    private class TokenIntDest { public int Token { get; set; } }
    private class NameIntDest { public int Name { get; set; } }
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
            CreateMap<Source, WideDest>().ForMember(d => d.Wide, o => o.NullSubstitute(null!));
            CreateMap<Source, TokenIntDest>().ForMember(d => d.Token, o => o.NullSubstitute(null!));
            CreateMap<Source, NameIntDest>().ForMember(d => d.Name, o => o.NullSubstitute(null!));
            CreateMap<Source, NullableDest>()
                .ForMember(d => d.Count, o => o.NullSubstitute(null!))
                .ForMember(d => d.Name, o => o.NullSubstitute(null!));
        }
    }

    private static readonly MapperConfiguration Config = MapperConfiguration.Create(cfg => cfg.AddProfile<NullSubstituteProfile>());

    private static IMapper Mapper() => Config.CreateMapper();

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

    private static List<TDst> Project<TDst>(params Source[] rows)
        => rows.AsQueryable().Select(Config.GetProjection<Source, TDst>()).ToList();

    [Fact]
    public void ProjectTo_gives_default_for_a_null_source_row_with_a_null_substitute()
    {
        var result = Project<SettableDest>(new Source { Count = null }, new Source { Count = 7 });

        result.Select(r => r.Count).Should().Equal(0, 7);
    }

    [Fact]
    public void ProjectTo_gives_default_for_a_member_with_no_source_and_a_null_substitute()
    {
        var result = Project<NoSourceDest>(new Source());

        result.Single().Extra.Should().Be(0);
    }

    [Fact]
    public void ProjectTo_keeps_nullable_value_and_reference_members_null_with_a_null_substitute()
    {
        var result = Project<NullableDest>(new Source { Count = null, Name = null }).Single();

        (result.Count, result.Name).Should().Be((null, null));
    }

    [Fact]
    public void ProjectTo_gives_default_to_a_constructor_parameter_for_a_null_source_row_with_a_null_substitute()
    {
        var result = Project<PositionalDest>(new Source { Count = null }, new Source { Count = 7 });

        result.Select(r => r.Count).Should().Equal(0, 7);
    }

    [Fact]
    public void ProjectTo_gives_default_for_a_null_source_row_widened_to_a_larger_value_type()
    {
        var result = Project<WideDest>(new Source { Wide = null }, new Source { Wide = 7 });

        result.Select(r => r.Wide).Should().Equal(0L, 7L);
    }

    [Theory]
    [InlineData(typeof(NameIntDest), "String", "Int32")]
    [InlineData(typeof(TokenIntDest), "Guid?", "Int32")]
    public void ProjectTo_refuses_a_null_substitute_on_a_pair_with_no_conversion(Type destination, string from, string to)
    {
        var act = () => Config.GetProjection(typeof(Source), destination);

        act.Should().Throw<DeltaMapperException>().WithMessage($"*has no conversion from {from} to {to}*");
    }
}
