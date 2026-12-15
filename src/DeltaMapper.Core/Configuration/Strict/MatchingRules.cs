using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;
using DeltaMapper.Planning;
using DeltaMapper.Runtime;
using static DeltaMapper.Planning.TypeInspection;

namespace DeltaMapper.Configuration.Strict;

/// <summary>Rules about how a map finds and reads its members, and where ProjectTo departs from Map.</summary>
[RequiresUnreferencedCode(RuntimeMapMessages.Reflects)]
[RequiresDynamicCode(RuntimeMapMessages.Reflects)]
internal static class MatchingRules
{
    /// <summary>A member Map converts another way or not at all, which ProjectTo casts, nests or refuses.</summary>
    /// <remarks>A name match with no conversion is left to IncompatibleMemberTypes when that rule is on.</remarks>
    internal static void ProjectionDiffersFromMap(StrictInput input, List<string> errors)
    {
        var namedByIncompatibleMemberTypes = input.Enabled.HasFlag(ValidationRules.IncompatibleMemberTypes);
        StrictMembers.ReportValues(input, errors, (plan, member) =>
            member switch
            {
                { Conversion: ConversionKind.TypeConverter, SourceValueType: { } source }
                    => $"{StrictMessage.Member(plan, member.Name)} is converted by a type converter ('{TypeDisplay.Name(source)}' to " +
                       $"'{TypeDisplay.Name(member.Type)}') in Map, which ProjectTo cannot run: it maps the member without the " +
                       "converter, or refuses the query. Use MapFrom with an expression, or map in memory.",
                { Conversion: ConversionKind.Simple, SourceValueType: { } source } when member.ProjectionConversion != ConversionKind.Simple
                    => $"{StrictMessage.Member(plan, member.Name)} converts '{TypeDisplay.Name(source)}' to " +
                       $"'{TypeDisplay.Name(member.Type)}' with ConvertSimpleTypes in Map, which ProjectTo does not do: it casts the " +
                       "member without a check, or refuses the query. Convert it with MapFrom and an expression, so both agree.",
                { Element: { } item } when (member.Conversion == ConversionKind.Dictionary
                                            || item.ProjectionConversion != ConversionKind.Simple)
                                           && member.ItemsConvert(input.Configuration)
                    => $"{StrictMessage.Member(plan, member.Name)} converts its items from '{TypeDisplay.Name(item.SourceValueType!)}' to " +
                       $"'{TypeDisplay.Name(item.Type)}' in Map, which ProjectTo refuses. Use MapFrom with an expression, or map in memory.",
                { ProjectionConversion: ConversionKind.EnumByName, SourceValueType: { } source } when ProjectsOtherFlags(source, member.Type)
                    => $"{StrictMessage.Member(plan, member.Name)} converts '{TypeDisplay.Name(source)}' to '{TypeDisplay.Name(member.Type)}' " +
                       "by name in Map and by number in ProjectTo, as one is a [Flags] enum, and the two enums do not give each name the same number. " +
                       "Give both enums the same names and numbers, or map in memory.",
                { IsNameMatchWithoutConversion: true, SourceValueType: { } source } when !namedByIncompatibleMemberTypes
                    => $"{StrictMessage.Member(plan, member.Name)} reads '{TypeDisplay.Name(source)}' into '{TypeDisplay.Name(member.Type)}' " +
                       "by name. Map has no conversion for the pair, so it leaves the member or throws, while ProjectTo casts it, " +
                       "nests it as a struct, or refuses the query. Convert it with MapFrom, so both agree.",
                { Kind: MemberMapKind.Explicit, Conversion: ConversionKind.Direct, SourceValueType: { } source } when !MapCanTake(source, member.Type)
                    => $"{StrictMessage.Member(plan, member.Name)} is set by a MapFrom of type '{TypeDisplay.Name(source)}', which a " +
                       $"'{TypeDisplay.Name(member.Type)}' member cannot take from Map's boxed value, so Map throws, while ProjectTo " +
                       "casts it or refuses the query. Convert the value inside the MapFrom expression.",
                _ => null
            });
    }

    /// <summary>True when a query casts the number of a [Flags] pair and Map's name gives another one.</summary>
    private static bool ProjectsOtherFlags(Type source, Type destination)
    {
        var (from, to) = (UnderlyingOrSame(source), UnderlyingOrSame(destination));
        return EnumConversion.EitherIsFlags(from, to) && !EnumConversion.KeepsNumbers(from, to);
    }

