using DeltaMapper.UnitTests.TestModels;
using FluentAssertions;
using Xunit;

namespace DeltaMapper.UnitTests;

public class ReverseMapTests
{
    // R-01: ReverseMap registers the inverse mapping so Map<UserDto, User> works
    [Fact]
    public void ReverseMap_RegistersInverseMapping()
    {
        var config = MapperConfiguration.Create(cfg =>
            cfg.AddProfile<R01Profile>());
        var mapper = config.CreateMapper();

        var dto = new UserDto { Id = 1, FirstName = "Alice", LastName = "Walker", Email = "alice@test.com", Age = 32 };

        var act = () => mapper.Map<UserDto, User>(dto);
        act.Should().NotThrow();

        var user = mapper.Map<UserDto, User>(dto);
        user.Should().NotBeNull();
    }

    private class R01Profile : Profile
    {
        public R01Profile()
        {
            CreateMap<User, UserDto>().ReverseMap();
        }
    }

    // R-02: Convention properties map correctly in both forward and reverse directions
    [Fact]
    public void ReverseMap_ConventionPropertiesMapBothDirections()
    {
        var config = MapperConfiguration.Create(cfg =>
            cfg.AddProfile<R02Profile>());
        var mapper = config.CreateMapper();

        // Forward: User -> UserDto
        var user = new User { Id = 2, FirstName = "Bob", LastName = "Ross", Email = "bob@test.com", Age = 55 };
        var dto = mapper.Map<User, UserDto>(user);

        dto.Id.Should().Be(2);
        dto.FirstName.Should().Be("Bob");
        dto.LastName.Should().Be("Ross");
        dto.Email.Should().Be("bob@test.com");
        dto.Age.Should().Be(55);

        // Reverse: UserDto -> User
        var roundTripped = mapper.Map<UserDto, User>(dto);

        roundTripped.Id.Should().Be(2);
        roundTripped.FirstName.Should().Be("Bob");
        roundTripped.LastName.Should().Be("Ross");
        roundTripped.Email.Should().Be("bob@test.com");
        roundTripped.Age.Should().Be(55);
    }

    private class R02Profile : Profile
    {
        public R02Profile()
        {
            CreateMap<User, UserDto>().ReverseMap();
        }
    }

    // R-03: A custom ForMember resolver on the forward map is NOT applied in reverse
    [Fact]
    public void ReverseMap_CustomResolverNotAppliedInReverse()
    {
        var config = MapperConfiguration.Create(cfg =>
            cfg.AddProfile<R03Profile>());
        var mapper = config.CreateMapper();

        // Forward: User -> UserSummaryDto — FullName is set via custom resolver
        var user = new User { Id = 3, FirstName = "Clara", LastName = "Oswald", Email = "clara@test.com", Age = 26 };
        var summary = mapper.Map<User, UserSummaryDto>(user);
        summary.FullName.Should().Be("Clara Oswald");

        // UserSummaryDto -> User: FullName matches nothing on User, so FirstName and LastName stay default
        var roundTripped = mapper.Map<UserSummaryDto, User>(summary);

        // Convention only — User has no "FullName" property so it stays default
        roundTripped.FirstName.Should().Be(string.Empty);
        roundTripped.LastName.Should().Be(string.Empty);

        // Properties that exist in both (Id, Email) are still mapped by convention
        roundTripped.Id.Should().Be(3);
        roundTripped.Email.Should().Be("clara@test.com");
    }

    private class R03Profile : Profile
    {
        public R03Profile()
        {
            CreateMap<User, UserSummaryDto>()
                .ForMember(d => d.FullName, o => o.MapFrom(s => $"{s.FirstName} {s.LastName}"))
                .ReverseMap();
        }
    }

