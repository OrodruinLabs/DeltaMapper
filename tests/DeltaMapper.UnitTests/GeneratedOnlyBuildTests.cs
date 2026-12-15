using DeltaMapper.Runtime;
using DeltaMapper.UnitTests.TestModels;
using FluentAssertions;
using Xunit;

namespace DeltaMapper.UnitTests;

/// <summary>Build decides from its own configuration whether a build with no profile is allowed.</summary>
[Collection(TestCollections.SharedStatics)]
public class GeneratedOnlyBuildTests : IDisposable
{
    public GeneratedOnlyBuildTests() => GeneratedMapRegistry.Clear();

    public void Dispose() => GeneratedMapRegistry.Clear();

    private static void RegisterUserMap()
        => GeneratedMapRegistry.RegisterFactory<User, UserDto>(user => new UserDto { Id = user.Id, Email = user.Email });

    [Fact]
    public void Build_WithNothingRegistered_StillThrows()
    {
        var act = () => MapperConfiguration.Create(builder => { });

        act.Should().Throw<DeltaMapperException>().WithMessage("*no type maps*");
    }

    [Fact]
    public void Build_WithMapsRegisteredButNoOptIn_Throws()
    {
        RegisterUserMap();

        var act = () => MapperConfiguration.Create(builder => { });

        act.Should().Throw<DeltaMapperException>().WithMessage("*no type maps*");
    }

    [Fact]
    public void Build_WithUseGeneratedMaps_SucceedsWithEmptyRegistry()
    {
        var act = () => MapperConfiguration.Create(builder => builder.UseGeneratedMaps());

        act.Should().NotThrow();
    }

    [Fact]
    public void Build_WithUseGeneratedMaps_CompilesNoRuntimeMaps()
    {
        RegisterUserMap();

        var config = MapperConfiguration.Create(builder => builder.UseGeneratedMaps());

        config.HasCompiledMaps.Should().BeFalse();
        config.GetTypeMaps().Should().BeEmpty();
    }

    [Fact]
    public void AssertConfigurationIsValid_EveryRuleOnAGeneratedOnlyConfiguration_Passes()
    {
        RegisterUserMap();
        var config = MapperConfiguration.Create(builder => builder.UseGeneratedMaps());

        var act = () => config.AssertConfigurationIsValid(ValidationRules.Strict);

        act.Should().NotThrow();
    }

    [Fact]
    public void Map_PairRegisteredAfterBuild_Maps()
    {
        var mapper = MapperConfiguration.Create(builder => builder.UseGeneratedMaps()).CreateMapper();

        RegisterUserMap();

        mapper.Map<UserDto>(new User { Id = 8, Email = "late@b.c" }).Should().BeEquivalentTo(new UserDto { Id = 8, Email = "late@b.c" });
    }
}
