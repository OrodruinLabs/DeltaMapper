using System.Collections.Generic;
using Microsoft.CodeAnalysis;

namespace DeltaMapper.SourceGen
{
    /// <summary>The one rule that decides which source feeds a destination member.</summary>
    /// <remarks>Own property by name, else the flattened chain; a [MapMember] names its source, unflattened.</remarks>
    internal static class SourceMatching
    {
        /// <summary>True when the member is marked ignored or an [IgnoreMember] covers it for the pair.</summary>
        public static bool IsIgnored(AttributeConfig? attrConfig, INamedTypeSymbol src, INamedTypeSymbol dst, IPropertySymbol dstProp)
            => MappableProperties.IsMarkedIgnored(dstProp) || (attrConfig?.IsIgnored(src, dst, dstProp.Name) ?? false);

        /// <summary>The source of a destination member, or null when no source property or chain matches it.</summary>
        public static SourceMatch? Find(
            MappableProperties properties,
            AttributeConfig? attrConfig,
            INamedTypeSymbol src,
            INamedTypeSymbol dst,
            IReadOnlyList<IPropertySymbol> srcProps,
            IPropertySymbol dstProp)
        {
            // [MapMember] remaps the destination property to a different source property
            var mapMember = attrConfig?.FindMapMember(src, dst, dstProp.Name);
            var substitute = attrConfig?.FindNullSubstitute(src, dst, dstProp.Name);

            if (MappableProperties.FindByName(srcProps, mapMember?.SourceMember ?? dstProp.Name) is { } own)
                return new SourceMatch(new[] { own }, substitute);

            if (mapMember is not null)
                return null;

            return properties.FindFlattened(src, dstProp.Name) is { } path ? new SourceMatch(path, substitute) : null;
        }
    }
}
