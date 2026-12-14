using DeltaMapper.Planning;

namespace DeltaMapper.Configuration.Strict;

/// <summary>The wording the strict rules share.</summary>
internal static class StrictMessage
{
    /// <summary>Where a member is: <c>Member 'Id' on destination type 'OrderDto' (source: 'Order')</c>.</summary>
    internal static string Member(TypeMapPlan plan, string memberName)
        => $"Member '{memberName}' on destination type '{TypeDisplay.Name(plan.DestinationType)}' " +
           $"(source: '{TypeDisplay.Name(plan.SourceType)}')";

    /// <summary>Where a map is: <c>Map from 'Order' to 'OrderDto'</c>.</summary>
    internal static string Map(TypeMapPlan plan)
        => $"Map from '{TypeDisplay.Name(plan.SourceType)}' to '{TypeDisplay.Name(plan.DestinationType)}'";
}
