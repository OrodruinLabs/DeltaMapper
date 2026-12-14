using DeltaMapper.Planning;
using DeltaMapper.Runtime;
using static DeltaMapper.Planning.TypeInspection;

namespace DeltaMapper.Configuration.Strict;

/// <summary>Rules about the values a map carries: which member types it joins and what it does with them.</summary>
internal static class ValueRules
{
    /// <summary>A nullable value read by name into a non-nullable value member: a null is lost.</summary>
    internal static void NullableToNonNullable(StrictInput input, MapperConfiguration _, List<string> errors)
        => ReportMembers(input, errors, (plan, member) =>
            member.IsFedByNameMatch
            && member.Conversion is not (ConversionKind.Incompatible or ConversionKind.TypeConverter)
            && member.SourceValueType is { } source && Nullable.GetUnderlyingType(source) != null
            && IsNonNullableValueType(member.Type)
                ? $"{StrictMessage.Member(plan, member.Name)} reads '{TypeDisplay.Name(source)}' into " +
                  $"'{TypeDisplay.Name(member.Type)}', so a null source value gives default(T) or throws, depending on the conversion. " +
                  "State the intent with MapFrom or NullSubstitute."
                : null);

    /// <summary>A member a source feeds by name, where no conversion joins the two types.</summary>
    internal static void IncompatibleMemberTypes(StrictInput input, MapperConfiguration _, List<string> errors)
        => ReportMembers(input, errors, (plan, member) =>
            member.IsFedByNameMatch && member.Conversion == ConversionKind.Incompatible && member.SourceValueType is { } source
                ? $"{StrictMessage.Member(plan, member.Name)} matches a source member of type '{TypeDisplay.Name(source)}', " +
                  $"but no conversion from '{TypeDisplay.Name(source)}' to '{TypeDisplay.Name(member.Type)}' exists. " +
                  "Convert it with MapFrom, register a type converter, or ignore the member."
                : null);

    /// <summary>An ignored constructor parameter with no declared default: it receives <c>default</c>.</summary>
    internal static void IgnoredConstructorParameter(StrictInput input, MapperConfiguration _, List<string> errors)
        => ReportMembers(input, errors, (plan, member) =>
            member is { IsConstructorParameter: true, Kind: MemberMapKind.Ignored, HasDefaultValue: false }
                ? $"{StrictMessage.Member(plan, member.Name)} is an ignored constructor parameter with no default value, " +
                  $"so it receives default('{TypeDisplay.Name(member.Type)}'). Give the parameter a default value, or map it."
                : null);

    /// <summary>An enum member converted by name from an enum with values the destination has no name for.</summary>
    internal static void EnumMembersMissing(StrictInput input, MapperConfiguration _, List<string> errors)
        => ReportMembers(input, errors, (plan, member) =>
        {
            if (member.Conversion != ConversionKind.EnumByName || member.SourceValueType is not { } source)
                return null;

            var unmatched = UnmatchedEnumNames(UnderlyingOrSame(source), UnderlyingOrSame(member.Type), member.Name);
            return unmatched.Count == 0
                ? null
                : $"{StrictMessage.Member(plan, member.Name)} converts '{TypeDisplay.Name(source)}' to " +
                  $"'{TypeDisplay.Name(member.Type)}' by name, and Map throws for {string.Join(", ", unmatched.Select(n => $"'{n}'"))}, " +
                  "which the destination enum has no name for. Add the names to the destination, or map the member with MapFrom.";
        });

    /// <summary>A NullSubstitute value of a type the member cannot hold: Map throws for a null source.</summary>
    internal static void NullSubstituteType(StrictInput input, MapperConfiguration _, List<string> errors)
        => ReportMembers(input, errors, (plan, member) =>
            member is { Kind: MemberMapKind.NullSubstitute, Configuration.NullSubstituteValue: { } configured }
            && MemberValueResolvers.SubstituteAsMember(member, configured) is { } held
            && !BoxedCasts.Accepts(held, member.Type)
                ? $"{StrictMessage.Member(plan, member.Name)} has a NullSubstitute of type '{TypeDisplay.Name(configured.GetType())}' " +
                  $"that a '{TypeDisplay.Name(member.Type)}' member cannot hold, so Map throws when the source is null. " +
                  $"Use a value of type '{TypeDisplay.Name(UnderlyingOrSame(member.Type))}'."
                : null);

    /// <summary>The source enum's values, by name, that Map's own by-name conversion throws for.</summary>
    private static List<string> UnmatchedEnumNames(Type sourceEnum, Type destinationEnum, string memberName)
    {
        var destinationNames = EnumConversion.GetOrCreateEnumNameMap(destinationEnum);
        List<string> unmatched = [];
        foreach (var name in Enum.GetNames(sourceEnum))
        {
            try
            {
                var value = Enum.Parse(sourceEnum, name);
                EnumConversion.ResolveEnumValue(value, destinationNames, destinationEnum, dstIsNullable: false, memberName);
            }
            catch (DeltaMapperException)
            {
                unmatched.Add(name);
            }
        }

        return unmatched;
    }

    private static void ReportMembers(StrictInput input, List<string> errors, Func<TypeMapPlan, MemberPlan, string?> describe)
    {
        foreach (var plan in input.Plans)
        {
            errors.AddRange(plan.Members.Select(member => describe(plan, member)).OfType<string>());
        }
    }
}
