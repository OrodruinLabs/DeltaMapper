namespace DeltaMapper.Runtime;

/// <summary>What generated code registered for one source and destination pair, read with one lookup.</summary>
/// <remarks>The action and the factory arrive in either order, each replacing only its own half.</remarks>
internal sealed record GeneratedPair
{
    /// <summary>The map that fills a destination, if one is registered.</summary>
    internal GeneratedAction? Action { get; init; }

    /// <summary>The factory that creates and fills a destination, if one is registered.</summary>
    internal GeneratedFactory? Factory { get; init; }
}

/// <summary>A registered map with the typed delegate, a boxed form and a way to create its destination.</summary>
internal sealed record GeneratedAction(Delegate Typed, Action<object, object> Map, Func<object> CreateDestination);

/// <summary>A registered factory with the typed delegate, a boxed form and the init-only answer.</summary>
/// <remarks>The answer is a function so the reflection behind it runs on first use, not at registration.</remarks>
internal sealed record GeneratedFactory(Delegate Typed, Func<object, object> Boxed, Func<bool> FillsOnlyByInitializer);