    private class Left
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
    }

    private class Right
    {
        public int Id { get; set; }
        public string Label { get; set; } = string.Empty;
    }

    private class ForwardWithReverseProfile : Profile
    {
        public ForwardWithReverseProfile() => CreateMap<Left, Right>()
            .ForMember(r => r.Label, o => o.MapFrom(l => l.Name))
            .ReverseMap();
    }

    private class ExplicitReverseProfile : Profile
    {
        public ExplicitReverseProfile() => CreateMap<Right, Left>()
            .ForMember(l => l.Name, o => o.MapFrom(r => "explicit-" + r.Label));
    }

    private class ExplicitReverseBeforeForwardProfile : Profile
    {
        public ExplicitReverseBeforeForwardProfile()
        {
            CreateMap<Right, Left>().ForMember(l => l.Name, o => o.MapFrom(r => "explicit-" + r.Label));
            CreateMap<Left, Right>().ForMember(r => r.Label, o => o.MapFrom(l => l.Name)).ReverseMap();
        }
    }

    private class ExplicitReverseAfterForwardProfile : Profile
    {
        public ExplicitReverseAfterForwardProfile()
        {
            CreateMap<Left, Right>().ForMember(r => r.Label, o => o.MapFrom(l => l.Name)).ReverseMap();
            CreateMap<Right, Left>().ForMember(l => l.Name, o => o.MapFrom(r => "explicit-" + r.Label));
        }
    }

    // An explicit CreateMap<B,A> is the only way to customise the reverse, so it must beat the generated one
    [Fact]
    public void ReverseMap_ExplicitMapOfTheReversePairAfterItInTheSameProfileWins()
    {
        var mapper = MapperConfiguration.Create(cfg => cfg.AddProfile<ExplicitReverseAfterForwardProfile>()).CreateMapper();

        mapper.Map<Right, Left>(new Right { Id = 1, Label = "x" }).Name.Should().Be("explicit-x");
    }

    [Fact]
    public void ReverseMap_ExplicitMapOfTheReversePairBeforeItInTheSameProfileWins()
    {
        var mapper = MapperConfiguration.Create(cfg => cfg.AddProfile<ExplicitReverseBeforeForwardProfile>()).CreateMapper();

        mapper.Map<Right, Left>(new Right { Id = 1, Label = "x" }).Name.Should().Be("explicit-x");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ReverseMap_ExplicitMapOfTheReversePairInAnotherProfileWinsInEitherProfileOrder(bool reverseProfileFirst)
    {
        var config = MapperConfiguration.Create(cfg =>
        {
            if (reverseProfileFirst)
            {
                cfg.AddProfile<ExplicitReverseProfile>();
                cfg.AddProfile<ForwardWithReverseProfile>();
            }
            else
            {
                cfg.AddProfile<ForwardWithReverseProfile>();
                cfg.AddProfile<ExplicitReverseProfile>();
            }
        });

        var left = config.CreateMapper().Map<Right, Left>(new Right { Id = 1, Label = "x" });

        left.Name.Should().Be("explicit-x");
    }

    private class BothDirectionsExplicitProfile : Profile
    {
        public BothDirectionsExplicitProfile()
        {
            CreateMap<Left, Right>().ForMember(r => r.Label, o => o.MapFrom(l => "forward-" + l.Name)).ReverseMap();
            CreateMap<Right, Left>().ForMember(l => l.Name, o => o.MapFrom(r => "backward-" + r.Label)).ReverseMap();
        }
    }

    [Fact]
    public void ReverseMap_BothDirectionsExplicitKeepsBothCustomisations()
    {
        var mapper = MapperConfiguration.Create(cfg => cfg.AddProfile<BothDirectionsExplicitProfile>()).CreateMapper();

        mapper.Map<Left, Right>(new Left { Name = "x" }).Label.Should().Be("forward-x");
        mapper.Map<Right, Left>(new Right { Label = "x" }).Name.Should().Be("backward-x");
    }

    private class SamePairProfile : Profile
    {
        public SamePairProfile() => CreateMap<Left, Left>().ForMember(l => l.Id, o => o.Ignore()).ReverseMap();
    }

    [Fact]
    public void ReverseMap_OfASelfMapKeepsTheForwardCustomisation()
    {
        var mapper = MapperConfiguration.Create(cfg => cfg.AddProfile<SamePairProfile>()).CreateMapper();

        var copy = mapper.Map<Left, Left>(new Left { Id = 5, Name = "x" });

        copy.Id.Should().Be(0);
        copy.Name.Should().Be("x");
    }

    private class Narrow
    {
        public int Id { get; set; }
    }

    private class Wide
    {
        public int Id { get; set; }
        public string Extra { get; set; } = string.Empty;
    }

    private class ExplicitMemberListProfile : Profile
    {
        public ExplicitMemberListProfile()
        {
            CreateMap<Wide, Narrow>().ReverseMap();
            CreateMap<Narrow, Wide>(MemberList.None);
        }
    }

    [Fact]
    public void ReverseMap_ExplicitMapMemberListDecidesValidation()
    {
        var config = MapperConfiguration.Create(cfg => cfg.AddProfile<ExplicitMemberListProfile>());

        var act = () => config.AssertConfigurationIsValid();

        act.Should().NotThrow();
    }

    private class PlainForwardProfile : Profile
    {
        public PlainForwardProfile() => CreateMap<Left, Right>().ForMember(r => r.Label, o => o.MapFrom(l => l.Name));
    }

    [Fact]
    public void ReverseMap_OfAReplacedRegistrationRegistersNoReverse()
    {
        var config = MapperConfiguration.Create(cfg =>
        {
            cfg.AddProfile<ForwardWithReverseProfile>();
            cfg.AddProfile<PlainForwardProfile>();
        });

        var act = () => config.CreateMapper().Map<Right, Left>(new Right { Id = 1, Label = "x" });

        act.Should().Throw<DeltaMapperException>().WithMessage("*No mapping registered from*");
    }

    [Fact]
    public void ReverseMap_OfTheSurvivingRegistrationStillRegistersTheReverse()
    {
        var config = MapperConfiguration.Create(cfg =>
        {
            cfg.AddProfile<PlainForwardProfile>();
            cfg.AddProfile<ForwardWithReverseProfile>();
        });

        var left = config.CreateMapper().Map<Right, Left>(new Right { Id = 1, Label = "x" });

        left.Id.Should().Be(1);
    }

    [Fact]
    public void ReverseMap_ExplicitMapOfTheReversePairShapesProjectTo()
    {
        var mapper = MapperConfiguration.Create(cfg => cfg.AddProfile<ExplicitReverseAfterForwardProfile>()).CreateMapper();
        var source = new[] { new Right { Id = 1, Label = "x" } }.AsQueryable();

        var projected = mapper.ProjectTo<Right, Left>(source).Single();

        projected.Name.Should().Be("explicit-x");
    }
}
