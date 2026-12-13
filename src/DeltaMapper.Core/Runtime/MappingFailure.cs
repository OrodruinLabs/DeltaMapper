namespace DeltaMapper.Runtime;

/// <summary>Builds the exceptions the runtime raises when a value cannot be mapped.</summary>
internal static class MappingFailure
{
    /// <summary>The one place a mapping failure is worded; it names the member and types, never the value.</summary>
    internal static DeltaMapperException ValueNotMappable(string member, string detail)
        => new($"Cannot map a value of member '{member}'. {detail}");
}
