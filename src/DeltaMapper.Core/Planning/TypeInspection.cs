using System.Reflection;

namespace DeltaMapper.Planning;

/// <summary>Type predicates and property lookups shared by member planning, the compiler and projection.</summary>
internal static class TypeInspection
{
    private const BindingFlags PublicInstance = BindingFlags.Public | BindingFlags.Instance;

    /// <summary>Public instance properties with a getter of any visibility, excluding indexers.</summary>
    /// <remarks>A private getter matches, as in 1.2.0; <see cref="PropertiesWithPublicGetter"/> is narrower.</remarks>
    internal static PropertyInfo[] MatchableProperties(Type type)
        => PublicProperties(type)
            .Where(p => p.CanRead && p.GetIndexParameters().Length == 0)
            .ToArray();

    /// <summary>Public instance properties with a public getter, no indexers; MemberList.Source needs these.</summary>
    /// <remarks>A non-public getter is matchable but not required to be consumed, as in 1.2.0.</remarks>
    internal static IEnumerable<PropertyInfo> PropertiesWithPublicGetter(Type type)
        => PublicProperties(type)
            .Where(p => p.GetGetMethod() != null && p.GetIndexParameters().Length == 0);

    /// <summary>Public instance properties, including those an interface inherits from its base interfaces.</summary>
    /// <remarks><see cref="Type.GetProperties(BindingFlags)"/> omits those; the most-derived one comes first.</remarks>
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
    internal static PropertyInfo[] WritableProperties(Type type)
        => type.GetProperties(PublicInstance)
            .Where(p => p.CanWrite && p.GetIndexParameters().Length == 0)
            .ToArray();

    internal static PropertyInfo? FindProperty(IReadOnlyList<PropertyInfo> properties, string name)
    {
        foreach (var property in properties)
        {
            if (property.Name.Equals(name, StringComparison.OrdinalIgnoreCase))
                return property;
        }

        return null;
    }

    /// <summary>Finds the property chain a flattened name reads, such as [Customer, Name] for CustomerName.</summary>
    /// <remarks>Splits PascalCase greedily; returns <c>null</c> when no chain matches.</remarks>
    internal static IReadOnlyList<PropertyInfo>? FindFlattenedPath(Type root, string name)
    {
        var path = new List<PropertyInfo>();
        return TryWalk(root, name, path) ? path : null;
    }

    private static bool TryWalk(Type currentType, string remaining, List<PropertyInfo> path)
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
            if (IsTraversableType(matched.PropertyType) && TryWalk(matched.PropertyType, suffix, path))
                return true;
            path.RemoveAt(path.Count - 1);
        }

        return false;
    }

    /// <summary>True for a value type other than <see cref="Nullable{T}"/>: a type that cannot hold null.</summary>
    internal static bool IsNonNullableValueType(Type type)
        => type.IsValueType && Nullable.GetUnderlyingType(type) == null;

    internal static bool IsInitOnly(PropertyInfo property)
    {
        var setter = property.GetSetMethod(true);
        if (setter == null) return false;
        return setter.ReturnParameter.GetRequiredCustomModifiers()
            .Any(m => m.FullName == "System.Runtime.CompilerServices.IsExternalInit");
    }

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

    internal static bool IsDictionaryMapping(Type srcType, Type dstType,
        out Type? srcKey, out Type? srcVal, out Type? dstKey, out Type? dstVal)
    {
        srcKey = srcVal = dstKey = dstVal = null;
        var srcDict = GetDictionaryTypes(srcType);
        var dstDict = GetDictionaryTypes(dstType);
        if (srcDict == null || dstDict == null) return false;
        srcKey = srcDict.Value.Key; srcVal = srcDict.Value.Value;
        dstKey = dstDict.Value.Key; dstVal = dstDict.Value.Value;
        return true;
    }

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

    /// <summary>True when both types, Nullable unwrapped, are numeric or enum: the pairs a cast converts.</summary>
    internal static bool IsNumericOrEnumPair(Type srcType, Type dstType)
        => IsNumericOrEnum(srcType) && IsNumericOrEnum(dstType);

    private static bool IsNumericOrEnum(Type type)
    {
        // An enum reports the type code of its underlying type.
        var code = Type.GetTypeCode(Nullable.GetUnderlyingType(type) ?? type);
        return code is >= TypeCode.SByte and <= TypeCode.Decimal;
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

    internal static bool IsCollectionMapping(Type srcType, Type dstType, out Type? srcElement, out Type? dstElement)
    {
        srcElement = null;
        dstElement = null;

        var srcElementType = GetEnumerableElementType(srcType);
        var dstElementType = GetEnumerableElementType(dstType);

        if (srcElementType != null && dstElementType != null)
        {
            srcElement = srcElementType;
            dstElement = dstElementType;
            return true;
        }

        return false;
    }

    internal static Type? GetEnumerableElementType(Type type)
    {
        // Skip string — it implements IEnumerable<char> but should not be treated as a collection
        if (type == typeof(string))
            return null;

        if (type.IsArray)
            return type.GetElementType();

        if (type.IsGenericType)
        {
            var genArgs = type.GetGenericArguments();
            if (genArgs.Length == 1)
            {
                var enumerableInterface = typeof(IEnumerable<>).MakeGenericType(genArgs[0]);
                if (enumerableInterface.IsAssignableFrom(type))
                    return genArgs[0];
            }
        }

        return null;
    }
}
