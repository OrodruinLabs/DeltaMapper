namespace DeltaMapper.UnitTests;

/// <summary>Shared helper for the Patch tests: patches a destination from a source of the same type.</summary>
internal static class PatchTestKit
{
    /// <summary>Patches a destination from a source with an identity map of <typeparamref name="T"/>.</summary>
    /// <typeparam name="T">The type of both objects.</typeparam>
    /// <param name="source">The object whose values are applied.</param>
    /// <param name="destination">The object that is patched.</param>
    /// <returns>The changes the patch made to the destination.</returns>
    internal static MappingDiff<T> Patch<T>(T source, T destination)
        where T : class
        => MapperConfiguration.Create(cfg => cfg.AddProfile<SelfProfile<T>>())
            .CreateMapper()
            .Patch(source, destination);

    /// <summary>A profile with one map from <typeparamref name="T"/> to itself.</summary>
    /// <typeparam name="T">The mapped type.</typeparam>
    internal sealed class SelfProfile<T> : Profile
    {
        public SelfProfile() => CreateMap<T, T>();
    }
}