    /// <summary>A member matched by name through a getter or a setter that is not public.</summary>
    internal static void NonPublicAccessors(StrictInput input, List<string> errors)
        => StrictMembers.Report(input, errors, (plan, member) =>
        {
            var accessors = NonPublicAccessorDescriptions(member.AccessedByName(plan.SourceType));
            return accessors.Count == 0
                ? null
                : $"{StrictMessage.Member(plan, member.Name)} is matched by name through {string.Join(" and ", accessors)}, " +
                  "which is not public. Map reads and writes it. Name the source with MapFrom, or make the accessor public.";
        });

    /// <summary>A name that more than one member answers once case is ignored: a source's or a destination's.</summary>
    internal static void CaseCollidingMembers(StrictInput input, List<string> errors)
    {
        StrictMembers.Report(input, errors, (plan, member) =>
            CollidingSourceNames(plan, member) is { } sources
                ? $"{StrictMessage.Member(plan, member.Name)} matches {Quoted(sources)}, " +
                  "which differ only by case. Map reads the first one the runtime lists. Rename one, or name the source with MapFrom."
                : null);
        errors.AddRange(input.Plans.SelectMany(DestinationCollisionDescriptions));
    }

    private static IEnumerable<string> DestinationCollisionDescriptions(TypeMapPlan plan)
        => plan.Members
            .GroupBy(member => member.Name, StringComparer.OrdinalIgnoreCase)
            .Select(group => CaseVariants(group.Select(member => member.Name)))
            .OfType<List<string>>()
            .Select(names => $"{StrictMessage.Map(plan)} has destination members {Quoted(names)}, " +
                             "which differ only by case, so a source match or a ForMember call applies to all of them. Rename one.");

    /// <summary>A callback on a struct destination gets a copy, so a write to the destination is lost.</summary>
    internal static void StructDestinationCallbacks(StrictInput input, List<string> errors)
        => errors.AddRange(input.Plans.Select(StructCallbackDescription).OfType<string>());

    private static string? StructCallbackDescription(TypeMapPlan plan)
        => plan.DestinationType.IsValueType && plan.CallbackNames is { Count: > 0 } callbacks
            ? $"{StrictMessage.Map(plan)} sets {string.Join(" and ", callbacks)} on a struct destination. " +
              "The callback receives a copy, so a write to the destination is lost. Set the member with ForMember, or use a class."
            : null;

    /// <summary>The distinct ordinal spellings, or null when there is only one.</summary>
    private static List<string>? CaseVariants(IEnumerable<string> sameNameIgnoringCase)
    {
        var spellings = sameNameIgnoringCase.Distinct(StringComparer.Ordinal).ToList();
        return spellings.Count > 1 ? spellings : null;
    }

    /// <summary>The colliding spellings of the first source property a name match reads that has any.</summary>
    /// <remarks>A property IncludeMembers names is not a match, so it cannot collide.</remarks>
    private static List<string>? CollidingSourceNames(TypeMapPlan plan, MemberPlan member)
        => member.AccessedByName(plan.SourceType).Reads
            .Where(read => !read.NamedByIncludeMembers)
            .Select(read => CaseVariants(FindProperties(CachedMatchableProperties(read.Owner), read.Property.Name).Select(match => match.Name)))
            .FirstOrDefault(variants => variants != null);

    private static string Quoted(IEnumerable<string> names) => string.Join(" and ", names.Select(name => $"'{name}'"));

    private static List<string> NonPublicAccessorDescriptions(NameMatchedAccess access)
    {
        List<string> accessors = [];
        accessors.AddRange(access.Reads.Where(read => !HasPublicGetter(read.Property))
            .Select(read => $"the getter of source property '{read.Property.Name}'"));
        accessors.AddRange(access.Writes.Where(HasNonPublicSetter)
            .Select(property => $"the setter of destination property '{property.Name}'"));
        return accessors;
    }

    /// <summary>True when Map's own cast accepts a boxed <paramref name="valueType"/> into the member.</summary>
    /// <remarks>Only a value type can fail it: a reference is cast to the member's type on its runtime type.</remarks>
    private static bool MapCanTake(Type valueType, Type memberType)
        => !valueType.IsValueType || BoxedCasts.Accepts(RuntimeHelpers.GetUninitializedObject(UnderlyingOrSame(valueType)), memberType);
}
