namespace DeltaMapper.EFCore;

using Middleware;
using Runtime;

/// <summary>Skips collection properties of EF Core proxy entities during mapping, avoiding lazy loading.</summary>
/// <remarks>The proxy flag is scoped to each source object; nested non-proxy objects map normally.</remarks>
internal sealed class EFCoreProxyMiddleware : IMappingMiddleware
{
    /// <inheritdoc />
    public object Map(object source, Type destType, MapperContext ctx, Func<object> next)
    {
        // The flag follows the current source, so nested non-proxy objects map collections normally.
        var wasProxy = ctx.IsProxyMapping;
        ctx.IsProxyMapping = IsProxy(source);
        try
        {
            return next();
        }
        finally
        {
            ctx.IsProxyMapping = wasProxy;
        }
    }

    /// <summary>Detects if the given object is an EF Core Castle.Core dynamic proxy.</summary>
    private static bool IsProxy(object entity)
    {
        var type = entity.GetType();
        var baseType = type.BaseType;

        // EF Core proxies inherit from the entity type and live in a dynamic assembly
        if (baseType is null || baseType == typeof(object))
            return false;

        // Castle.Core proxies have type names like "EntityTypeProxy" in DynamicProxyGenAssembly2
        return type != baseType
            && type.Assembly.GetName().Name is "DynamicProxyGenAssembly2" or "Castle.Core";
    }
}
