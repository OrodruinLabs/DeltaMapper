using System.Diagnostics.CodeAnalysis;
using DeltaMapper.Planning;

namespace DeltaMapper.Runtime;

/// <summary>The child maps a compiled map may call directly, skipping the lookup in <c>Execute</c>.</summary>
/// <remarks>Only maps off a cycle, and none with middleware, which must see every nested map.</remarks>
internal sealed class InlinableChildren
{
    internal static readonly InlinableChildren None = new(new Dictionary<(Type, Type), CompiledMap>(), []);

    private readonly IReadOnlyDictionary<(Type, Type), CompiledMap> _maps;
    private readonly HashSet<(Type, Type)> _onCycle;

    private InlinableChildren(IReadOnlyDictionary<(Type, Type), CompiledMap> maps, HashSet<(Type, Type)> onCycle)
    {
        _maps = maps;
        _onCycle = onCycle;
    }

    /// <summary>The children in <paramref name="maps"/> that sit on no cycle of <paramref name="plans"/>.</summary>
    internal static InlinableChildren For(
        IReadOnlyDictionary<(Type, Type), CompiledMap> maps,
        IReadOnlyDictionary<(Type, Type), TypeMapPlan> plans)
        => new(maps, TypeMapGraph.PairsOnCycles(plans));

    internal bool TryGet(Type sourceType, Type destinationType, [NotNullWhen(true)] out CompiledMap? map)
    {
        var pair = (sourceType, destinationType);
        if (!_onCycle.Contains(pair) && _maps.TryGetValue(pair, out var child))
        {
            map = child;
            return true;
        }
        map = null;
        return false;
    }
}
