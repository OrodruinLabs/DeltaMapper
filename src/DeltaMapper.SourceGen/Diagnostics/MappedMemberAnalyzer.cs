using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis;

namespace DeltaMapper.SourceGen.Diagnostics
{
    /// <summary>Reports the opt-in DM006 to DM008 for one pair, where the output differs from the profile.</summary>
    /// <remarks>Each rule reads the members the emitter resolved, so it fires only for a member the map sets.</remarks>
    internal sealed class MappedMemberAnalyzer
    {
        private readonly List<DiagnosticInfo> _diagnostics;
        private readonly MappableProperties _properties;
        private readonly INamedTypeSymbol _src;
        private readonly INamedTypeSymbol _dst;
        private readonly AttributeConfig _config;
        private readonly Location _pairLocation;
        private readonly IReadOnlyList<IPropertySymbol> _sourceProperties;
        private readonly List<MappedMember> _mapped = new List<MappedMember>();

        public MappedMemberAnalyzer(
            List<DiagnosticInfo> diagnostics,
            MappableProperties properties,
            INamedTypeSymbol src,
            INamedTypeSymbol dst,
            ResolvedMembers members,
            AttributeConfig config,
            Location pairLocation)
        {
            _diagnostics = diagnostics;
            _properties = properties;
            _src = src;
            _dst = dst;
            _config = config;
            _pairLocation = pairLocation;
            _sourceProperties = properties.GetReadable(src);

            foreach (var member in members)
            {
                if (member.Copy.SourcePath is { } path)
                    _mapped.Add(new MappedMember(path, member.Destination));
            }
        }

        /// <summary>Reports DM006 to DM008 for the mapped members of the pair.</summary>
        public void Report()
        {
            ReportNonPublicMembers();
            ReportMapMembersOntoInitOnly();
            ReportAmbiguousSources();
        }

        /// <summary>Reports DM006 once for each mapped property that is not public, on each side of the map.</summary>
        /// <remarks>The runtime mapper uses public properties only; generated code reaches internal ones too.</remarks>
        private void ReportNonPublicMembers()
        {
            var reportedSources = new HashSet<IPropertySymbol>(SymbolEqualityComparer.Default);
            var reportedDestinations = new HashSet<IPropertySymbol>(SymbolEqualityComparer.Default);

            foreach (var member in _mapped)
            {
                foreach (var source in member.SourcePath)
                    ReportIfNonPublic(reportedSources, "Source", source);

                ReportIfNonPublic(reportedDestinations, "Destination", member.Destination);
            }
        }

        private void ReportIfNonPublic(HashSet<IPropertySymbol> reported, string role, IPropertySymbol property)
        {
            if (property.DeclaredAccessibility == Accessibility.Public || !reported.Add(property))
                return;

            _diagnostics.Add(DiagnosticInfo.Create(
                DiagnosticDescriptors.NonPublicMember, _pairLocation, role, property.Name, property.ContainingType.Name));
        }

        /// <summary>Reports DM007 for each [MapMember] that feeds a mapped init-only destination property.</summary>
        /// <remarks>Generated code sets it when it builds the destination, not on an existing one.</remarks>
        private void ReportMapMembersOntoInitOnly()
        {
            foreach (var member in _mapped)
            {
                if (_properties.CanAssign(member.Destination) ||
                    _config.FindMapMember(_src, _dst, member.Destination.Name) is not { } mapMember)
                    continue;

                _diagnostics.Add(DiagnosticInfo.Create(
                    DiagnosticDescriptors.MapMemberOntoInitOnly,
                    mapMember.Location,
                    member.Destination.Name,
                    _dst.Name,
                    member.Source.Name));
            }
        }

        /// <summary>Reports DM008 for a shadowed [MapMember] and for a source name that collides in case.</summary>
        private void ReportAmbiguousSources()
        {
            foreach (var member in _mapped)
            {
                ReportShadowedMapMembers(member.Destination);
                ReportCaseCollision(member);
            }
        }

        /// <summary>A property reads its first [MapMember]; a later one with another source has no effect.</summary>
        private void ReportShadowedMapMembers(IPropertySymbol destination)
        {
            var applied = _config.FindMapMember(_src, _dst, destination.Name);
            if (applied is null)
                return;

            foreach (var shadowed in _config.MapMembers.Where(m => m.Targets(_src, _dst, destination.Name) && m != applied))
            {
                if (string.Equals(shadowed.SourceMember, applied.SourceMember, StringComparison.OrdinalIgnoreCase))
                    continue;

                _diagnostics.Add(DiagnosticInfo.Create(
                    DiagnosticDescriptors.AmbiguousMemberSource,
                    shadowed.Location,
                    destination.Name,
                    _dst.Name,
                    $"[MapMember] from '{shadowed.SourceMember}' is ignored, because the first [MapMember] reads '{applied.SourceMember}'"));
            }
        }

        /// <summary>Generated code reads the first source property matching in any case, exact or not.</summary>
        private void ReportCaseCollision(MappedMember member)
        {
            var sourceName = _config.SourceMemberFor(_src, _dst, member.Destination.Name);
            var candidates = _sourceProperties.Count(p => string.Equals(p.Name, sourceName, StringComparison.OrdinalIgnoreCase));
            if (candidates < 2 || string.Equals(member.Source.Name, sourceName, StringComparison.Ordinal))
                return;

            _diagnostics.Add(DiagnosticInfo.Create(
                DiagnosticDescriptors.AmbiguousMemberSource,
                _config.FindMapMember(_src, _dst, member.Destination.Name)?.Location ?? _pairLocation,
                member.Destination.Name,
                _dst.Name,
                $"source '{sourceName}' matches several properties of '{_src.Name}' that differ only in case, and generated code reads '{member.Source.Name}'"));
        }

        /// <summary>A destination property the map sets, with the source property the emitter reads for it.</summary>
        private readonly struct MappedMember
        {
            public MappedMember(IReadOnlyList<IPropertySymbol> sourcePath, IPropertySymbol destination)
            {
                SourcePath = sourcePath;
                Destination = destination;
            }

            /// <summary>The source properties the emitter reads, outermost first.</summary>
            public IReadOnlyList<IPropertySymbol> SourcePath { get; }

            /// <summary>The source property whose value feeds the destination.</summary>
            public IPropertySymbol Source => SourcePath[SourcePath.Count - 1];

            public IPropertySymbol Destination { get; }
        }
    }
}
