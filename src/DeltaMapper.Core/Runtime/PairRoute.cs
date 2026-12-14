namespace DeltaMapper.Runtime;

/// <summary>How one mapper maps one source and destination pair, resolved once and then reused.</summary>
internal abstract class PairRoute;

/// <summary>A pair route; it takes a source that <c>Mapper</c> has already checked is not null.</summary>
internal abstract class PairRoute<TSource, TDestination> : PairRoute
{
    public abstract TDestination Execute(object source);
}

/// <summary>Runs the pair's compiled map; used only when the configuration has no middleware.</summary>
internal sealed class CompiledMapRoute<TSource, TDestination>(MapperConfiguration config, CompiledMap map)
    : PairRoute<TSource, TDestination>
{
    public override TDestination Execute(object source)
        => (TDestination)map.Execute(source, null, MapperContext.ForCompiledMap(config, map));
}

/// <summary>Hands the pair to the configuration: a map found later or a late-registered factory.</summary>
internal sealed class ConfigurationRoute<TSource, TDestination>(MapperConfiguration config) : PairRoute<TSource, TDestination>
{
    public override TDestination Execute(object source)
        => (TDestination)config.Execute(source, typeof(TSource), typeof(TDestination), MapperContext.ForSingleRoot(config));
}

/// <summary>Runs the pair's generated factory.</summary>
/// <remarks>Execute fills the pair's <c>FactorySlot</c>; it holds only the <see cref="Owner"/> token.</remarks>
internal sealed class FactoryRoute<TSource, TDestination>(object owner, Func<TSource, TDestination> factory)
    : PairRoute<TSource, TDestination>
{
    public object Owner { get; } = owner;
    public Func<TSource, TDestination> Factory { get; } = factory;

    public override TDestination Execute(object source)
    {
        FactorySlot<TSource, TDestination>.Route = this;
        return Factory((TSource)source);
    }
}

/// <summary>The factory route of the mapper that last mapped the pair, so its repeat call needs no lookup.</summary>
internal static class FactorySlot<TSource, TDestination>
{
    public static FactoryRoute<TSource, TDestination>? Route;
}
