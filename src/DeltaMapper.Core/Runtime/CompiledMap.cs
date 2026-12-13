namespace DeltaMapper.Runtime;

/// <summary>Holds the compiled mapping delegate of one type pair; bound once every map is compiled.</summary>
internal sealed class CompiledMap
{
    private Func<object, object?, MapperContext, object> _mapFunc = NotBound;

    internal void Bind(Func<object, object?, MapperContext, object> mapFunc) => _mapFunc = mapFunc;

    internal object Execute(object source, object? existingDest, MapperContext ctx)
        => _mapFunc(source, existingDest, ctx);

    private static object NotBound(object source, object? existingDest, MapperContext ctx)
        => throw new InvalidOperationException("The map ran before its delegate was compiled.");
}
