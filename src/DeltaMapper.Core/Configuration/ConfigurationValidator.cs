using DeltaMapper.Planning;

namespace DeltaMapper.Configuration;

/// <summary>
/// Checks resolved member plans against each map's <see cref="MemberList"/> mode. Reads the same plans
/// Map and ProjectTo use, so validation and execution cannot disagree. Builds no projections.
/// </summary>
internal static class ConfigurationValidator
{
    /// <summary>Returns one line per error, in registration order; empty when every map is valid.</summary>
    internal static IReadOnlyList<string> Validate(IEnumerable<TypeMapPlan> plans)
    {
        var errors = new List<string>();
        foreach (var plan in plans)
        {
            var mode = plan.Configuration.MemberValidation;
            if (mode == MemberList.None)
                continue;

            if (mode != MemberList.Source)
                AddDestinationErrors(plan, errors);
            if (mode is MemberList.Source or MemberList.Both)
                AddSourceErrors(plan, errors);
        }

        return errors;
    }

    /// <summary>
    /// Errors that stop the configuration from building, for maps that use IncludeMembers, in every
    /// <see cref="MemberList"/> mode: a member more than one source could fill, and a member configured by
    /// more than one ForMember call. Either would let a value be chosen silently (an included body's over the
    /// envelope's, or a dropped MapFrom), and neither shows in <c>GetTypeMaps()</c>, so they fail closed at
    /// build instead of waiting for <c>AssertConfigurationIsValid()</c>.
    /// </summary>
    internal static IReadOnlyList<string> BuildErrors(IEnumerable<TypeMapPlan> plans)
    {
        var errors = new List<string>();
        foreach (var plan in plans.Where(p => p.IncludedMembers.Count > 0))
        {
            AddDuplicateConfigurationErrors(plan, errors);
            AddCollisionErrors(plan, errors);
        }

        return errors;
    }

    private static void AddDuplicateConfigurationErrors(TypeMapPlan plan, List<string> errors)
    {
        var repeated = plan.Configuration.MemberConfigurations
            .GroupBy(mc => mc.DestinationMemberName, StringComparer.OrdinalIgnoreCase)
            .Where(g => g.Count() > 1);

        foreach (var group in repeated)
            errors.Add($"Member '{group.Key}' on destination type '{plan.DestinationType.Name}' " +
                       $"(source: '{plan.SourceType.Name}') is configured by {group.Count()} ForMember calls. " +
                       $"Combine them into one ForMember call, for example o => {{ o.Condition(...); o.MapFrom(...); }}.");
    }

    // ── Destination side ────────────────────────────────────────────────────

    private static void AddDestinationErrors(TypeMapPlan plan, List<string> errors)
    {
        var dst = plan.DestinationType.Name;
        var src = plan.SourceType.Name;

        foreach (var property in plan.Properties.Where(p => !p.IsMapped))
            errors.Add($"Unmapped property '{property.Name}' on destination type '{dst}' (source: '{src}').");

        foreach (var parameter in plan.ConstructorParameters.Where(p => !p.IsMapped))
            errors.Add($"Unmapped constructor parameter '{parameter.Name}' on destination type '{dst}' (source: '{src}').");
    }

    // ── Source side ─────────────────────────────────────────────────────────

    private static void AddSourceErrors(TypeMapPlan plan, List<string> errors)
    {
        var consumed = ConsumedPaths(plan);
        foreach (var required in RequiredPaths(plan))
        {
            if (!IsConsumed(required, consumed))
                errors.Add($"Unconsumed source property '{required}' on source type '{plan.SourceType.Name}' " +
                           $"(destination: '{plan.DestinationType.Name}').");
        }
    }

    /// <summary>
    /// The source's public readable properties, with each included member replaced by its own
    /// properties: <c>Body</c> becomes <c>Body.First</c>, <c>Body.Last</c>, ...
    /// </summary>
    private static IEnumerable<string> RequiredPaths(TypeMapPlan plan)
    {
        var included = plan.IncludedMembers.Select(m => m.Name).ToHashSet(StringComparer.Ordinal);
        foreach (var property in TypeInspection.PropertiesWithPublicGetter(plan.SourceType))
        {
            if (!included.Contains(property.Name))
            {
                yield return property.Name;
                continue;
            }

            foreach (var inner in TypeInspection.PropertiesWithPublicGetter(property.PropertyType))
                yield return $"{property.Name}.{inner.Name}";
        }
    }

    private static List<string> ConsumedPaths(TypeMapPlan plan)
    {
        return plan.Members.Where(m => m.IsMapped).SelectMany(m => m.GetSourcePaths()).ToList();
    }

    /// <summary>
    /// A required path is consumed by a path that equals it, reads below it (<c>Customer.Name</c>
    /// consumes <c>Customer</c>), or reads all of it (<c>Body</c> consumes <c>Body.First</c>).
    /// </summary>
    private static bool IsConsumed(string required, List<string> consumed)
        => consumed.Any(c => c.Equals(required, StringComparison.OrdinalIgnoreCase)
                             || c.StartsWith(required + ".", StringComparison.OrdinalIgnoreCase)
                             || required.StartsWith(c + ".", StringComparison.OrdinalIgnoreCase));

    // ── Collisions ──────────────────────────────────────────────────────────

    /// <summary>
    /// A member matched by name from more than one place, at least one of them an included member:
    /// precedence picks one, but the map is ambiguous to a reader, so it must be stated with ForMember.
    /// A NullSubstitute member binds the same way, but its call cannot name a source, so it is stated with
    /// MapFrom and the substitute written as <c>??</c>.
    /// </summary>
    private static void AddCollisionErrors(TypeMapPlan plan, List<string> errors)
    {
        foreach (var member in plan.Members)
        {
            if (member.Kind is not (MemberMapKind.SourceMember or MemberMapKind.Flattened
                or MemberMapKind.IncludedMember or MemberMapKind.NullSubstitute))
                continue;
            if (member.Candidates.Count < 2 || !member.Candidates.Any(c => c.IncludedMember != null))
                continue;

            errors.Add($"Ambiguous source for member '{member.Name}' on destination type '{plan.DestinationType.Name}' " +
                       $"(source: '{plan.SourceType.Name}'): {string.Join(", ", member.Candidates)}. " +
                       StatingAdvice(member));
        }
    }

    private static string StatingAdvice(MemberPlan member)
    {
        if (member.Kind != MemberMapKind.NullSubstitute)
            return $"Add ForMember for '{member.Name}' to state which one is meant.";

        var included = member.Candidates.First(c => c.IncludedMember != null);
        return $"A NullSubstitute cannot name a source: state which one is meant with " +
               $"MapFrom(s => s.{included} ?? value) in ForMember for '{member.Name}'.";
    }

    /// <summary>The exception text for a list of errors: a count line, then one line per error.</summary>
    internal static string FormatErrors(IReadOnlyList<string> errors)
        => $"Configuration validation failed with {errors.Count} {(errors.Count == 1 ? "error" : "errors")}:\n" +
           string.Join("\n", errors);
}
