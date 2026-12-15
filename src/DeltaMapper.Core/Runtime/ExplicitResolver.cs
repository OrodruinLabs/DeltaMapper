namespace DeltaMapper.Runtime;

/// <summary>How a ForMember member computes its value: a lambda, or a resolver the call's provider builds.</summary>
/// <param name="Build">Makes the value resolver once the configuration's resolver slots are known.</param>
/// <param name="ServiceType">The resolver type the provider builds; null for a lambda.</param>
internal sealed record ExplicitResolver(Func<ResolverSlots, ValueResolver> Build, Type? ServiceType = null)
{
    /// <summary>A lambda that reads the source alone.</summary>
    internal static ExplicitResolver OfLambda(ValueResolver lambda) => new(_ => lambda);
}
