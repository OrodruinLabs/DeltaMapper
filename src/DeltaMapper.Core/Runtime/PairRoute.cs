namespace DeltaMapper.Runtime;

/// <summary>How one mapper maps one source and destination pair, resolved once and then reused.</summary>
internal abstract class PairRoute;

/// <summary>A pair route; it takes a source that <c>Mapper</c> has already checked is not null.</summary>
/// <remarks>The services are the calling mapper's, since one configuration's routes serve every mapper of it.</remarks>
internal abstract class PairRoute<TSource, TDestination> : PairRoute
{
    public abstract TDestination Execute(object source, IServiceProvider? services);
}

/// <summary>Runs the pair's compiled map; used only when the configuration has no middleware.</summary>
internal sealed class CompiledMapRoute<TSource, TDestination>(MapperConfiguration config, CompiledMap map)
    : PairRoute<TSource, TDestination>
{
    public override TDestination Execute(object source, IServiceProvider? services)
        => (TDestination)map.Execute(source, null, MapperContext.ForCompiledMap(config, map, services, parameters: null));
}

/// <summary>Hands the pair to the configuration: a map found later or a late-registered factory.</summary>
internal sealed class ConfigurationRoute<TSource, TDestination>(MapperConfiguration config) : PairRoute<TSource, TDestination>
{
    public override TDestination Execute(object source, IServiceProvider? services)
        => (TDestination)config.Execute(source, typeof(TSource), typeof(TDestination), MapperContext.ForSingleRoot(config, services, parameters: null));
}

/// <summary>Runs the pair's generated factory, which reads no service.</summary>
/// <remarks>Execute fills the pair's <c>FactorySlot</c>; it holds only the <see cref="Owner"/> token.</remarks>
internal sealed class FactoryRoute<TSource, TDestination>(object owner, Func<TSource, TDestination> factory)
    : PairRoute<TSource, TDestination>
{
    public object Owner { get; } = owner;
    public Func<TSource, TDestination> Factory { get; } = factory;

    public override TDestination Execute(object source, IServiceProvider? services)
    {
        FactorySlot<TSource, TDestination>.Route = this;
        return Factory((TSource)source);
    }
}

/// <summary>The factory route of the configuration that last mapped the pair; a repeat call needs no lookup.</summary>
internal static class FactorySlot<TSource, TDestination>
{
    public static FactoryRoute<TSource, TDestination>? Route;
}
