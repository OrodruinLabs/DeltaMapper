using System.Diagnostics.CodeAnalysis;
using DeltaMapper.Planning;
using DeltaMapper.Runtime;
using static DeltaMapper.Planning.TypeInspection;

namespace DeltaMapper.Configuration.Strict;

/// <summary>Rules about the values a map carries: which member types it joins and what it does with them.</summary>
[RequiresUnreferencedCode(RuntimeMapMessages.Reflects)]
[RequiresDynamicCode(RuntimeMapMessages.Reflects)]
internal static class ValueRules
{
    /// <summary>A nullable value read by name into a non-nullable value member: a null is lost.</summary>
    /// <remarks>A NullSubstitute or a skipped property loses no null, so neither is reported.</remarks>
    internal static void NullableToNonNullable(StrictInput input, List<string> errors)
        => StrictMembers.ReportValues(input, errors, (plan, member) =>
            member.IsFedByNameMatch
            && !member.SkipsNullIntoProperty
            && member.Conversion is not (ConversionKind.Incompatible or ConversionKind.TypeConverter)
            && member.SourceValueType is { } source && Nullable.GetUnderlyingType(source) != null
            && IsNonNullableValueType(member.Type)
                ? $"{StrictMessage.Member(plan, member.Name)} reads '{TypeDisplay.Name(source)}' into " +
                  $"'{TypeDisplay.Name(member.Type)}', so {NullOutcome(member)}. State the intent with MapFrom or NullSubstitute."
                : null);

    /// <summary>What Map does with a null: an enum conversion throws, any other gives the member's default.</summary>
    /// <remarks>A null flattened leaf assigns nothing, so it never throws.</remarks>
    private static string NullOutcome(MemberPlan member)
        => member.Source is not { IsFlattened: true }
           && (member.Conversion is ConversionKind.SameEnumNullability or ConversionKind.EnumByName
               || (member.Conversion == ConversionKind.Simple && member.Type.IsEnum))
            ? "Map throws for a null source value"
            : $"Map gives default('{TypeDisplay.Name(member.Type)}') for a null source value";

    /// <summary>A member fed by name, or read under NullSubstitute, with no conversion from its source.</summary>
    internal static void IncompatibleMemberTypes(StrictInput input, List<string> errors)
    {
        StrictMembers.Report(input, errors, (plan, member) =>
            member.ReadsSourceByNameWithoutConversion && member.SourceValueType is { } source
                ? $"{StrictMessage.Member(plan, member.Name)} matches a source member of type '{TypeDisplay.Name(source)}', " +
                  $"but no conversion from '{TypeDisplay.Name(source)}' to '{TypeDisplay.Name(member.Type)}' exists. " +
                  "Convert it with MapFrom, register a type converter, or ignore the member."
                : null);
        errors.AddRange(input.Plans.SelectMany(UnfilledPartDescriptions));
    }

    /// <summary>Each part a source name matches that no conversion fills.</summary>
    private static IEnumerable<string> UnfilledPartDescriptions(TypeMapPlan plan)
        => plan.Members.SelectMany(member =>
            member.UnfilledParts.Select(part => UnfilledPartDescription(plan, member, part)));

    private static string UnfilledPartDescription(TypeMapPlan plan, MemberPlan member, UnflattenPart part)
        => $"{StrictMessage.Member(plan, part.Value.Name)} matches source member '{part.Source.Name}' of type " +
           $"'{TypeDisplay.Name(part.Source.PropertyType)}', which does not fill a '{TypeDisplay.Name(part.Value.Type)}' part, " +
           $"so Map and ProjectTo leave it unset. Set '{member.Name}' with MapFrom.";

    /// <summary>An ignored constructor parameter with no declared default: it receives <c>default</c>.</summary>
    internal static void IgnoredConstructorParameter(StrictInput input, List<string> errors)
        => StrictMembers.Report(input, errors, (plan, member) =>
            member is { IsConstructorParameter: true, Kind: MemberMapKind.Ignored, HasDefaultValue: false }
                ? $"{StrictMessage.Member(plan, member.Name)} is an ignored constructor parameter with no default value, " +
                  $"so it receives default('{TypeDisplay.Name(member.Type)}'). Give the parameter a default value, or map it."
                : null);

    /// <summary>An enum member converted by name from an enum with values the destination has no name for.</summary>
    internal static void EnumMembersMissing(StrictInput input, List<string> errors)
        => StrictMembers.ReportValues(input, errors, (plan, member) =>
        {
            if (member.Conversion != ConversionKind.EnumByName || member.SourceValueType is not { } source)
                return null;

            var unmatched = UnmatchedEnumNames(UnderlyingOrSame(source), UnderlyingOrSame(member.Type));
            return unmatched.Count == 0
                ? null
                : $"{StrictMessage.Member(plan, member.Name)} converts '{TypeDisplay.Name(source)}' to " +
                  $"'{TypeDisplay.Name(member.Type)}' by name, and Map throws for {string.Join(", ", unmatched.Select(n => $"'{n}'"))}, " +
                  "which the destination enum has no name for. Add the names to the destination, or map the member with MapFrom.";
        });

    /// <summary>A NullSubstitute value of a type the member cannot hold: Map throws for a null source.</summary>
    internal static void NullSubstituteType(StrictInput input, List<string> errors)
        => StrictMembers.Report(input, errors, (plan, member) =>
            member is { Kind: MemberMapKind.NullSubstitute, Configuration.NullSubstituteValue: { } configured }
            && MemberValueResolvers.SubstituteAsMember(member, configured) is { } held
            && !BoxedCasts.Accepts(held, member.Type)
                ? $"{StrictMessage.Member(plan, member.Name)} has a NullSubstitute of type '{TypeDisplay.Name(configured.GetType())}' " +
                  $"that a '{TypeDisplay.Name(member.Type)}' member cannot hold, so Map throws when the source is null. " +
                  $"Use a value of type '{TypeDisplay.Name(UnderlyingOrSame(member.Type))}'."
                : null);

    /// <summary>The names of the source enum's values that Map's own by-name conversion throws for.</summary>
    /// <remarks>Each value counts once, under the name Map resolves it by, so aliases are not listed twice.</remarks>
    private static List<string> UnmatchedEnumNames(Type sourceEnum, Type destinationEnum)
    {
        var destinationNames = EnumConversion.GetOrCreateEnumNameMap(destinationEnum);
        List<string> unmatched = [];
        foreach (var value in Enum.GetValues(sourceEnum).Cast<object>().Distinct())
        {
            if (!EnumConversion.TryResolveEnumValue(value, destinationNames, destinationEnum, out _, out var name))
                unmatched.Add(name);
        }

        return unmatched;
    }
}
