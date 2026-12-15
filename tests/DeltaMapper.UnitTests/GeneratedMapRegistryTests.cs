using DeltaMapper.Runtime;
using DeltaMapper.UnitTests.TestModels;
using FluentAssertions;
using Xunit;

namespace DeltaMapper.UnitTests;

[Collection(TestCollections.SharedStatics)]

/// <summary>GeneratedMapRegistry, the runtime bridge for source-generated delegates; each test clears it.</summary>
public class GeneratedMapRegistryTests : IDisposable
{
    public GeneratedMapRegistryTests()
    {
        // Clear before each test to ensure clean state
        GeneratedMapRegistry.Clear();
    }

    public void Dispose()
    {
        // Clear after each test to prevent state leakage to parallel test classes
        GeneratedMapRegistry.Clear();
    }

    [Fact]
    public void GR01_Register_ThenTryGetGeneric_ReturnsRegisteredDelegate()
    {
        Action<User, UserDto> expectedDelegate = (src, dst) =>
        {
            dst.Id = src.Id;
            dst.FirstName = src.FirstName;
        };

        GeneratedMapRegistry.Register(expectedDelegate);

        var found = GeneratedMapRegistry.TryGet<User, UserDto>(out var retrieved);

        found.Should().BeTrue();
        retrieved.Should().BeSameAs(expectedDelegate);
    }

    [Fact]
    public void GR02_TryGet_WhenNotRegistered_ReturnsFalseAndNullOut()
    {
        var found = GeneratedMapRegistry.TryGet<User, UserSummaryDto>(out var retrieved);

        found.Should().BeFalse();
        retrieved.Should().BeNull();
    }

    [Fact]
    public void GR03_TryGetNonGeneric_WhenRegistered_ReturnsInvocableAction()
    {
        var invoked = false;
        Action<User, UserDto> expectedDelegate = (src, dst) => { dst.Id = src.Id; invoked = true; };
        GeneratedMapRegistry.Register(expectedDelegate);

        var found = GeneratedMapRegistry.TryGet(typeof(User), typeof(UserDto), out var retrieved);

        found.Should().BeTrue();
        retrieved.Should().NotBeNull();

        // Verify the boxed wrapper correctly delegates to the original action
        var user = new User { Id = 42, FirstName = "Test" };
        var dto = new UserDto();
        retrieved!(user, dto);
        dto.Id.Should().Be(42);
        invoked.Should().BeTrue();
    }

    // The registry-plus-configuration test lives in SourceGen.Tests, away from static state shared across classes

    [Fact]
    public void GR05_Register_OverwritesPreviousDelegate()
    {
        var firstCallCount = 0;
        var secondCallCount = 0;

        Action<User, UserDto> first = (src, dst) => firstCallCount++;
        Action<User, UserDto> second = (src, dst) => secondCallCount++;

        GeneratedMapRegistry.Register(first);
        GeneratedMapRegistry.Register(second); // overwrite

        GeneratedMapRegistry.TryGet<User, UserDto>(out var retrieved);
        retrieved.Should().BeSameAs(second, "the second registration should overwrite the first");
    }

    [Fact]
    public void GR06_RegisterFactory_ThenTryGetFactory_ReturnsRegisteredDelegate()
    {
        Func<User, UserDto> factory = src => new UserDto { Id = src.Id, FirstName = src.FirstName };

        GeneratedMapRegistry.RegisterFactory(factory);

        var found = GeneratedMapRegistry.TryGetFactory<User, UserDto>(out var retrieved);

        found.Should().BeTrue();
        retrieved.Should().BeSameAs(factory);
    }

    [Fact]
    public void GR07_TryGetFactory_WhenNotRegistered_ReturnsFalse()
    {
        var found = GeneratedMapRegistry.TryGetFactory<User, UserSummaryDto>(out var retrieved);

        found.Should().BeFalse();
        retrieved.Should().BeNull();
    }

    [Fact]
    public void GR06b_TryGetFactoryNonGeneric_WhenRegistered_ReturnsInvocableFactory()
    {
        GeneratedMapRegistry.RegisterFactory<User, UserDto>(src => new UserDto { Id = src.Id, FirstName = src.FirstName });

        var found = GeneratedMapRegistry.TryGetFactory(typeof(User), typeof(UserDto), out var retrieved);

        found.Should().BeTrue();
        var dto = (UserDto)retrieved!(new User { Id = 42, FirstName = "Test" });
        dto.Id.Should().Be(42);
        dto.FirstName.Should().Be("Test");
    }

    [Fact]
    public void GR07b_TryGetFactoryNonGeneric_WhenNotRegistered_ReturnsFalse()
    {
        var found = GeneratedMapRegistry.TryGetFactory(typeof(User), typeof(UserSummaryDto), out var retrieved);

        found.Should().BeFalse();
        retrieved.Should().BeNull();
    }

    [Fact]
    public void GR07c_Clear_RemovesTheFactoryFromTheNonGenericLookup()
    {
        GeneratedMapRegistry.RegisterFactory<User, UserDto>(src => new UserDto());

        GeneratedMapRegistry.Clear();

        GeneratedMapRegistry.TryGetFactory(typeof(User), typeof(UserDto), out _).Should().BeFalse();
    }

    [Fact]
    public void GR08_FastPath_UsesFactory_WhenNoCompiledMapForTypePair()
    {
        // Register a factory — simulating what [ModuleInitializer] does
        Func<User, UserDto> factory = src => new UserDto { Id = src.Id, FirstName = src.FirstName };
        GeneratedMapRegistry.RegisterFactory(factory);

        // An unrelated profile satisfies Build; User -> UserDto is served by the generated factory
        var config = MapperConfiguration.Create(cfg =>
            cfg.AddProfile<UserSummaryProfile>());
        var mapper = config.CreateMapper();

        // Map should use the fast path (factory)
        var user = new User { Id = 99, FirstName = "FastPath" };
        var result = mapper.Map<User, UserDto>(user);

        result.Id.Should().Be(99);
        result.FirstName.Should().Be("FastPath");
    }

    [Fact]
    public void GR09_FastPath_NotUsed_WhenCompiledMapExists()
    {
        // Register a factory that returns wrong data
        Func<User, UserDto> factory = src => new UserDto { Id = -1, FirstName = "WRONG" };
        GeneratedMapRegistry.RegisterFactory(factory);

        // Create config WITH a profile — compiled map should take precedence
        var config = MapperConfiguration.Create(cfg =>
        {
            cfg.AddProfile(new TestUserProfile());
        });
        var mapper = config.CreateMapper();

        var user = new User { Id = 42, FirstName = "Correct" };
        var result = mapper.Map<User, UserDto>(user);

        // Should use compiled map (profile), NOT the factory
        result.Id.Should().Be(42);
        result.FirstName.Should().Be("Correct");
    }

    [Fact]
    public void AMapRegisteredForADestinationNoInstanceCanBeMadeOf_ThrowsInsteadOfMappingOntoNull()
    {
        GeneratedMapRegistry.Register<User, int?>((user, id) => { });
        var mapper = MapperConfiguration.Create(cfg => cfg.UseGeneratedMaps()).CreateMapper();

        var act = () => mapper.Map(new User(), typeof(User), typeof(int?));

        act.Should().Throw<InvalidOperationException>().WithMessage("*Cannot create an instance*");
    }
}

file class TestUserProfile : Profile
{
    public TestUserProfile() => CreateMap<User, UserDto>();
}
