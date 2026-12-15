using System.Diagnostics.CodeAnalysis;
using System.Linq.Expressions;
using System.Reflection;
using System.Runtime.CompilerServices;
using DeltaMapper.Runtime;

namespace DeltaMapper.Planning;

/// <summary>Type predicates and property lookups shared by member planning, the compiler and projection.</summary>
internal static class TypeInspection
{
    private const BindingFlags PublicInstance = BindingFlags.Public | BindingFlags.Instance;
    private const string NullableValueName = "Value";
    private const string ParamCollectionAttributeName = "System.Runtime.CompilerServices.ParamCollectionAttribute";

    private static readonly ConditionalWeakTable<Type, PropertyInfo[]> MatchablePropertiesByType = new();

    /// <summary>The type a <see cref="Nullable{T}"/> holds, else <paramref name="type"/> itself.</summary>
    internal static Type UnderlyingOrSame(Type type) => Nullable.GetUnderlyingType(type) ?? type;

    /// <summary>The nullable form of a value type, else the type itself; a ref struct has none.</summary>
    [RequiresDynamicCode(RuntimeMapMessages.Reflects)]
    internal static Type NullableOrSame(Type type)
        => IsNonNullableValueType(type) && !type.IsByRefLike ? typeof(Nullable<>).MakeGenericType(type) : type;

    /// <summary>True when the substitute is of the member's underlying type or widens to it.</summary>
    internal static bool IsOrWidensToMember(object substituteValue, Type memberType)
    {
        var substituteType = substituteValue.GetType();
        return substituteType == UnderlyingOrSame(memberType) || IsNumericWidening(substituteType, memberType);
    }

    /// <summary>The struct a nullable struct member holds, else the member's own type.</summary>
    internal static Type IncludedType(PropertyInfo includedMember)
        => Nullable.GetUnderlyingType(includedMember.PropertyType) ?? includedMember.PropertyType;

    /// <summary>True when <paramref name="owner"/> is a nullable struct of <paramref name="property"/>.</summary>
    internal static bool IsNullableOwner(Type owner, PropertyInfo property)
        => Nullable.GetUnderlyingType(owner) == property.DeclaringType;

    /// <summary>The expression <paramref name="property"/> is read from; a nullable struct gives its value.</summary>
    [RequiresUnreferencedCode(RuntimeMapMessages.Reflects)]
    [RequiresDynamicCode(RuntimeMapMessages.Reflects)]
    internal static Expression ReadableOwner(Expression owner, PropertyInfo property)
        => IsNullableOwner(owner.Type, property) ? Expression.Property(owner, NullableValueName) : owner;

    /// <summary>Public instance properties with a getter of any visibility, excluding indexers.</summary>
    /// <remarks>A private getter matches, as in 1.2.0; <see cref="PropertiesWithPublicGetter"/> is narrower.</remarks>
    [RequiresUnreferencedCode(RuntimeMapMessages.Reflects)]
    [RequiresDynamicCode(RuntimeMapMessages.Reflects)]
    internal static PropertyInfo[] MatchableProperties(Type type)
        => PublicProperties(type)
            .Where(p => p.CanRead && p.GetIndexParameters().Length == 0)
            .ToArray();

    /// <summary>The <see cref="MatchableProperties"/> of <paramref name="type"/>, found once; do not edit.</summary>
    /// <remarks>The table holds a collectible type weakly, so it does not keep one loaded.</remarks>
    [RequiresUnreferencedCode(RuntimeMapMessages.Reflects)]
    [RequiresDynamicCode(RuntimeMapMessages.Reflects)]
    internal static PropertyInfo[] CachedMatchableProperties(Type type)
        => MatchablePropertiesByType.GetValue(type, MatchableProperties);

