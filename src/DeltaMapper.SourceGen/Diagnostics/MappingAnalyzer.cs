using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis;

namespace DeltaMapper.SourceGen.Diagnostics
{
    /// <summary>Analyzes [GenerateMap] pairs: DM001 to DM004, DM009 and DM010; the generator reports DM005.</summary>
    internal static class MappingAnalyzer
    {
        /// <summary>Reports DM001, or DM009 if inherited, for each unmatched writable destination property.</summary>
        /// <remarks>A source or flattened chain matches by name and type; the attributes suppress it.</remarks>
        public static void ReportUnmappedProperties(
            List<DiagnosticInfo> diagnostics,
            MappableProperties properties,
            INamedTypeSymbol src,
            INamedTypeSymbol dst,
            ProfilePairs knownPairs,
            Location attributeLocation,
            AttributeConfig config)
        {
            var srcReadableProps = properties.GetReadable(src);

            foreach (var dstProp in properties.GetWritable(dst))
            {
                if (SourceMatching.IsIgnored(config, src, dst, dstProp))
                    continue;

                var match = SourceMatching.Find(properties, config, src, dst, srcReadableProps, dstProp);

                // A [MapMember] from an existing source property is DM004's to judge; a typo yields DM003 and DM001.
                if (match is not null && config.FindMapMember(src, dst, dstProp.Name) is not null)
                    continue;

                bool hasMatch = properties.CanFill(dstProp) &&
                    match is not null &&
                    PropertyAssignment.Build(match, properties, dstProp, (src, dst), knownPairs) is not null;

                if (hasMatch)
                    continue;

                diagnostics.Add(UnmappedDiagnostic(src, dst, dstProp, attributeLocation));
            }
        }

        /// <summary>DM001 for an unmapped member of the destination itself; DM009 for an inherited one.</summary>
        private static DiagnosticInfo UnmappedDiagnostic(
            INamedTypeSymbol src,
            INamedTypeSymbol dst,
            IPropertySymbol dstProp,
            Location attributeLocation)
            => SymbolEqualityComparer.Default.Equals(dstProp.ContainingType, dst)
                ? DiagnosticInfo.Create(
                    DiagnosticDescriptors.UnmappedDestinationProperty, attributeLocation, dstProp.Name, dst.Name, src.Name)
                : DiagnosticInfo.Create(
                    DiagnosticDescriptors.UnmappedInheritedProperty,
                    attributeLocation,
                    dstProp.Name,
                    dst.Name,
                    src.Name,
                    dstProp.ContainingType.Name);

        /// <summary>Reports DM010 for a [SkipNullSourceMembers] on a destination only an initializer fills.</summary>
        public static void ReportSkipNullOnInitializerOnlyDestination(
            List<DiagnosticInfo> diagnostics,
            MappableProperties properties,
            INamedTypeSymbol src,
            INamedTypeSymbol dst,
            AttributeConfig config)
        {
            var skips = config.SkipNullSourceMembers.Where(skip => skip.IsForPair(src, dst)).ToList();
            if (skips.Count == 0 || !properties.IsFilledOnlyByInitializer(dst))
                return;

            foreach (var skip in skips)
            {
                diagnostics.Add(DiagnosticInfo.Create(
                    DiagnosticDescriptors.SkipNullOnInitializerOnlyDestination, skip.Location, src.Name, dst.Name));
            }
        }

        /// <summary>Reports DM003 for an ignored, substituted or allowed-null name the destination lacks.</summary>
        public static void ReportInvalidIgnoreMembers(
            List<DiagnosticInfo> diagnostics,
            MappableProperties properties,
            INamedTypeSymbol src,
            INamedTypeSymbol dst,
            AttributeConfig config)
        {
            var dstProps = properties.GetWritable(dst);

            foreach (var ignore in config.Ignores)
            {
                if (!ignore.IsForPair(src, dst))
                    continue;

                if (MappableProperties.FindByName(dstProps, ignore.TargetMember) is null)
                {
                    var diagnostic = DiagnosticInfo.Create(
                        DiagnosticDescriptors.IgnoreMemberPropertyNotFound,
                        ignore.Location,
                        ignore.TargetMember,
                        dst.Name);

                    diagnostics.Add(diagnostic);
                }
            }

            foreach (var nullSub in config.NullSubstitutes)
            {
                if (!nullSub.IsForPair(src, dst))
                    continue;

                if (MappableProperties.FindByName(dstProps, nullSub.TargetMember) is null)
                {
                    var diagnostic = DiagnosticInfo.Create(
                        DiagnosticDescriptors.IgnoreMemberPropertyNotFound,
                        nullSub.Location,
                        nullSub.TargetMember,
                        dst.Name);

                    diagnostics.Add(diagnostic);
                }
            }

            foreach (var skip in config.SkipNullSourceMembers.Where(skip => skip.IsForPair(src, dst)))
            {
                foreach (var name in skip.AllowNull.Where(name => MappableProperties.FindByName(dstProps, name) is null))
                {
                    diagnostics.Add(DiagnosticInfo.Create(
                        DiagnosticDescriptors.IgnoreMemberPropertyNotFound, skip.Location, name, dst.Name));
                }
            }
        }

