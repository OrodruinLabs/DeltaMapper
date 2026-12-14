using System.Diagnostics.CodeAnalysis;

namespace DeltaMapper.Runtime;

/// <summary>The child maps a compiled map may call directly, skipping the lookup in <c>Execute</c>.</summary>
/// <remarks>None with middleware, which must see every nested map.</remarks>
internal sealed class InlinableChildren
{
    internal static readonly InlinableChildren None = new(new Dictionary<(Type, Type), CompiledMap>());

    private readonly IReadOnlyDictionary<(Type, Type), CompiledMap> _maps;

    private InlinableChildren(IReadOnlyDictionary<(Type, Type), CompiledMap> maps) => _maps = maps;

    /// <summary>The children in <paramref name="maps"/>, each called directly.</summary>
    internal static InlinableChildren For(IReadOnlyDictionary<(Type, Type), CompiledMap> maps) => new(maps);

    internal bool TryGet(Type sourceType, Type destinationType, [NotNullWhen(true)] out CompiledMap? map)
        => _maps.TryGetValue((sourceType, destinationType), out map);
}
