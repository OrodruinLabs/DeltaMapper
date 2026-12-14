namespace DeltaMapper.Runtime;

/// <summary>Holds the compiled mapping delegate of one type pair; bound once every map is compiled.</summary>
internal sealed class CompiledMap
{
    private Func<object, object?, MapperContext, object> _mapFunc = NotBound;

    /// <summary>False only when the map and the children it calls directly leave the call's context alone.</summary>
    internal bool UsesContextState { get; private set; } = true;

    internal void Bind(Func<object, object?, MapperContext, object> mapFunc, bool usesContextState)
    {
        _mapFunc = mapFunc;
        UsesContextState = usesContextState;
    }

    internal object Execute(object source, object? existingDest, MapperContext ctx)
        => _mapFunc(source, existingDest, ctx);

    private static object NotBound(object source, object? existingDest, MapperContext ctx)
        => throw new InvalidOperationException("The map ran before its delegate was compiled.");
}
