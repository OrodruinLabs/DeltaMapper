using DeltaMapper.Planning;

namespace DeltaMapper.Configuration.Strict;

/// <summary>The loop the member rules share: one line per member a rule describes.</summary>
internal static class StrictMembers
{
    /// <summary>Adds each non-null description of a member of any plan to <paramref name="errors"/>.</summary>
    internal static void Report(StrictInput input, List<string> errors, Func<TypeMapPlan, MemberPlan, string?> describe)
        => ReportOver(input, errors, describe, plan => plan.Members);

    /// <summary>As <see cref="Report"/>, and for the value of each part of an unflattened member too.</summary>
    internal static void ReportValues(StrictInput input, List<string> errors, Func<TypeMapPlan, MemberPlan, string?> describe)
        => ReportOver(input, errors, describe, plan => plan.Members.SelectMany(WithPartValues));

    private static IEnumerable<MemberPlan> WithPartValues(MemberPlan member)
        => member.UnflattenParts.Select(part => part.Value).Prepend(member);

    private static void ReportOver(
        StrictInput input, List<string> errors, Func<TypeMapPlan, MemberPlan, string?> describe,
        Func<TypeMapPlan, IEnumerable<MemberPlan>> valuesOf)
    {
        foreach (var plan in input.Plans)
        {
            errors.AddRange(valuesOf(plan).Select(value => describe(plan, value)).OfType<string>());
        }
    }
}
