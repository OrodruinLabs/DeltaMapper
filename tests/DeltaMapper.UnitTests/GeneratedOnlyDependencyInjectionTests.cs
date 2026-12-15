using DeltaMapper.Runtime;
using DeltaMapper.UnitTests.TestModels;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace DeltaMapper.UnitTests;

/// <summary>AddDeltaMapper needs no profile when source-generated maps are registered.</summary>
[Collection(TestCollections.SharedStatics)]
public class GeneratedOnlyDependencyInjectionTests : IDisposable
{
    public GeneratedOnlyDependencyInjectionTests() => GeneratedMapRegistry.Clear();

    public void Dispose() => GeneratedMapRegistry.Clear();

    [Fact]
    public void AddDeltaMapper_WithOnlyGeneratedMaps_ResolvesIMapper()
    {
        GeneratedMapRegistry.RegisterFactory<User, UserDto>(user => new UserDto { Id = user.Id, Email = user.Email });
        var services = new ServiceCollection();
        services.AddDeltaMapper(cfg => cfg.UseGeneratedMaps());
        using var provider = services.BuildServiceProvider();

        var mapper = provider.GetRequiredService<IMapper>();

        mapper.Map<UserDto>(new User { Id = 4, Email = "a@b.c" }).Should().BeEquivalentTo(new UserDto { Id = 4, Email = "a@b.c" });
    }
}
