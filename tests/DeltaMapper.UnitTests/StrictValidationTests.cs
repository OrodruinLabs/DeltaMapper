using FluentAssertions;
using Xunit;

namespace DeltaMapper.UnitTests;

/// <summary>AssertConfigurationIsValid(ValidationRules) adds opt-in rules; the plain call keeps its meaning.</summary>
public class StrictValidationTests
{
    private class Order { public int Id { get; set; } }
    private class OrderDto { public int Id { get; set; } }

    private class FirstProfile : Profile
    {
        public FirstProfile() => CreateMap<Order, OrderDto>();
    }

    private class SecondProfile : Profile
    {
        public SecondProfile() => CreateMap<Order, OrderDto>();
    }

    private class TwiceInOneProfile : Profile
    {
        public TwiceInOneProfile()
        {
            CreateMap<Order, OrderDto>();
            CreateMap<Order, OrderDto>();
        }
    }

    private class ForwardWithReverseProfile : Profile
    {
        public ForwardWithReverseProfile() => CreateMap<Order, OrderDto>().ReverseMap();
    }

    private class ExplicitReverseProfile : Profile
    {
        public ExplicitReverseProfile() => CreateMap<OrderDto, Order>();
    }

    [Fact]
    public void DuplicateMaps_TwoProfilesRegisteringOnePair_ReportsBothProfileNames()
    {
        var config = MapperConfiguration.Create(cfg => cfg.AddProfile<FirstProfile>().AddProfile<SecondProfile>());

        var act = () => config.AssertConfigurationIsValid(ValidationRules.DuplicateMaps);

        act.Should().Throw<DeltaMapperException>()
            .WithMessage("*Order*OrderDto*FirstProfile*SecondProfile*");
    }

    [Fact]
    public void DuplicateMaps_TwoCreateMapCallsInOneProfile_ReportsThePair()
    {
        var config = MapperConfiguration.Create(cfg => cfg.AddProfile<TwiceInOneProfile>());

        var act = () => config.AssertConfigurationIsValid(ValidationRules.DuplicateMaps);

        act.Should().Throw<DeltaMapperException>().WithMessage("*Order*OrderDto*TwiceInOneProfile*");
    }

    [Fact]
    public void DuplicateMaps_SameProfileTypeAddedTwice_ReportsThePair()
    {
        var config = MapperConfiguration.Create(cfg => cfg.AddProfile<FirstProfile>().AddProfile<FirstProfile>());

        var act = () => config.AssertConfigurationIsValid(ValidationRules.DuplicateMaps);

        act.Should().Throw<DeltaMapperException>().WithMessage("*Order*OrderDto*FirstProfile*FirstProfile*");
    }

    [Fact]
    public void DuplicateMaps_ExplicitReverseBesideReverseMap_IsNotReported()
    {
        // The explicit OrderDto -> Order map takes precedence over the convention reverse; nothing is registered twice.
        var config = MapperConfiguration.Create(cfg => cfg
            .AddProfile<ForwardWithReverseProfile>()
            .AddProfile<ExplicitReverseProfile>());

        var act = () => config.AssertConfigurationIsValid(ValidationRules.DuplicateMaps);

        act.Should().NotThrow();
    }

    [Fact]
    public void DuplicateMaps_EveryPairRegisteredOnce_DoesNotThrow()
    {
        var config = MapperConfiguration.Create(cfg => cfg.AddProfile<ForwardWithReverseProfile>());

        var act = () => config.AssertConfigurationIsValid(ValidationRules.DuplicateMaps);

        act.Should().NotThrow();
    }

    [Fact]
    public void DuplicateMaps_PlainAssertAndDefaultRules_StillPass()
    {
        var config = MapperConfiguration.Create(cfg => cfg.AddProfile<FirstProfile>().AddProfile<SecondProfile>());

        var plain = () => config.AssertConfigurationIsValid();
        var defaults = () => config.AssertConfigurationIsValid(ValidationRules.Default);

        plain.Should().NotThrow();
        defaults.Should().NotThrow();
    }

    [Fact]
    public void DuplicateMaps_ReportedTogetherWithDefaultErrors_InOneException()
    {
        var config = MapperConfiguration.Create(cfg => cfg.AddProfile<UnmappedAndDuplicateProfile>());

        var act = () => config.AssertConfigurationIsValid(ValidationRules.DuplicateMaps);

        act.Should().Throw<DeltaMapperException>()
            .WithMessage("*2 errors*Unmapped property 'Extra'*registered 2 times*");
    }

    private class ExtraDto { public int Id { get; set; } public int Extra { get; set; } }

    private class UnmappedAndDuplicateProfile : Profile
    {
        public UnmappedAndDuplicateProfile()
        {
            CreateMap<Order, ExtraDto>();
            CreateMap<Order, ExtraDto>();
        }
    }
}
