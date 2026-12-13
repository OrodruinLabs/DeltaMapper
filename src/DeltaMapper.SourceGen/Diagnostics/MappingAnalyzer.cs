using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis;

namespace DeltaMapper.SourceGen.Diagnostics
{
    /// <summary>Analyzes a [GenerateMap] attribute and reports DM001 to DM004 diagnostics.</summary>
    internal static class MappingAnalyzer
    {
        // Attribute short names that mark a destination property as ignored
        private const string IgnoreAttributeShortName = "Ignore";
        private const string IgnoreAttributeAltName = "DeltaMapperIgnore";

        /// <summary>Reports DM001 for each unmatched, non-ignored writable destination property.</summary>
        /// <remarks>A source property matches by name and type; [IgnoreMember] and [MapMember] suppress it.</remarks>
        public static void ReportUnmappedProperties(
            SourceProductionContext context,
            MappableProperties properties,
            INamedTypeSymbol src,
            INamedTypeSymbol dst,
            Location attributeLocation,
            AttributeConfig config)
        {
            var srcReadableProps = properties.GetReadable(src);

            // Build suppressed set: properties covered by [IgnoreMember] or [MapMember]
            var suppressedNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (var ignore in config.Ignores)
            {
                if (SymbolEqualityComparer.Default.Equals(ignore.SourceType, src) &&
                    SymbolEqualityComparer.Default.Equals(ignore.DestinationType, dst))
                {
                    suppressedNames.Add(ignore.MemberName);
                }
            }

            foreach (var mapMember in config.MapMembers)
            {
                if (SymbolEqualityComparer.Default.Equals(mapMember.SourceType, src) &&
                    SymbolEqualityComparer.Default.Equals(mapMember.DestinationType, dst))
                {
                    // Suppress DM001 only when the source property exists; a typo yields DM003 and DM001 still shows.
                    bool srcExists = srcReadableProps.Any(p =>
                        string.Equals(p.Name, mapMember.SourceMember, StringComparison.OrdinalIgnoreCase));
                    if (srcExists)
                        suppressedNames.Add(mapMember.DestinationMember);
                }
            }

            foreach (var dstProp in properties.GetWritable(dst))
            {
                // DM001 covers the destination's own members, as in 1.2.0; inherited ones are still mapped.
                if (!SymbolEqualityComparer.Default.Equals(dstProp.ContainingType, dst))
                    continue;

                if (IsIgnored(dstProp))
                    continue;

                if (suppressedNames.Contains(dstProp.Name))
                    continue;

                bool hasMatch = !IsAssignmentRefused(properties, dstProp) && srcReadableProps.Any(srcProp =>
                    string.Equals(srcProp.Name, dstProp.Name, StringComparison.OrdinalIgnoreCase) &&
                    ValueConversion.IsAssignable(srcProp.Type, dstProp.Type));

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
            var dstPropNames = new HashSet<string>(
                properties.GetWritable(dst).Select(p => p.Name),
                StringComparer.OrdinalIgnoreCase);

            foreach (var ignore in config.Ignores)
            {
                if (!SymbolEqualityComparer.Default.Equals(ignore.SourceType, src) ||
                    !SymbolEqualityComparer.Default.Equals(ignore.DestinationType, dst))
                {
                    continue;
                }

                if (!dstPropNames.Contains(ignore.MemberName))
                {
                    var diagnostic = Diagnostic.Create(
                        DiagnosticDescriptors.IgnoreMemberPropertyNotFound,
                        ignore.Location,
                        ignore.MemberName,
                        dst.Name);

                    context.ReportDiagnostic(diagnostic);
                }
            }

            foreach (var nullSub in config.NullSubstitutes)
            {
                if (!SymbolEqualityComparer.Default.Equals(nullSub.SourceType, src) ||
                    !SymbolEqualityComparer.Default.Equals(nullSub.DestinationType, dst))
                {
                    continue;
                }

                if (!dstPropNames.Contains(nullSub.MemberName))
                {
                    var diagnostic = Diagnostic.Create(
                        DiagnosticDescriptors.IgnoreMemberPropertyNotFound,
                        nullSub.Location,
                        nullSub.MemberName,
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
            AttributeConfig config)
        {
            var srcProps = properties.GetReadable(src);
            var dstProps = properties.GetWritable(dst);

            foreach (var mapMember in config.MapMembers)
            {
                if (!SymbolEqualityComparer.Default.Equals(mapMember.SourceType, src) ||
                    !SymbolEqualityComparer.Default.Equals(mapMember.DestinationType, dst))
                {
                    continue;
                }

                var srcProp = srcProps.FirstOrDefault(p =>
                    string.Equals(p.Name, mapMember.SourceMember, StringComparison.OrdinalIgnoreCase));

                var dstProp = dstProps.FirstOrDefault(p =>
                    string.Equals(p.Name, mapMember.DestinationMember, StringComparison.OrdinalIgnoreCase));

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
                if (IsAssignmentRefused(properties, dstProp))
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

                if (!ValueConversion.IsAssignable(srcProp.Type, dstProp.Type))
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

        // ── helpers ──────────────────────────────────────────────────────────

        /// <summary>True when generated code cannot assign the property and DM001 says so.</summary>
        /// <remarks>An init-only property is skipped without a report, as in 1.2.0.</remarks>
        private static bool IsAssignmentRefused(MappableProperties properties, IPropertySymbol prop)
            => !properties.CanAssign(prop) && prop.SetMethod is not { IsInitOnly: true };

        private static bool IsIgnored(IPropertySymbol prop)
        {
            return prop.GetAttributes().Any(a =>
            {
                var name = a.AttributeClass?.Name ?? string.Empty;
                var fullName = a.AttributeClass?.ToDisplayString() ?? string.Empty;

                return name == IgnoreAttributeShortName ||
                       name == IgnoreAttributeAltName ||
                       name == IgnoreAttributeShortName + "Attribute" ||
                       name == IgnoreAttributeAltName + "Attribute" ||
                       fullName == "DeltaMapper.Ignore" ||
                       fullName == "DeltaMapper.DeltaMapperIgnore" ||
                       fullName == "DeltaMapper.IgnoreAttribute" ||
                       fullName == "DeltaMapper.DeltaMapperIgnoreAttribute";
            });
        }
    }
}
