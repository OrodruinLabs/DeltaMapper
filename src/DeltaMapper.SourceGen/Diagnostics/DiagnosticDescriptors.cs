using Microsoft.CodeAnalysis;

namespace DeltaMapper.SourceGen.Diagnostics
{
    internal static class DiagnosticDescriptors
    {
        // DM001 — Unmapped Destination Property (Warning)
        public static readonly DiagnosticDescriptor UnmappedDestinationProperty = new DiagnosticDescriptor(
            id: "DM001",
            title: "Unmapped destination property",
            messageFormat: "Destination property '{0}' on '{1}' is not mapped from '{2}': no matching source property can be read, or the generated map cannot assign it. Add a manual mapping or mark it with [Ignore].",
            category: "DeltaMapper",
            defaultSeverity: DiagnosticSeverity.Warning,
            isEnabledByDefault: true,
            description: "A writable destination property is not populated by the generated mapping: no readable source property " +
                         "matches it by name and type, or generated code cannot assign it.");

        // DM002 — Type Not Found (Error)
        public static readonly DiagnosticDescriptor TypeNotFound = new DiagnosticDescriptor(
            id: "DM002",
            title: "Type not found",
            messageFormat: "Type argument {0} in [GenerateMap] could not be resolved to a named type. Verify the type exists and is accessible.",
            category: "DeltaMapper",
            defaultSeverity: DiagnosticSeverity.Error,
            isEnabledByDefault: true,
            description: "A typeof() expression in [GenerateMap] could not be resolved to an INamedTypeSymbol. " +
                         "No mapping code will be generated for this attribute.");

        // DM003 — Attribute Property Not Found (Warning)
        public static readonly DiagnosticDescriptor IgnoreMemberPropertyNotFound = new DiagnosticDescriptor(
            id: "DM003",
            title: "Attribute references non-existent property",
            messageFormat: "Property '{0}' does not exist on type '{1}'. The attribute has no effect and is likely a typo.",
            category: "DeltaMapper",
            defaultSeverity: DiagnosticSeverity.Warning,
            isEnabledByDefault: true,
            description: "A property name supplied to [IgnoreMember], [NullSubstitute], [MapMember] or AllowNull of [SkipNullSourceMembers] could not be matched " +
                         "to any property on the referenced type. The attribute has no effect and is likely a typo.");

        // DM004 — MapMember Type Incompatible (Warning)
        public static readonly DiagnosticDescriptor MapMemberTypeIncompatible = new DiagnosticDescriptor(
            id: "DM004",
            title: "MapMember type incompatible",
            messageFormat: "[MapMember] source property '{0}' on '{1}' has type '{2}' which is not compatible with destination property '{3}' on '{4}' (type '{5}')",
            category: "DeltaMapper",
            defaultSeverity: DiagnosticSeverity.Warning,
            isEnabledByDefault: true,
            description: "The source and destination properties named in [MapMember] have types that cannot be assigned " +
                         "to each other without an explicit conversion. The property will be skipped in the generated mapping.");

        // DM005 — Destination cannot be constructed (Error)
        public static readonly DiagnosticDescriptor DestinationNotConstructible = new DiagnosticDescriptor(
            id: "DM005",
            title: "Destination cannot be constructed by generated code",
            messageFormat: "'{0}' cannot be built by generated code, so the pair {1} -> {0} is not generated: {2}. Remove this pair's [GenerateMap] attribute and map the pair with CreateMap, which builds it through a constructor.",
            category: "DeltaMapper",
            defaultSeverity: DiagnosticSeverity.Error,
            isEnabledByDefault: true,
            description: "Generated code builds the destination with a constructor callable without arguments and an object initializer. " +
                         "A destination that is not a value type and has no such constructor the profile class can call, or has " +
                         "several that compete for the call (a positional record, a private or protected parameterless constructor, " +
                         "two constructors whose parameters are all optional, or an abstract class) gets no generated mapping. " +
                         "Neither does one with a required member the initializer leaves unset, such as a required field, or an " +
                         "unmatched or ignored required property, unless the constructor is marked [SetsRequiredMembers].");

        // DM006 — Non-public member mapped by generated code only (Warning, off by default)
        public static readonly DiagnosticDescriptor NonPublicMember = new DiagnosticDescriptor(
            id: "DM006",
            title: "Generated code maps a non-public property the runtime mapper ignores",
            messageFormat: "{0} property '{1}' on '{2}' is not public: the generated map reads or writes it, but the runtime mapper ignores it",
            category: "DeltaMapper",
            defaultSeverity: DiagnosticSeverity.Warning,
            isEnabledByDefault: false,
            description: "Generated code runs inside the profile class, so it maps internal properties. The runtime mapper only sees " +
                         "public ones, so the same pair maps fewer members without the generator.");

        // DM007 — [MapMember] onto an init-only member (Warning, off by default)
        public static readonly DiagnosticDescriptor MapMemberOntoInitOnly = new DiagnosticDescriptor(
            id: "DM007",
            title: "[MapMember] targets an init-only property",
            messageFormat: "[MapMember] maps '{2}' onto init-only property '{0}' of '{1}': the generated map sets it on a new '{1}' but leaves it unchanged on an existing one",
            category: "DeltaMapper",
            defaultSeverity: DiagnosticSeverity.Warning,
            isEnabledByDefault: false,
            description: "An init-only property can only be set by an object initializer. Generated code sets it when it builds the " +
                         "destination and skips it when it maps onto an existing destination.");

        // DM008 — Several [MapMember] on one member, or sources that differ only in case (Warning, off by default)
        public static readonly DiagnosticDescriptor AmbiguousMemberSource = new DiagnosticDescriptor(
            id: "DM008",
            title: "Generated code picks one of several candidate source members",
            messageFormat: "Destination property '{0}' on '{1}': {2}",
            category: "DeltaMapper",
            defaultSeverity: DiagnosticSeverity.Warning,
            isEnabledByDefault: false,
            description: "Only the first [MapMember] of a destination property applies, and a source name that matches several " +
                         "properties by case-insensitive name reads the first one declared, which can differ from the one written.");

        // DM009 — Unmapped inherited destination property (Warning, off by default)
        public static readonly DiagnosticDescriptor UnmappedInheritedProperty = new DiagnosticDescriptor(
            id: "DM009",
            title: "Unmapped inherited destination property",
            messageFormat: "Inherited destination property '{0}' on '{1}', declared on '{3}', is not mapped from '{2}': no matching source property can be read, or the generated map cannot assign it",
            category: "DeltaMapper",
            defaultSeverity: DiagnosticSeverity.Warning,
            isEnabledByDefault: false,
            description: "DM001 covers the destination's own properties. This is the same check for the ones it inherits from a base type.");

        // DM010 — [SkipNullSourceMembers] on a destination filled only by its initializer (Error)
        public static readonly DiagnosticDescriptor SkipNullOnInitializerOnlyDestination = new DiagnosticDescriptor(
            id: "DM010",
            title: "[SkipNullSourceMembers] on a destination filled only by its initializer",
            messageFormat: "[SkipNullSourceMembers] cannot apply to '{1}' mapped from '{0}': only an object initializer fills '{1}', so mapping onto an existing '{1}' builds a new one and keeps none of its values. Give '{1}' a settable property, or remove the attribute.",
            category: "DeltaMapper",
            defaultSeverity: DiagnosticSeverity.Error,
            isEnabledByDefault: true,
            description: "A destination with an init-only member and no setter generated code can call is built new by every " +
                         "map, including a map onto an existing instance. A null source member then has no old value to keep.");
    }
}