        /// <summary>Reports DM004 for each [MapMember] whose source and destination property types differ.</summary>
        public static void ReportIncompatibleMapMembers(
            List<DiagnosticInfo> diagnostics,
            MappableProperties properties,
            INamedTypeSymbol src,
            INamedTypeSymbol dst,
            ProfilePairs knownPairs,
            AttributeConfig config)
        {
            var srcProps = properties.GetReadable(src);
            var dstProps = properties.GetWritable(dst);

            foreach (var mapMember in config.MapMembers)
            {
                if (!mapMember.IsForPair(src, dst))
                    continue;

                var srcProp = MappableProperties.FindByName(srcProps, mapMember.SourceMember);
                var dstProp = MappableProperties.FindByName(dstProps, mapMember.DestinationMember);

                // Report DM003 when the source property doesn't exist
                if (srcProp is null)
                {
                    var diagnostic = DiagnosticInfo.Create(
                        DiagnosticDescriptors.IgnoreMemberPropertyNotFound,
                        mapMember.Location,
                        mapMember.SourceMember,
                        src.Name);
                    diagnostics.Add(diagnostic);
                    continue;
                }

                // Report DM003 when the destination property doesn't exist
                if (dstProp is null)
                {
                    var diagnostic = DiagnosticInfo.Create(
                        DiagnosticDescriptors.IgnoreMemberPropertyNotFound,
                        mapMember.Location,
                        mapMember.DestinationMember,
                        dst.Name);
                    diagnostics.Add(diagnostic);
                    continue;
                }

                // A [MapMember] onto a member generated code cannot assign leaves that member unmapped.
                if (!properties.CanFill(dstProp))
                {
                    var diagnostic = DiagnosticInfo.Create(
                        DiagnosticDescriptors.UnmappedDestinationProperty,
                        mapMember.Location,
                        dstProp.Name,
                        dst.Name,
                        src.Name);
                    diagnostics.Add(diagnostic);
                    continue;
                }

                if (PropertyAssignment.Build(
                        srcProp, dstProp, (src, dst), knownPairs, config.FindNullSubstitute(src, dst, dstProp.Name)) is null)
                {
                    var diagnostic = DiagnosticInfo.Create(
                        DiagnosticDescriptors.MapMemberTypeIncompatible,
                        mapMember.Location,
                        srcProp.Name,
                        src.Name,
                        srcProp.Type.ToDisplayString(),
                        dstProp.Name,
                        dst.Name,
                        dstProp.Type.ToDisplayString());

                    diagnostics.Add(diagnostic);
                }
            }
        }

        /// <summary>Reports DM002 for an unresolved [GenerateMap] type; returns the (src, dst) pair, or null.</summary>
        public static (INamedTypeSymbol Src, INamedTypeSymbol Dst)? ResolveAndValidateTypes(
            List<DiagnosticInfo> diagnostics,
            AttributeData attr,
            Location attributeLocation)
        {
            if (attr.ConstructorArguments.Length != 2)
                return null;

            var srcType = attr.ConstructorArguments[0].Value as INamedTypeSymbol;
            var dstType = attr.ConstructorArguments[1].Value as INamedTypeSymbol;

            bool srcInvalid = srcType is null || IsErrorType(srcType);
            bool dstInvalid = dstType is null || IsErrorType(dstType);

            if (srcInvalid)
            {
                var diag = DiagnosticInfo.Create(
                    DiagnosticDescriptors.TypeNotFound,
                    attributeLocation,
                    "source (first argument)");
                diagnostics.Add(diag);
            }

            if (dstInvalid)
            {
                var diag = DiagnosticInfo.Create(
                    DiagnosticDescriptors.TypeNotFound,
                    attributeLocation,
                    "destination (second argument)");
                diagnostics.Add(diag);
            }

            if (srcInvalid || dstInvalid)
                return null;

            return (srcType!, dstType!);
        }

        private static bool IsErrorType(INamedTypeSymbol type)
        {
            return type.TypeKind == TypeKind.Error;
        }
    }
}
