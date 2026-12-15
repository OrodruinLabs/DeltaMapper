using System.Diagnostics.CodeAnalysis;
using System.Linq.Expressions;
using DeltaMapper.Configuration.Strict;
using DeltaMapper.Planning;
using static DeltaMapper.Planning.TypeInspection;

namespace DeltaMapper.Runtime;

/// <summary>Materializes mapped collections and dictionaries for the compiled member resolvers.</summary>
[RequiresUnreferencedCode(RuntimeMapMessages.Reflects)]
[RequiresDynamicCode(RuntimeMapMessages.Reflects)]
internal static class CollectionMaterializer
{
    /// <summary>Maps a source collection to a destination collection; null in, null out.</summary>
    internal static object? MapCollection(
        object? sourceCollection,
        MemberPlan member,
        ElementConverter? converter,
        DestinationKit? setKit,
        MapperContext ctx)
    {
        if (sourceCollection == null)
            return null;

        var srcElementType = member.SourceElementType!;
        var dstElementType = member.DestinationElementType!;

        var enumerable = (System.Collections.IEnumerable)sourceCollection;
        var directAssign = IsDirectlyAssignable(srcElementType, dstElementType);
        var elementSource = ctx.Config.SelectMapSource(srcElementType, dstElementType);
        var convert = member.ItemsConvert(ctx.Config) ? converter : null;
        var capacity = enumerable is System.Collections.ICollection c ? c.Count : 0;
        List<object?> items = new(capacity);
        foreach (var item in enumerable)
        {
            if (!directAssign && convert != null)
                items.Add(convert.Convert(item, ctx));
            else if (item == null)
                items.Add(null);
            else
                items.Add(directAssign ? item : ctx.Config.ExecuteElement(item, elementSource, ctx));
        }
        return setKit is null ? CreateCollection(member.Type, dstElementType, items) : BuildSet(setKit, member.Name, items);
    }

    /// <summary>The kit that builds the member's set; null when the member is a list or an array.</summary>
    internal static DestinationKit? SetKitOf(MemberPlan member)
        => CollectionShape.IsSet(member.Type) ? DestinationKit.Reflected(member.DestinationElementType!) : null;

    /// <summary>The set of the mapped items; a null is an error where the set holds no null.</summary>
    private static object BuildSet(DestinationKit kit, string member, List<object?> items)
        => IsNonNullableValueType(kit.ElementType) && items.Contains(null)
            ? throw ElementConverter.NullElement(member, kit.ElementType)
            : kit.SetOf(items);

    private static object CreateCollection(Type destCollectionType, Type elementType, List<object?> items)
    {
        if (destCollectionType.IsArray)
        {
            var array = Array.CreateInstance(elementType, items.Count);
            for (int i = 0; i < items.Count; i++)
                array.SetValue(items[i], i);
            return array;
        }

        // Default to List<T>
        var listType = typeof(List<>).MakeGenericType(elementType);
        var list = (System.Collections.IList)Activator.CreateInstance(listType, items.Count)!;
        foreach (var item in items)
            list.Add(item);
        return list;
    }

    internal static ValueResolver BuildDictionary(MemberPlan member, ValueResolver read, ElementConverter? valueConverter)
    {
        IsDictionaryMapping(member.SourceValueType!, member.Type,
            out var srcKeyType, out var srcValType, out var dstKeyType, out var dstValType);
        var name = member.Name;
        var sKey = srcKeyType!; var sVal = srcValType!;
        var dKey = dstKeyType!; var dVal = dstValType!;
        // Use concrete destination type if it's a constructible dictionary, else default to Dictionary<,>
        var dstPropType = member.Type;
        var dstDictType = dstPropType.IsClass && !dstPropType.IsAbstract && dstPropType.GetConstructor(Type.EmptyTypes) != null
            ? dstPropType
            : typeof(Dictionary<,>).MakeGenericType(dKey, dVal);
        // Compiled KVP accessors for hot-path performance
        var kvpType = typeof(KeyValuePair<,>).MakeGenericType(sKey, sVal);
        var kvpKeyGetter = CompileKvpAccessor(kvpType, "Key");
        var kvpValGetter = CompileKvpAccessor(kvpType, "Value");
        var keyAssignable = IsDirectlyAssignable(sKey, dKey);
        var valAssignable = IsDirectlyAssignable(sVal, dVal);
        var dValIsNullable = !IsNonNullableValueType(dVal);

        return (src, ctx) =>
        {
            var srcDict = read(src, ctx);
            if (srcDict == null) return null;

            var valueSource = ctx.Config.SelectMapSource(sVal, dVal);
            var convert = member.ItemsConvert(ctx.Config) ? valueConverter : null;
            var newDict = (System.Collections.IDictionary)Activator.CreateInstance(dstDictType)!;
            foreach (var kvp in (System.Collections.IEnumerable)srcDict)
            {
                var entryKey = kvpKeyGetter(kvp!)!;
                var entryVal = kvpValGetter(kvp!);
                var key = keyAssignable ? entryKey : ctx.Config.Execute(entryKey, sKey, dKey, ctx);
                if (entryVal == null)
                {
                    if (!dValIsNullable)
                        throw new DeltaMapperException(MappingMessage.ValueNotMappable(name, $"A null dictionary value cannot map to non-nullable type '{TypeDisplay.Name(dVal)}'."));
                    newDict[key] = null;
                    continue;
                }
                var val = valAssignable ? entryVal
                    : convert != null ? convert.Convert(entryVal, ctx)
                    : ctx.Config.ExecuteElement(entryVal, valueSource, ctx);
                newDict[key] = val;
            }
            return newDict;
        };
    }

    private static Func<object, object?> CompileKvpAccessor(Type kvpType, string propertyName)
    {
        var param = Expression.Parameter(typeof(object));
        var cast = Expression.Convert(param, kvpType);
        var access = Expression.Property(cast, propertyName);
        var boxed = Expression.Convert(access, typeof(object));
        return Expression.Lambda<Func<object, object?>>(boxed, param).Compile();
    }
}
