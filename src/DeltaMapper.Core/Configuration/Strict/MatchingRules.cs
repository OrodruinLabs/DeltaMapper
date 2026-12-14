using System.Runtime.CompilerServices;
using DeltaMapper.Planning;
using DeltaMapper.Runtime;
using static DeltaMapper.Planning.TypeInspection;

namespace DeltaMapper.Configuration.Strict;

/// <summary>Rules about how a map finds and reads its members, and where ProjectTo departs from Map.</summary>
internal static class MatchingRules
{
    /// <summary>A member Map converts another way or not at all, which ProjectTo casts, nests or refuses.</summary>
    internal static void ProjectionDiffersFromMap(StrictInput input, MapperConfiguration _, List<string> errors)
        => StrictMembers.Report(input, errors, (plan, member) =>
            member switch
            {
                { Conversion: ConversionKind.TypeConverter, SourceValueType: { } source }
                    => $"{StrictMessage.Member(plan, member.Name)} is converted by a type converter ('{TypeDisplay.Name(source)}' to " +
                       $"'{TypeDisplay.Name(member.Type)}') in Map, which ProjectTo cannot run: it maps the member without the " +
                       "converter, or refuses the query. Use MapFrom with an expression, or map in memory.",
                { IsNameMatchWithoutConversion: true, SourceValueType: { } source }
                    => $"{StrictMessage.Member(plan, member.Name)} reads '{TypeDisplay.Name(source)}' into '{TypeDisplay.Name(member.Type)}' " +
                       "by name. Map has no conversion for the pair, so it leaves the member or throws, while ProjectTo casts it, " +
                       "nests it as a struct, or refuses the query. Convert it with MapFrom, so both agree.",
                { Kind: MemberMapKind.Explicit, Conversion: ConversionKind.Direct, SourceValueType: { } source } when !MapCanTake(source, member.Type)
                    => $"{StrictMessage.Member(plan, member.Name)} is set by a MapFrom of type '{TypeDisplay.Name(source)}', which a " +
                       $"'{TypeDisplay.Name(member.Type)}' member cannot take from Map's boxed value, so Map throws, while ProjectTo " +
                       "casts it or refuses the query. Convert the value inside the MapFrom expression.",
                _ => null
            });

    /// <summary>A member matched by name through a getter or a setter that is not public.</summary>
    internal static void NonPublicAccessors(StrictInput input, MapperConfiguration _, List<string> errors)
        => StrictMembers.Report(input, errors, (plan, member) =>
        {
            if (!member.ReadsSourceByName || member.Source is not { } source)
                return null;

            var accessors = NonPublicAccessorDescriptions(member, source);
            return accessors.Count == 0
                ? null
                : $"{StrictMessage.Member(plan, member.Name)} is matched by name through {string.Join(" and ", accessors)}, " +
                  "which is not public. Map reads and writes it. Name the source with MapFrom, or make the accessor public.";
        });

    /// <summary>A name that more than one member answers once case is ignored: a source's or a destination's.</summary>
    internal static void CaseCollidingMembers(StrictInput input, MapperConfiguration _, List<string> errors)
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
    internal static void StructDestinationCallbacks(StrictInput input, MapperConfiguration _, List<string> errors)
        => errors.AddRange(input.Plans.Select(StructCallbackDescription).OfType<string>());

    private static string? StructCallbackDescription(TypeMapPlan plan)
        => plan.DestinationType.IsValueType && plan.CallbackNames is { Count: > 0 } callbacks
            ? $"{StrictMessage.Map(plan)} sets {string.Join(" and ", callbacks)} on a struct destination. " +
              "The callback receives a copy, so a write to the destination is lost. Set the member with ForMember, or use a class."
            : null;

    /// <summary>The spellings of one name that differ ordinally; null for one, a hidden member repeats it.</summary>
    private static List<string>? CaseVariants(IEnumerable<string> sameNameIgnoringCase)
    {
        var spellings = sameNameIgnoringCase.Distinct(StringComparer.Ordinal).ToList();
        return spellings.Count > 1 ? spellings : null;
    }

    /// <summary>The colliding spellings on the first hop of a by-name source path.</summary>
    /// <remarks>An included member's own hop is named by IncludeMembers, so it is not a match.</remarks>
    private static List<string>? CollidingSourceNames(TypeMapPlan plan, MemberPlan member)
    {
        if (!member.ReadsSourceByName || member.Source is not { } source)
            return null;

        var owner = plan.SourceType;
        for (var hop = 0; hop < source.Properties.Count; hop++)
        {
            var property = source.Properties[hop];
            var named = hop == 0 && source.IncludedMember != null;
            if (!named && CaseVariants(FindProperties(CachedMatchableProperties(owner), property.Name).Select(match => match.Name)) is { } variants)
                return variants;

            owner = IncludedType(property);
        }

        return null;
    }

    private static string Quoted(IEnumerable<string> names) => string.Join(" and ", names.Select(name => $"'{name}'"));

    private static List<string> NonPublicAccessorDescriptions(MemberPlan member, SourcePath source)
    {
        List<string> accessors = [];
        accessors.AddRange(source.Properties.Where(property => !HasPublicGetter(property))
            .Select(property => $"the getter of source property '{property.Name}'"));
        if (member is { IsConstructorParameter: false, Property: { } destination } && HasNonPublicSetter(destination))
            accessors.Add($"the setter of destination property '{destination.Name}'");
        return accessors;
    }

    /// <summary>True when Map's own cast accepts a boxed <paramref name="valueType"/> into the member.</summary>
    /// <remarks>Only a value type can fail it: a reference is cast to the member's type on its runtime type.</remarks>
    private static bool MapCanTake(Type valueType, Type memberType)
        => !valueType.IsValueType || BoxedCasts.Accepts(RuntimeHelpers.GetUninitializedObject(UnderlyingOrSame(valueType)), memberType);
}
