using Xunit;

namespace DeltaMapper.UnitTests;

/// <summary>Names the xUnit collections that serialise test classes sharing process-wide state.</summary>
internal static class TestCollections
{
    internal const string SharedStatics = "SharedStatics";
}

/// <summary>Serialises the classes that share the GeneratedMapRegistry and the static CountingMiddleware.</summary>
[CollectionDefinition(TestCollections.SharedStatics)]
public sealed class SharedStaticsCollection;
