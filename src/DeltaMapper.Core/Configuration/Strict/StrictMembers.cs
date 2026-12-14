using DeltaMapper.Planning;

namespace DeltaMapper.Configuration.Strict;

/// <summary>The loop the member rules share: one line per member a rule describes.</summary>
internal static class StrictMembers
{
    /// <summary>Adds each non-null description of a member of any plan to <paramref name="errors"/>.</summary>
    internal static void Report(StrictInput input, List<string> errors, Func<TypeMapPlan, MemberPlan, string?> describe)
    {
        foreach (var plan in input.Plans)
        {
            errors.AddRange(plan.Members.Select(member => describe(plan, member)).OfType<string>());
        }
    }
}
