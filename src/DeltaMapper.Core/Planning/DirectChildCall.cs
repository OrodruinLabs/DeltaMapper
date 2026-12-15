using System.Diagnostics.CodeAnalysis;
using DeltaMapper.Runtime;
using static DeltaMapper.Planning.TypeInspection;

namespace DeltaMapper.Planning;

/// <summary>The child map a member's inline code calls, with the pair it runs.</summary>
internal readonly record struct DirectChild(Type Source, Type Destination, CompiledMap Map)
{
    internal (Type, Type) Pair => (Source, Destination);
}

/// <summary>The one rule for which child map a member's inline code calls directly.</summary>
[RequiresUnreferencedCode(RuntimeMapMessages.Reflects)]
[RequiresDynamicCode(RuntimeMapMessages.Reflects)]
internal static class DirectChildCall
{
    /// <summary>The child map <paramref name="member"/> calls inline; null when it runs through a resolver.</summary>
    /// <remarks>A constructor parameter never calls its child directly: its value comes from its resolver.</remarks>
    internal static DirectChild? Of(MemberPlan member, InlinableChildren children)
    {
        if (member.IsConstructorParameter || !member.IsPlainCopy)
            return null;

        return member.Conversion switch
        {
            ConversionKind.NestedMap => NestedChild(member, children),
            ConversionKind.Collection when TypedListCopy.IsCopy(member) => ElementChild(member, children),
            _ => null,
        };
    }

    /// <summary>The map of a nested member; a struct source is boxed, so it is left to the resolver.</summary>
    private static DirectChild? NestedChild(MemberPlan member, InlinableChildren children)
        => member.NestedSource == NestedSource.ByInstance || member.SourceValueType!.IsValueType
            ? null
            : Find(children, member.SourceValueType!, member.Type);

    /// <summary>The element map of a typed list copy; a struct element is left to the resolver.</summary>
    private static DirectChild? ElementChild(MemberPlan member, InlinableChildren children)
    {
        var sourceElement = member.SourceElementType!;
        var destinationElement = member.DestinationElementType!;
        return IsDirectlyAssignable(sourceElement, destinationElement)
               || sourceElement.IsValueType
               || IsNonNullableValueType(destinationElement)
            ? null
            : Find(children, sourceElement, destinationElement);
    }

    private static DirectChild? Find(InlinableChildren children, Type source, Type destination)
        => children.TryGet(source, destination, out var map) ? new DirectChild(source, destination, map) : null;
}