    /// <summary>Public instance properties with a public getter, no indexers; MemberList.Source needs these.</summary>
    /// <remarks>A non-public getter is matchable but not required to be consumed, as in 1.2.0.</remarks>
    [RequiresUnreferencedCode(RuntimeMapMessages.Reflects)]
    [RequiresDynamicCode(RuntimeMapMessages.Reflects)]
    internal static IEnumerable<PropertyInfo> PropertiesWithPublicGetter(Type type)
        => PublicProperties(type)
            .Where(p => HasPublicGetter(p) && p.GetIndexParameters().Length == 0);

    /// <summary>True when the property has a getter that is public.</summary>
    internal static bool HasPublicGetter(PropertyInfo property) => property.GetGetMethod() != null;

    /// <summary>True when the property has a setter that is not public, which Map still writes through.</summary>
    internal static bool HasNonPublicSetter(PropertyInfo property) => property.CanWrite && property.GetSetMethod() == null;

    /// <summary>Public instance properties, including those an interface inherits from its base interfaces.</summary>
    /// <remarks><see cref="Type.GetProperties(BindingFlags)"/> omits those; the most-derived one comes first.</remarks>
    [RequiresUnreferencedCode(RuntimeMapMessages.Reflects)]
    [RequiresDynamicCode(RuntimeMapMessages.Reflects)]
    internal static IEnumerable<PropertyInfo> PublicProperties(Type type)
    {
        var own = type.GetProperties(PublicInstance);
        if (!type.IsInterface)
            return own;

        var names = new HashSet<string>(own.Select(p => p.Name), StringComparer.Ordinal);
        var all = new List<PropertyInfo>(own);
        foreach (var baseInterface in type.GetInterfaces())
        {
            foreach (var property in baseInterface.GetProperties(PublicInstance))
            {
                if (names.Add(property.Name))
                    all.Add(property);
            }
        }

        return all;
    }

