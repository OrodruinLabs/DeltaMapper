using System.Diagnostics.CodeAnalysis;
using DeltaMapper.Runtime;
namespace DeltaMapper.Planning;

/// <summary>The rule for a member the runtime copies with a typed loop over a list or an array.</summary>
[RequiresUnreferencedCode(RuntimeMapMessages.Reflects)]
[RequiresDynamicCode(RuntimeMapMessages.Reflects)]
internal static class TypedListCopy
{
    /// <summary>True when the member is a plain copy into a property, between lists or arrays.</summary>
    internal static bool IsCopy(MemberPlan member)
        => member is { Conversion: ConversionKind.Collection, IsPlainCopy: true }
           && IsListOrArrayOf(member.Source!.Properties[0].PropertyType, member.SourceElementType!)
           && IsListOrArrayOf(member.Type, member.DestinationElementType!);

    /// <summary>True when the member is a typed list copy whose elements are class instances on both sides.</summary>
    internal static bool IsCopyOfClasses(MemberPlan member)
        => IsCopy(member) && !member.SourceElementType!.IsValueType && !member.DestinationElementType!.IsValueType;

    private static bool IsListOrArrayOf(Type collectionType, Type element)
        => collectionType == typeof(List<>).MakeGenericType(element) || collectionType == element.MakeArrayType();
}
