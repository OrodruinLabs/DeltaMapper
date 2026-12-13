using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis;

namespace DeltaMapper.SourceGen.Diagnostics
{
    /// <summary>Analyzes a [GenerateMap] attribute and reports DM001 to DM004; the generator reports DM005.</summary>
    internal static class MappingAnalyzer
    {
        /// <summary>Reports DM001 for each unmatched, non-ignored writable destination property.</summary>
        /// <remarks>A source property matches by name and type; [IgnoreMember] and [MapMember] suppress it.</remarks>
        public static void ReportUnmappedProperties(
            SourceProductionContext context,
            MappableProperties properties,
            INamedTypeSymbol src,
            INamedTypeSymbol dst,
            IReadOnlyList<(INamedTypeSymbol Src, INamedTypeSymbol Dst)> knownPairs,
            Location attributeLocation,
            AttributeConfig config)
        {
            var srcReadableProps = properties.GetReadable(src);

            foreach (var dstProp in properties.GetWritable(dst))
            {
                // DM001 covers the destination's own members, as in 1.2.0; inherited ones are still mapped.
                if (!SymbolEqualityComparer.Default.Equals(dstProp.ContainingType, dst))
                    continue;

                if (MappableProperties.IsMarkedIgnored(dstProp) || config.IsIgnored(src, dst, dstProp.Name))
                    continue;

                var sourceName = config.SourceMemberFor(src, dst, dstProp.Name);
                var sourceProp = MappableProperties.FindByName(srcReadableProps, sourceName);

                // A [MapMember] from an existing source property is DM004's to judge; a typo yields DM003 and DM001.
                if (sourceProp is not null && config.FindMapMember(src, dst, dstProp.Name) is not null)
                    continue;

                bool hasMatch = properties.CanFill(dstProp) &&
                    sourceProp is { } srcProp &&
                    PropertyAssignment.Build(srcProp, dstProp, knownPairs, config.FindNullSubstitute(src, dst, dstProp.Name)) is not null;

                if (!hasMatch)
                {
                    var diagnostic = Diagnostic.Create(
                        DiagnosticDescriptors.UnmappedDestinationProperty,
                        attributeLocation,
                        dstProp.Name,
                        dst.Name,
                        src.Name);

                    context.ReportDiagnostic(diagnostic);
                }
            }
        }

        /// <summary>Reports DM003 for [IgnoreMember] or [NullSubstitute] member missing from the destination.</summary>
        public static void ReportInvalidIgnoreMembers(
            SourceProductionContext context,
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
                    var diagnostic = Diagnostic.Create(
                        DiagnosticDescriptors.IgnoreMemberPropertyNotFound,
                        ignore.Location,
                        ignore.TargetMember,
                        dst.Name);

                    context.ReportDiagnostic(diagnostic);
                }
            }

            foreach (var nullSub in config.NullSubstitutes)
            {
                if (!nullSub.IsForPair(src, dst))
                    continue;

                if (MappableProperties.FindByName(dstProps, nullSub.TargetMember) is null)
                {
                    var diagnostic = Diagnostic.Create(
                        DiagnosticDescriptors.IgnoreMemberPropertyNotFound,
                        nullSub.Location,
                        nullSub.TargetMember,
                        dst.Name);

                    context.ReportDiagnostic(diagnostic);
                }
            }
        }

        /// <summary>Reports DM004 for each [MapMember] whose source and destination property types differ.</summary>
        public static void ReportIncompatibleMapMembers(
            SourceProductionContext context,
            MappableProperties properties,
            INamedTypeSymbol src,
            INamedTypeSymbol dst,
            IReadOnlyList<(INamedTypeSymbol Src, INamedTypeSymbol Dst)> knownPairs,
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
                    var diagnostic = Diagnostic.Create(
                        DiagnosticDescriptors.IgnoreMemberPropertyNotFound,
                        mapMember.Location,
                        mapMember.SourceMember,
                        src.Name);
                    context.ReportDiagnostic(diagnostic);
                    continue;
                }

                // Report DM003 when the destination property doesn't exist
                if (dstProp is null)
                {
                    var diagnostic = Diagnostic.Create(
                        DiagnosticDescriptors.IgnoreMemberPropertyNotFound,
                        mapMember.Location,
                        mapMember.DestinationMember,
                        dst.Name);
                    context.ReportDiagnostic(diagnostic);
                    continue;
                }

                // A [MapMember] onto a member generated code cannot assign leaves that member unmapped.
                if (!properties.CanFill(dstProp))
                {
                    var diagnostic = Diagnostic.Create(
                        DiagnosticDescriptors.UnmappedDestinationProperty,
                        mapMember.Location,
                        dstProp.Name,
                        dst.Name,
                        src.Name);
                    context.ReportDiagnostic(diagnostic);
                    continue;
                }

                if (PropertyAssignment.Build(
                        srcProp, dstProp, knownPairs, config.FindNullSubstitute(src, dst, dstProp.Name)) is null)
                {
                    var diagnostic = Diagnostic.Create(
                        DiagnosticDescriptors.MapMemberTypeIncompatible,
                        mapMember.Location,
                        srcProp.Name,
                        src.Name,
                        srcProp.Type.ToDisplayString(),
                        dstProp.Name,
                        dst.Name,
                        dstProp.Type.ToDisplayString());

                    context.ReportDiagnostic(diagnostic);
                }
            }
        }

        /// <summary>Reports DM002 for an unresolved [GenerateMap] type; returns the (src, dst) pair, or null.</summary>
        public static (INamedTypeSymbol Src, INamedTypeSymbol Dst)? ResolveAndValidateTypes(
            SourceProductionContext context,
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
                var diag = Diagnostic.Create(
                    DiagnosticDescriptors.TypeNotFound,
                    attributeLocation,
                    "source (first argument)");
                context.ReportDiagnostic(diag);
            }

            if (dstInvalid)
            {
                var diag = Diagnostic.Create(
                    DiagnosticDescriptors.TypeNotFound,
                    attributeLocation,
                    "destination (second argument)");
                context.ReportDiagnostic(diag);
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
