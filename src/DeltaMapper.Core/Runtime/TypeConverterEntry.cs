using System.Diagnostics.CodeAnalysis;

namespace DeltaMapper.Runtime;

/// <summary>Converts a value a member read, never null, to the type the member holds.</summary>
internal delegate object? ConvertValue(object value, MapperContext ctx);

/// <summary>A registered type converter: a function, or a service the call's provider builds.</summary>
/// <param name="Build">Makes the <see cref="ConvertValue"/> once the configuration's service slots are known.</param>
/// <param name="ServiceType">The converter type the provider builds; null for a function.</param>
internal sealed record TypeConverterEntry(Func<ServiceSlots, ConvertValue> Build, Type? ServiceType = null)
{
    /// <summary>A converter that is a function of the value alone.</summary>
    internal static TypeConverterEntry OfFunc<TSource, TDestination>(Func<TSource, TDestination> converter)
    {
        object? Convert(object value, MapperContext _) => converter((TSource)value);
        return new TypeConverterEntry(_ => Convert);
    }

    /// <summary>A converter the call's provider builds, one instance for every member of the call.</summary>
    internal static TypeConverterEntry OfService<TSource, TDestination,
        [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)] TConverter>()
        where TConverter : class, ITypeConverter<TSource, TDestination>
        => new(
            slots =>
            {
                var slot = slots.SlotOf(typeof(TConverter));
                return (value, ctx) => ctx.Service<TConverter>(slot).Convert((TSource)value);
            },
            typeof(TConverter));
}
