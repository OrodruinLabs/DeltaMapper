using DeltaMapper.Planning;
using DeltaMapper.Runtime;

namespace DeltaMapper.UnitTests.Planning;

/// <summary>Resolves the plan of every map a test declares, as the configuration builder does.</summary>
internal static class PlansFor
{
    internal static Dictionary<(Type, Type), TypeMapPlan> Maps(Action<MapsProfile> maps)
    {
        var typeMaps = new MapsProfile(maps).TypeMaps;
        var pairs = typeMaps.Select(map => (map.SourceType, map.DestinationType)).ToList();
        return typeMaps
            .Select(map => MemberPlanResolver.Resolve(map, new Dictionary<(Type, Type), TypeConverterEntry>(), pairs, [], skipsNullByDefault: false, convertsSimpleTypes: false))
            .ToDictionary(plan => (plan.SourceType, plan.DestinationType));
    }
}
