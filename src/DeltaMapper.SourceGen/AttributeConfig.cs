using Microsoft.CodeAnalysis;
using System;
using System.Collections.Generic;
using System.Linq;

namespace DeltaMapper.SourceGen
{
    /// <summary>Aggregates all companion attribute configs parsed from a profile class.</summary>
    internal sealed class AttributeConfig
    {
        public List<IgnoreMemberConfig> Ignores { get; } = new List<IgnoreMemberConfig>();
        public List<NullSubstituteConfig> NullSubstitutes { get; } = new List<NullSubstituteConfig>();
        public List<MapMemberConfig> MapMembers { get; } = new List<MapMemberConfig>();
        public List<SkipNullSourceMembersConfig> SkipNullSourceMembers { get; } = new List<SkipNullSourceMembersConfig>();

        /// <summary>The first [NullSubstitute] for the member of the (src, dst) pair, or null.</summary>
        public NullSubstituteConfig? FindNullSubstitute(INamedTypeSymbol src, INamedTypeSymbol dst, string memberName)
            => NullSubstitutes.FirstOrDefault(c => c.Targets(src, dst, memberName));

        /// <summary>True when an [IgnoreMember] skips the member for the (src, dst) pair.</summary>
        public bool IsIgnored(INamedTypeSymbol src, INamedTypeSymbol dst, string memberName)
            => Ignores.Any(c => c.Targets(src, dst, memberName));

        /// <summary>The first [MapMember] for the destination member of the (src, dst) pair, or null.</summary>
        public MapMemberConfig? FindMapMember(INamedTypeSymbol src, INamedTypeSymbol dst, string destinationMember)
            => MapMembers.FirstOrDefault(c => c.Targets(src, dst, destinationMember));

        /// <summary>True when a [SkipNullSourceMembers] covers the (src, dst) pair.</summary>
        public bool SkipsNullSources(INamedTypeSymbol src, INamedTypeSymbol dst)
            => SkipNullSourceMembers.Any(c => c.IsForPair(src, dst));

        /// <summary>True when a [SkipNullSourceMembers] of the pair lets the member take a null.</summary>
        public bool AllowsNull(INamedTypeSymbol src, INamedTypeSymbol dst, string memberName)
            => SkipNullSourceMembers.Any(c => c.IsForPair(src, dst) && c.Allows(memberName));

        /// <summary>The source member a destination member reads: its [MapMember] one, else its own name.</summary>
        public string SourceMemberFor(INamedTypeSymbol src, INamedTypeSymbol dst, string destinationMember)
            => FindMapMember(src, dst, destinationMember)?.SourceMember ?? destinationMember;
    }

    /// <summary>A companion attribute aimed at a (source type, destination type) pair.</summary>
    internal abstract class PairConfig
    {
        public INamedTypeSymbol SourceType { get; }
        public INamedTypeSymbol DestinationType { get; }
        public Location Location { get; }

        protected PairConfig(INamedTypeSymbol sourceType, INamedTypeSymbol destinationType, Location location)
        {
            SourceType = sourceType;
            DestinationType = destinationType;
            Location = location;
        }

        /// <summary>True when the attribute belongs to the (src, dst) pair.</summary>
        public bool IsForPair(INamedTypeSymbol src, INamedTypeSymbol dst)
            => SymbolEqualityComparer.Default.Equals(SourceType, src)
               && SymbolEqualityComparer.Default.Equals(DestinationType, dst);
    }

    /// <summary>A companion attribute aimed at one member of a (source type, destination type) pair.</summary>
    internal abstract class MemberConfig : PairConfig
    {
        /// <summary>The name of the destination member the attribute is aimed at.</summary>
        public string TargetMember { get; }

        protected MemberConfig(
            INamedTypeSymbol sourceType,
            INamedTypeSymbol destinationType,
            string targetMember,
            Location location)
            : base(sourceType, destinationType, location)
        {
            TargetMember = targetMember;
        }

        /// <summary>True when the attribute is aimed at <paramref name="memberName"/> (any case) of the pair.</summary>
        public bool Targets(INamedTypeSymbol src, INamedTypeSymbol dst, string memberName)
            => IsForPair(src, dst) && string.Equals(TargetMember, memberName, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Parsed data from one <c>[IgnoreMember(sourceType, destinationType, memberName)]</c>.</summary>
    internal sealed class IgnoreMemberConfig : MemberConfig
    {
        public IgnoreMemberConfig(
            INamedTypeSymbol sourceType,
            INamedTypeSymbol destinationType,
            string memberName,
            Location location)
            : base(sourceType, destinationType, memberName, location)
        {
        }
    }

    /// <summary>Parsed data from one <c>[NullSubstitute(sourceType, destinationType, memberName, value)]</c>.</summary>
    internal sealed class NullSubstituteConfig : MemberConfig
    {
        public object? Value { get; }

        /// <summary>The type the attribute's constant is written as: its enum's underlying type for an enum.</summary>
        public ITypeSymbol? ValueType { get; }

        /// <summary>The enum type of an enum constant; null for any other constant.</summary>
        public INamedTypeSymbol? EnumType { get; }

        public NullSubstituteConfig(
            INamedTypeSymbol sourceType,
            INamedTypeSymbol destinationType,
            string memberName,
            object? value,
            ITypeSymbol? valueType,
            INamedTypeSymbol? enumType,
            Location location)
            : base(sourceType, destinationType, memberName, location)
        {
            Value = value;
            ValueType = valueType;
            EnumType = enumType;
        }
    }

    /// <summary>Parsed data from one <c>[MapMember]</c>: its types, destinationMember and sourceMember.</summary>
    internal sealed class MapMemberConfig : MemberConfig
    {
        public string DestinationMember => TargetMember;
        public string SourceMember { get; }

        public MapMemberConfig(
            INamedTypeSymbol sourceType,
            INamedTypeSymbol destinationType,
            string destinationMember,
            string sourceMember,
            Location location)
            : base(sourceType, destinationType, destinationMember, location)
        {
            SourceMember = sourceMember;
        }
    }

    /// <summary>Parsed data from one <c>[SkipNullSourceMembers]</c>: its types and AllowNull.</summary>
    internal sealed class SkipNullSourceMembersConfig : PairConfig
    {
        /// <summary>The destination members that still take a null source value.</summary>
        public IReadOnlyList<string> AllowNull { get; }

        public SkipNullSourceMembersConfig(
            INamedTypeSymbol sourceType,
            INamedTypeSymbol destinationType,
            IReadOnlyList<string> allowNull,
            Location location)
            : base(sourceType, destinationType, location)
        {
            AllowNull = allowNull;
        }

        /// <summary>True when the member (any case) takes a null source value.</summary>
        public bool Allows(string memberName)
            => AllowNull.Any(name => string.Equals(name, memberName, StringComparison.OrdinalIgnoreCase));
    }
}