    /// <summary>Public instance properties with a setter of any visibility, excluding indexers.</summary>
    internal static PropertyInfo[] WritableProperties(
        [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties)] Type type)
        => type.GetProperties(PublicInstance)
            .Where(p => p.CanWrite && p.GetIndexParameters().Length == 0)
            .ToArray();

    /// <summary>The first property whose name matches <paramref name="name"/>, ignoring case.</summary>
    internal static PropertyInfo? FindProperty(IReadOnlyList<PropertyInfo> properties, string name)
        => FindProperties(properties, name).FirstOrDefault();

    /// <summary>Every property whose name matches <paramref name="name"/> ignoring case, in declared order.</summary>
    internal static IEnumerable<PropertyInfo> FindProperties(IReadOnlyList<PropertyInfo> properties, string name)
        => properties.Where(property => NamesMatch(property.Name, name));

    /// <summary>True when two member names are the same ignoring case: the rule every name match uses.</summary>
    internal static bool NamesMatch(string first, string second) => first.Equals(second, StringComparison.OrdinalIgnoreCase);

    /// <summary>Finds the property chain a flattened name reads, such as [Customer, Name] for CustomerName.</summary>
    /// <remarks>Splits PascalCase greedily; returns <c>null</c> when no chain matches.</remarks>
    [RequiresUnreferencedCode(RuntimeMapMessages.Reflects)]
    [RequiresDynamicCode(RuntimeMapMessages.Reflects)]
    internal static IReadOnlyList<PropertyInfo>? FindFlattenedPath(Type root, string name)
        => FindFlattenedPath(root, name, intoNullableStructs: false);

    /// <summary>Finds the chain a flattened name reads through the struct a nullable struct member holds.</summary>
    /// <remarks>Tried after <see cref="FindFlattenedPath(Type, string)"/> found none; it only adds bindings.</remarks>
    [RequiresUnreferencedCode(RuntimeMapMessages.Reflects)]
    [RequiresDynamicCode(RuntimeMapMessages.Reflects)]
    internal static IReadOnlyList<PropertyInfo>? FindFlattenedPathThroughNullableStruct(Type root, string name)
        => FindFlattenedPath(root, name, intoNullableStructs: true);

    [RequiresUnreferencedCode(RuntimeMapMessages.Reflects)]
    [RequiresDynamicCode(RuntimeMapMessages.Reflects)]
    private static IReadOnlyList<PropertyInfo>? FindFlattenedPath(Type root, string name, bool intoNullableStructs)
    {
        var path = new List<PropertyInfo>();
        return TryWalk(root, name, path, intoNullableStructs) ? path : null;
    }

    [RequiresUnreferencedCode(RuntimeMapMessages.Reflects)]
    [RequiresDynamicCode(RuntimeMapMessages.Reflects)]
    private static bool TryWalk(Type currentType, string remaining, List<PropertyInfo> path, bool intoNullableStructs)
    {
        var properties = MatchableProperties(currentType);
        for (var length = remaining.Length; length >= 1; length--)
        {
            var prefix = remaining[..length];
            var suffix = remaining[length..];
            var matched = FindProperty(properties, prefix);
            if (matched == null) continue;

            path.Add(matched);
            if (suffix.Length == 0) return true;
            var walked = intoNullableStructs ? IncludedType(matched) : matched.PropertyType;
            if (IsTraversableType(walked) && TryWalk(walked, suffix, path, intoNullableStructs))
                return true;
            path.RemoveAt(path.Count - 1);
        }

        return false;
    }

    /// <summary>True for a value type other than <see cref="Nullable{T}"/>: a type that cannot hold null.</summary>
    internal static bool IsNonNullableValueType(Type type)
        => type.IsValueType && Nullable.GetUnderlyingType(type) == null;

    /// <summary>The element type of a <c>params</c> array parameter; null for any other parameter.</summary>
    internal static Type? ParamsElementType(ParameterInfo parameter)
        => parameter.IsDefined(typeof(ParamArrayAttribute), inherit: false) ? parameter.ParameterType.GetElementType() : null;

    /// <summary>The type a <c>params</c> collection parameter is built as; null if there is none.</summary>
    /// <remarks>An interface gets a <see cref="List{T}"/>; a class needs a public parameterless constructor.</remarks>
    [RequiresUnreferencedCode(RuntimeMapMessages.Reflects)]
    [RequiresDynamicCode(RuntimeMapMessages.Reflects)]
    internal static Type? ParamsCollectionInstanceType(ParameterInfo parameter)
    {
        if (!parameter.CustomAttributes.Any(a => a.AttributeType.FullName == ParamCollectionAttributeName))
            return null;

        var type = parameter.ParameterType;
        if (type.IsInterface)
        {
            var list = typeof(List<>).MakeGenericType(type.GetGenericArguments());
            return type.IsAssignableFrom(list) ? list : null;
        }

        var buildable = !type.IsByRefLike && !type.IsAbstract && type.GetConstructor(PublicInstance, Type.EmptyTypes) != null;
        return buildable ? type : null;
    }

    internal static bool IsInitOnly(PropertyInfo property)
    {
        var setter = property.GetSetMethod(true);
        if (setter == null) return false;
        return setter.ReturnParameter.GetRequiredCustomModifiers()
            .Any(m => m.FullName == "System.Runtime.CompilerServices.IsExternalInit");
    }

    /// <summary>True when only an object initializer fills the type's members in generated code.</summary>
    /// <remarks>An init-only property and no non-init setter that is public, internal or protected internal.</remarks>
    internal static bool IsFilledOnlyByInitializer(
        [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties)] Type type)
    {
        var writable = WritableProperties(type);
        return writable.Any(IsInitOnly) && !writable.Any(HasPublicOrInternalNonInitSetter);
    }

    /// <summary>True when the property has a non-init setter that is public, internal or protected internal.</summary>
    /// <remarks>The generated path writes exactly these properties; the runtime in-place fill follows it.</remarks>
    internal static bool HasPublicOrInternalNonInitSetter(PropertyInfo property)
    {
        var setter = property.GetSetMethod(nonPublic: true);
        return setter is { IsPrivate: false, IsFamily: false, IsFamilyAndAssembly: false } && !IsInitOnly(property);
    }

    [RequiresUnreferencedCode(RuntimeMapMessages.Reflects)]
    [RequiresDynamicCode(RuntimeMapMessages.Reflects)]
    internal static bool HasParameterlessConstructor(Type type)
        => type.IsValueType
           || type.GetConstructor(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, Type.EmptyTypes) != null;

    /// <summary>True for types flattening can traverse: not primitives, strings or enums.</summary>
    internal static bool IsTraversableType(Type type)
    {
        return !type.IsPrimitive
            && !type.IsEnum
            && type != typeof(string)
            && type != typeof(decimal);
    }

    internal static bool IsDirectlyAssignable(Type srcType, Type dstType)
    {
        return dstType.IsAssignableFrom(srcType);
    }

    /// <summary>True when a flattened <paramref name="srcType"/> assigns to <paramref name="dstType"/>.</summary>
    /// <remarks>Allows direct assignment, same-enum nullability differences and Nullable T to T.</remarks>
    internal static bool CanAssignFlattenedLeaf(Type srcType, Type dstType)
    {
        if (IsDirectlyAssignable(srcType, dstType))
            return true;

        if (IsSameEnumNullabilityDiff(srcType, dstType))
            return true;

        // Nullable<T> to T and back is allowed for value types: the compiled setter's Convert handles the unboxing.
        var srcUnderlying = Nullable.GetUnderlyingType(srcType) ?? srcType;
        var dstUnderlying = Nullable.GetUnderlyingType(dstType) ?? dstType;
        return srcType != dstType
            && srcUnderlying == dstUnderlying
            && srcUnderlying.IsValueType
            && !srcUnderlying.IsEnum;
    }

    internal static bool IsSameEnumNullabilityDiff(Type srcType, Type dstType)
    {
        var srcUnderlying = Nullable.GetUnderlyingType(srcType) ?? srcType;
        var dstUnderlying = Nullable.GetUnderlyingType(dstType) ?? dstType;
        return srcUnderlying.IsEnum && srcUnderlying == dstUnderlying && srcType != dstType;
    }

    internal static bool IsSameValueTypeNullabilityDiff(Type srcType, Type dstType)
    {
        var srcUnderlying = Nullable.GetUnderlyingType(srcType);
        if (srcUnderlying == null) return false; // source is not nullable
        return srcUnderlying == dstType; // dest is the unwrapped type
    }

    internal static bool IsEnumMapping(Type srcType, Type dstType)
    {
        var srcUnderlying = Nullable.GetUnderlyingType(srcType) ?? srcType;
        var dstUnderlying = Nullable.GetUnderlyingType(dstType) ?? dstType;
        return srcUnderlying.IsEnum && dstUnderlying.IsEnum && srcUnderlying != dstUnderlying;
    }

    [RequiresUnreferencedCode(RuntimeMapMessages.Reflects)]
    [RequiresDynamicCode(RuntimeMapMessages.Reflects)]
    internal static bool IsDictionaryMapping(Type srcType, Type dstType,
        [NotNullWhen(true)] out Type? srcKey, [NotNullWhen(true)] out Type? srcVal,
        [NotNullWhen(true)] out Type? dstKey, [NotNullWhen(true)] out Type? dstVal)
    {
        srcKey = srcVal = dstKey = dstVal = null;
        var srcDict = GetDictionaryTypes(srcType);
        var dstDict = GetDictionaryTypes(dstType);
        if (srcDict == null || dstDict == null) return false;
        srcKey = srcDict.Value.Key; srcVal = srcDict.Value.Value;
        dstKey = dstDict.Value.Key; dstVal = dstDict.Value.Value;
        return true;
    }

    [RequiresUnreferencedCode(RuntimeMapMessages.Reflects)]
    [RequiresDynamicCode(RuntimeMapMessages.Reflects)]
    internal static (Type Key, Type Value)? GetDictionaryTypes(Type type)
    {
        // Check the type itself
        if (type.IsGenericType)
        {
            var genDef = type.GetGenericTypeDefinition();
            if (genDef == typeof(Dictionary<,>) || genDef == typeof(IDictionary<,>) || genDef == typeof(IReadOnlyDictionary<,>))
            {
                var args = type.GetGenericArguments();
                return (args[0], args[1]);
            }
        }

        // Scan implemented interfaces for IDictionary<,> or IReadOnlyDictionary<,>
        foreach (var iface in type.GetInterfaces())
        {
            if (!iface.IsGenericType) continue;
            var ifaceDef = iface.GetGenericTypeDefinition();
            if (ifaceDef == typeof(IDictionary<,>) || ifaceDef == typeof(IReadOnlyDictionary<,>))
            {
                var args = iface.GetGenericArguments();
                return (args[0], args[1]);
            }
        }

        return null;
    }

    /// <summary>The safe numeric widening paths, which lose no value or precision.</summary>
    private static readonly Dictionary<Type, HashSet<Type>> _wideningMap = new()
    {
        [typeof(byte)] = new() { typeof(short), typeof(ushort), typeof(int), typeof(uint), typeof(long), typeof(ulong), typeof(float), typeof(double), typeof(decimal) },
        [typeof(sbyte)] = new() { typeof(short), typeof(int), typeof(long), typeof(float), typeof(double), typeof(decimal) },
        [typeof(short)] = new() { typeof(int), typeof(long), typeof(float), typeof(double), typeof(decimal) },
        [typeof(ushort)] = new() { typeof(int), typeof(uint), typeof(long), typeof(ulong), typeof(float), typeof(double), typeof(decimal) },
        [typeof(int)] = new() { typeof(long), typeof(double), typeof(decimal) },
        [typeof(uint)] = new() { typeof(long), typeof(ulong), typeof(double), typeof(decimal) },
        [typeof(long)] = new() { typeof(decimal) },
        [typeof(ulong)] = new() { typeof(decimal) },
        [typeof(float)] = new() { typeof(double) },
    };

    /// <summary>True when srcType widens to dstType without overflow or precision loss.</summary>
    internal static bool IsNumericWidening(Type srcType, Type dstType)
    {
        var srcUnderlying = Nullable.GetUnderlyingType(srcType) ?? srcType;
        var dstUnderlying = Nullable.GetUnderlyingType(dstType) ?? dstType;
        return _wideningMap.TryGetValue(srcUnderlying, out var targets) && targets.Contains(dstUnderlying);
    }

    /// <summary>True for a user-defined struct: not a primitive, enum, decimal or Nullable.</summary>
    /// <remarks><see cref="IsComplexType"/> is false for it, though a map can be registered for it.</remarks>
    internal static bool IsComplexStruct(Type type)
        => type.IsValueType
           && !type.IsPrimitive
           && !type.IsEnum
           && type != typeof(decimal)
           && Nullable.GetUnderlyingType(type) == null;

    internal static bool IsComplexType(Type type)
    {
        return !type.IsPrimitive
            && !type.IsEnum
            && type != typeof(string)
            && type != typeof(decimal)
            && type.IsClass;
    }

    /// <summary>True when a MapFrom resolver's return type differs from the destination and needs a map.</summary>
    internal static bool NeedsRecursiveMapping(Type? resolverReturnType, Type destinationType)
    {
        return resolverReturnType != null
            && resolverReturnType != destinationType
            && !destinationType.IsAssignableFrom(resolverReturnType)
            && IsComplexType(resolverReturnType);
    }

    /// <summary>True when both sides have an element type and a map can build the destination from its items.</summary>
    [RequiresUnreferencedCode(RuntimeMapMessages.Reflects)]
    [RequiresDynamicCode(RuntimeMapMessages.Reflects)]
    internal static bool IsCollectionMapping(
        Type srcType, Type dstType, [NotNullWhen(true)] out Type? srcElement, [NotNullWhen(true)] out Type? dstElement)
    {
        srcElement = null;
        dstElement = null;

        var srcElementType = GetEnumerableElementType(srcType);
        var dstElementType = GetEnumerableElementType(dstType);

        if (srcElementType != null && dstElementType != null
            && (CanBuildCollection(dstType, dstElementType) || CollectionShape.IsSet(dstType)))
        {
            srcElement = srcElementType;
            dstElement = dstElementType;
            return true;
        }

        return false;
    }

    /// <summary>The element pair to map; a Nullable destination element and a Nullable source are unwrapped.</summary>
    internal static (Type Source, Type Destination) ElementMapPair(Type srcElement, Type dstElement)
        => Nullable.GetUnderlyingType(dstElement) is { } dstUnderlying
            ? (Nullable.GetUnderlyingType(srcElement) ?? srcElement, dstUnderlying)
            : (srcElement, dstElement);

    /// <summary>True when both sides are collections and the destination is no list or array, sets included.</summary>
    /// <remarks>A set is built from its items, so a caller asks that first.</remarks>
    [RequiresUnreferencedCode(RuntimeMapMessages.Reflects)]
    [RequiresDynamicCode(RuntimeMapMessages.Reflects)]
    internal static bool IsNonListCollectionPair(Type srcType, Type dstType)
        => GetDeclaredElementType(srcType) != null
           && GetDeclaredElementType(dstType) is { } dstElement
           && !CanBuildCollection(dstType, dstElement);

    /// <summary>True when a pair maps a class or struct implementing the interface to the destination.</summary>
    internal static bool HasInstanceMapCandidate(
        IEnumerable<(Type Source, Type Destination)> pairs, Type declared, Type destination)
        => declared.IsInterface
           && pairs.Any(pair => pair.Destination == destination
                                && !pair.Source.IsInterface && declared.IsAssignableFrom(pair.Source));

    /// <summary>True when the pair maps through a pair map: a class source or an unbuildable collection pair.</summary>
    [RequiresUnreferencedCode(RuntimeMapMessages.Reflects)]
    [RequiresDynamicCode(RuntimeMapMessages.Reflects)]
    internal static bool MapsAsNestedPair(Type srcType, Type dstType)
        => IsComplexType(srcType) || IsNonListCollectionPair(srcType, dstType);

    /// <summary>The element type of an array or an <c>IEnumerable&lt;T&gt;</c>; none for a string.</summary>
    /// <remarks>A generic enumerating its one argument gives it; else the sole <c>IEnumerable&lt;T&gt;</c>.</remarks>
    [RequiresUnreferencedCode(RuntimeMapMessages.Reflects)]
    [RequiresDynamicCode(RuntimeMapMessages.Reflects)]
    internal static Type? GetEnumerableElementType(Type type)
    {
        if (type == typeof(string))
            return null;

        if (GetDeclaredElementType(type) is { } declared)
            return declared;

        var enumerables = type.GetInterfaces()
            .Where(i => i.IsGenericType && i.GetGenericTypeDefinition() == typeof(IEnumerable<>))
            .ToList();
        return enumerables.Count == 1 ? enumerables[0].GetGenericArguments()[0] : null;
    }

    /// <summary>The element type an array or a one-type-argument generic states itself; none otherwise.</summary>
    [RequiresUnreferencedCode(RuntimeMapMessages.Reflects)]
    [RequiresDynamicCode(RuntimeMapMessages.Reflects)]
    private static Type? GetDeclaredElementType(Type type)
        => CollectionShape.DeclaredElement(type) is { } element
           && (type.IsArray || typeof(IEnumerable<>).MakeGenericType(element).IsAssignableFrom(type))
            ? element
            : null;

    /// <summary>True for a single-dimension array or a type a <c>List&lt;T&gt;</c> is assignable to.</summary>
    [RequiresUnreferencedCode(RuntimeMapMessages.Reflects)]
    [RequiresDynamicCode(RuntimeMapMessages.Reflects)]
    internal static bool CanBuildCollection(Type dstType, Type elementType)
        => CollectionShape.Fits(dstType, typeof(List<>).MakeGenericType(elementType));
}
