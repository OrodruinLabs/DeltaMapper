using DeltaMapper.TestFixtures;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace DeltaMapper.UnitTests;

/// <summary>An error a profile's constructor throws reaches the caller as it was thrown.</summary>
public class ProfileConstructorErrorTests
{
    public class Home { public string City { get; set; } = ""; }

    public class Guest { public string City { get; set; } = ""; }

    public class GuestDto { public Home Home { get; set; } = new(); }

    /// <summary>Refused only on a thread that asks, as other tests scan this assembly too.</summary>
    public sealed class RefusedProfile : Profile
    {
        [ThreadStatic] internal static bool Refuses;

        public RefusedProfile()
        {
            if (Refuses)
                CreateMap<Guest, GuestDto>().ForMember(d => d.Home.City, o => o.MapFrom(s => s.City));
        }
    }

    public static TheoryData<string, Action> WaysToAdd() => new()
    {
        { "AddProfile<T>", () => MapperConfiguration.Create(cfg => cfg.AddProfile<RefusedProfile>()) },
        { "AddDeltaMapper", () => new ServiceCollection().AddDeltaMapper(cfg => cfg.AddProfile<RefusedProfile>()) },
        { "an assembly scan", () => MapperConfiguration.Create(cfg => cfg.AddProfilesFromAssemblyContaining<RefusedProfile>()) },
    };

    [Theory]
    [MemberData(nameof(WaysToAdd))]
    public void A_refused_ForMember_in_a_profile_throws_its_own_error(string way, Action add)
    {
        RefusedProfile.Refuses = true;
        try
        {
            add.Should().Throw<ArgumentException>(way).WithMessage("*MapFrom on 'Home'*").Which.StackTrace.Should().Contain(nameof(RefusedProfile));
        }
        finally
        {
            RefusedProfile.Refuses = false;
        }
    }

    [Fact]
    public void A_FileNotFoundException_from_a_profile_in_a_referenced_assembly_is_not_swallowed()
    {
        MissingFileProfile.Throws = true;
        try
        {
            var scan = () => MapperConfiguration.Create(cfg =>
                cfg.AddProfilesFromAssembly(typeof(ProfileConstructorErrorTests).Assembly, includeReferencedAssemblies: true));

            scan.Should().Throw<FileNotFoundException>().WithMessage("*the profile's own file is missing*");
        }
        finally
        {
            MissingFileProfile.Throws = false;
        }
    }
}
