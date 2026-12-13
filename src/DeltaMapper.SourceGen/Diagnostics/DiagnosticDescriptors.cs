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
            description: "A property name supplied to [IgnoreMember], [NullSubstitute], or [MapMember] could not be matched " +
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
    }
}
