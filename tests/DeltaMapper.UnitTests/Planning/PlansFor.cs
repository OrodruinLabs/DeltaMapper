using DeltaMapper.Planning;

namespace DeltaMapper.UnitTests.Planning;

/// <summary>Resolves the plan of every map a test declares, as the configuration builder does.</summary>
internal static class PlansFor
{
    internal static Dictionary<(Type, Type), TypeMapPlan> Maps(Action<MapsProfile> maps)
        => new MapsProfile(maps).TypeMaps
            .Select(map => MemberPlanResolver.Resolve(map, new Dictionary<(Type, Type), Func<object?, object?>>()))
            .ToDictionary(plan => (plan.SourceType, plan.DestinationType));
}
