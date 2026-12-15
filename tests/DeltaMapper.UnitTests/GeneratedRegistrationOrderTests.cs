using DeltaMapper.Runtime;
using FluentAssertions;
using Xunit;
using static DeltaMapper.UnitTests.TestMappers;

namespace DeltaMapper.UnitTests;

/// <summary>A pair's action and factory register in either order, with the same route onto a destination.</summary>
[Collection(TestCollections.SharedStatics)]
public class GeneratedRegistrationOrderTests : IDisposable
{
    private const string Given = "given";
    private const string Existing = "existing";

    public void Dispose() => GeneratedMapRegistry.Clear();

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Map_SettableDestinationWithActionAndFactory_FillsTheExistingInstance(bool factoryFirst)
    {
        Register<SettableDestination>(
            factoryFirst, (s, d) => d.Name = s.Name, s => new SettableDestination { Name = "factory" });
        var existing = new SettableDestination { Name = Existing };

        var result = MapperFor(p => p.Add<RuntimeSource, RuntimeDestination>()).Map(new GeneratedSource { Name = Given }, existing);

        result.Should().BeSameAs(existing, "a settable destination is filled in place by the action");
        result.Name.Should().Be(Given);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Map_InitOnlyDestinationWithActionAndFactory_ReturnsTheFactoryBuiltInstance(bool factoryFirst)
    {
        Register<InitOnlyDestination>(
            factoryFirst, (_, _) => { }, s => new InitOnlyDestination { Name = s.Name });
        var existing = new InitOnlyDestination { Name = Existing };

        var result = MapperFor(p => p.Add<RuntimeSource, RuntimeDestination>()).Map(new GeneratedSource { Name = Given }, existing);

        result.Should().NotBeSameAs(existing, "an init-only destination cannot be filled in place");
        result.Name.Should().Be(Given);
    }

    private static void Register<TDestination>(
        bool factoryFirst, Action<GeneratedSource, TDestination> action, Func<GeneratedSource, TDestination> factory)
        where TDestination : class, new()
    {
        if (factoryFirst)
            GeneratedMapRegistry.RegisterFactory(factory);

        GeneratedMapRegistry.Register(action);

        if (!factoryFirst)
            GeneratedMapRegistry.RegisterFactory(factory);
    }

    public sealed class GeneratedSource { public string Name { get; set; } = ""; }

    public sealed class RuntimeSource { public string Name { get; set; } = ""; }

    public sealed class RuntimeDestination { public string Name { get; set; } = ""; }

    public sealed class SettableDestination { public string Name { get; set; } = ""; }

    public sealed class InitOnlyDestination { public string Name { get; init; } = ""; }
}
