using DeltaMapper.SourceGen.AttributeSources;
using DeltaMapper.SourceGen.Diagnostics;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;

namespace DeltaMapper.SourceGen
{
    /// <summary>Incremental source generator that emits mapping code for <c>[GenerateMap]</c> profiles.</summary>
    [Generator]
    public sealed class MapperGenerator : IIncrementalGenerator
    {
        private const string NoCallableConstructor = "it has no constructor the profile class can call without arguments, or has several that compete for that call";

        public void Initialize(IncrementalGeneratorInitializationContext context)
        {
            // 1. Register the attribute source texts
            context.RegisterPostInitializationOutput(ctx =>
                ctx.AddSource(GenerateMapAttributeSource.HintName, GenerateMapAttributeSource.Source));
            context.RegisterPostInitializationOutput(ctx =>
                ctx.AddSource(IgnoreMemberAttributeSource.HintName, IgnoreMemberAttributeSource.Source));
            context.RegisterPostInitializationOutput(ctx =>
                ctx.AddSource(NullSubstituteAttributeSource.HintName, NullSubstituteAttributeSource.Source));
            context.RegisterPostInitializationOutput(ctx =>
                ctx.AddSource(MapMemberAttributeSource.HintName, MapMemberAttributeSource.Source));

            // 2. Create syntax provider that filters for classes with [GenerateMap]
            var classDeclarations = context.SyntaxProvider
                .ForAttributeWithMetadataName(
                    GenerateMapAttributeSource.AttributeName,
                    predicate: static (node, _) => node is ClassDeclarationSyntax,
                    transform: static (ctx, _) => GetMappingInfo(ctx))
                .Where(static m => m is not null);

            // 3. Register source output
            context.RegisterSourceOutput(classDeclarations.Collect(),
                static (spc, infos) => Execute(spc, infos));
        }

        private static MappingInfo? GetMappingInfo(GeneratorAttributeSyntaxContext context)
        {
            // Extract the class symbol
            var classSymbol = context.TargetSymbol as INamedTypeSymbol;
            if (classSymbol is null) return null;

            // Verify the class has the 'partial' modifier — generated methods require it
            var classDecl = context.TargetNode as ClassDeclarationSyntax;
            if (classDecl is null) return null;
            bool isPartial = false;
            foreach (var modifier in classDecl.Modifiers)
            {
                if (modifier.IsKind(Microsoft.CodeAnalysis.CSharp.SyntaxKind.PartialKeyword))
                {
                    isPartial = true;
                    break;
                }
            }
            if (!isPartial) return null;

            // Extract the [GenerateMap] attributes, keeping the raw AttributeData and syntax location for diagnostics.
            var rawAttributes = new List<(AttributeData Data, Location Location)>();

            foreach (var attr in classSymbol.GetAttributes())
            {
                if (attr.AttributeClass?.ToDisplayString() != GenerateMapAttributeSource.AttributeName)
                    continue;

                // Resolve syntax location for the attribute node (best-effort)
                var attrLocation = attr.ApplicationSyntaxReference is not null
                    ? Location.Create(
                        attr.ApplicationSyntaxReference.SyntaxTree,
                        attr.ApplicationSyntaxReference.Span)
                    : context.TargetNode.GetLocation();

                rawAttributes.Add((attr, attrLocation));
            }

            if (rawAttributes.Count == 0) return null;

            if (!IsFirstAttributedDeclaration(rawAttributes, classDecl)) return null;

            // Parse companion attributes: [IgnoreMember], [NullSubstitute], [MapMember]
            var config = new AttributeConfig();

            foreach (var attr in classSymbol.GetAttributes())
            {
                var attrFullName = attr.AttributeClass?.ToDisplayString();

                // Resolve attribute location (best-effort)
                var attrLoc = attr.ApplicationSyntaxReference is not null
                    ? Location.Create(
                        attr.ApplicationSyntaxReference.SyntaxTree,
                        attr.ApplicationSyntaxReference.Span)
                    : context.TargetNode.GetLocation();

                var args = attr.ConstructorArguments;

                if (attrFullName == IgnoreMemberAttributeSource.AttributeName)
                {
                    // IgnoreMemberAttribute(Type sourceType, Type destinationType, string memberName)
                    if (args.Length == 3
                        && args[0].Value is INamedTypeSymbol ignoreSrc
                        && args[1].Value is INamedTypeSymbol ignoreDst
                        && args[2].Value is string ignoreMember)
                    {
                        config.Ignores.Add(new IgnoreMemberConfig(ignoreSrc, ignoreDst, ignoreMember, attrLoc));
                    }
                }
                else if (attrFullName == NullSubstituteAttributeSource.AttributeName)
                {
                    // NullSubstituteAttribute(Type sourceType, Type destinationType, string memberName, object value)
                    if (args.Length == 4
                        && args[0].Value is INamedTypeSymbol nullSrc
                        && args[1].Value is INamedTypeSymbol nullDst
                        && args[2].Value is string nullMember)
                    {
                        var nullValue = ConstantOrNull(args[3]);
                        config.NullSubstitutes.Add(
                            new NullSubstituteConfig(nullSrc, nullDst, nullMember, nullValue, UnderlyingType(args[3]), attrLoc));
                    }
                }
                else if (attrFullName == MapMemberAttributeSource.AttributeName)
                {
                    // MapMemberAttribute(sourceType, destinationType, destinationMember, sourceMember)
                    if (args.Length == 4
                        && args[0].Value is INamedTypeSymbol mapSrc
                        && args[1].Value is INamedTypeSymbol mapDst
                        && args[2].Value is string dstMember
                        && args[3].Value is string srcMember)
                    {
                        config.MapMembers.Add(new MapMemberConfig(mapSrc, mapDst, dstMember, srcMember, attrLoc));
                    }
                }
            }

            return new MappingInfo(classSymbol, rawAttributes, config, context.SemanticModel.Compilation);
        }

        /// <summary>The argument's constant, or null for an array or a type, which are no substitute.</summary>
        private static object? ConstantOrNull(TypedConstant argument)
            => argument.Kind == TypedConstantKind.Primitive || argument.Kind == TypedConstantKind.Enum
                ? argument.Value
                : null;

        /// <summary>The argument's constant type; for an enum constant, the enum's underlying type.</summary>
        private static ITypeSymbol? UnderlyingType(TypedConstant argument)
            => argument.Type is INamedTypeSymbol { TypeKind: TypeKind.Enum } enumType
                ? enumType.EnumUnderlyingType
                : argument.Type;

        /// <summary>True when the declaration holds the profile's first [GenerateMap]; only it emits.</summary>
        /// <remarks>Every partial declaration reads all attributes, so a second emitter repeats hint names.</remarks>
        private static bool IsFirstAttributedDeclaration(
            List<(AttributeData Data, Location Location)> rawAttributes,
            ClassDeclarationSyntax classDecl)
        {
            // A source attribute has a reference; without one, no declaration emits rather than all of them.
            var firstReference = rawAttributes[0].Data.ApplicationSyntaxReference;
            return firstReference is not null
                && firstReference.SyntaxTree == classDecl.SyntaxTree
                && classDecl.Span.Contains(firstReference.Span);
        }

        /// <summary>Plans every profile first, so one rule can name the files of all of them.</summary>
        private static void Execute(SourceProductionContext context, ImmutableArray<MappingInfo?> infos)
        {
            var plans = infos
                .OfType<MappingInfo>()
                .Select(info => Analyze(context, info))
                .OfType<ProfilePlan>()
                .ToList();
            var hintNames = HintNames.Resolve(plans.Select(plan => (plan.Info.ProfileClass, plan.Pairs)));

            foreach (var plan in plans)
                Emit(context, plan, hintNames[plan.Info.ProfileClass]);
        }

        /// <summary>Reports the profile's diagnostics and keeps its pairs; null when no pair is left to emit.</summary>
        private static ProfilePlan? Analyze(SourceProductionContext context, MappingInfo info)
        {
            var properties = new MappableProperties(info.Compilation, info.ProfileClass);

            // DM002 and DM005 drop a pair; each candidate is listed once, before the required members are judged.
            var candidates = new List<(INamedTypeSymbol Src, INamedTypeSymbol Dst, Location Location)>();
            var candidatePairs = new List<(INamedTypeSymbol Src, INamedTypeSymbol Dst)>();

            foreach (var (attr, location) in info.RawAttributes)
            {
                var pair = MappingAnalyzer.ResolveAndValidateTypes(context, attr, location);
                if (pair is null || PropertyAssignment.HasPair(candidatePairs, pair.Value.Src, pair.Value.Dst)) continue;

                if (!properties.CanConstruct(pair.Value.Dst))
                {
                    ReportNotConstructible(context, location, pair.Value, NoCallableConstructor);
                    continue;
                }

                candidatePairs.Add((pair.Value.Src, pair.Value.Dst));
                candidates.Add((pair.Value.Src, pair.Value.Dst, location));
            }

            var validMappings = KeepBuildablePairs(context, properties, candidates, info.Config);
            var pairs = new ProfilePairs(validMappings.Select(mapping => (mapping.Src, mapping.Dst)).ToList());

            // DM001, DM003 and DM004 cover kept pairs only; a dropped one already has DM002 or DM005.
            foreach (var (src, dst, location) in validMappings)
            {
                MappingAnalyzer.ReportUnmappedProperties(context, properties, src, dst, pairs, location, info.Config);
                MappingAnalyzer.ReportInvalidIgnoreMembers(context, properties, src, dst, info.Config);
                MappingAnalyzer.ReportIncompatibleMapMembers(context, properties, src, dst, pairs, info.Config);
            }

            return validMappings.Count == 0 ? null : new ProfilePlan(info, properties, pairs);
        }

        /// <summary>Drops pairs whose required members stay unset, repeating until the kept pairs are stable.</summary>
        /// <remarks>Nested members read the kept pairs, so dropping one pair can leave its parent unset too.</remarks>
        private static List<(INamedTypeSymbol Src, INamedTypeSymbol Dst, Location Location)> KeepBuildablePairs(
            SourceProductionContext context,
            MappableProperties properties,
            List<(INamedTypeSymbol Src, INamedTypeSymbol Dst, Location Location)> candidates,
            AttributeConfig config)
        {
            var kept = candidates;
            while (true)
            {
                var keptPairs = new ProfilePairs(kept.Select(pair => (pair.Src, pair.Dst)).ToList());
                var unsetByPair = kept
                    .Select(pair => (Pair: pair, Unset: EmitHelper.UnsetRequiredMembers(properties, pair.Src, pair.Dst, keptPairs, config)))
                    .Where(judged => judged.Unset.Count > 0)
                    .ToList();
                if (unsetByPair.Count == 0)
                    return kept;

                foreach (var (pair, unset) in unsetByPair)
                    ReportNotConstructible(context, pair.Location, (pair.Src, pair.Dst), UnsetRequiredMembersReason(unset));

                kept = kept.Except(unsetByPair.Select(judged => judged.Pair)).ToList();
            }
        }

        private static string UnsetRequiredMembersReason(IReadOnlyList<string> unsetMembers)
            => "its required members " + string.Join(", ", unsetMembers) +
               " are not set by generated code, and its constructor is not marked [SetsRequiredMembers]";

        private static void ReportNotConstructible(
            SourceProductionContext context,
            Location location,
            (INamedTypeSymbol Src, INamedTypeSymbol Dst) pair,
            string reason)
            => context.ReportDiagnostic(Diagnostic.Create(
                DiagnosticDescriptors.DestinationNotConstructible, location, pair.Dst.Name, pair.Src.Name, reason));

        private static void Emit(SourceProductionContext context, ProfilePlan plan, HintNames hintNames)
        {
            var info = plan.Info;

            // Emit one map-method file and one factory file per (src, dst) pair.
            foreach (var (src, dst) in plan.Pairs)
            {
                var source = EmitHelper.EmitMapMethod(info.ProfileClass, plan.Properties, src, dst, plan.Pairs, info.Config);
                context.AddSource(hintNames.Map(src, dst), source);

                var factorySource = EmitHelper.EmitFactoryMethod(info.ProfileClass, plan.Properties, src, dst, plan.Pairs, info.Config);
                context.AddSource(hintNames.Factory(src, dst), factorySource);
            }

            // Emit one ModuleInitializer file per profile class (covers all pairs)
            var initSource = EmitHelper.EmitModuleInitializer(info.ProfileClass, plan.Pairs);
            context.AddSource(hintNames.ModuleInitializer, initSource);
        }
    }

    internal sealed class ProfilePlan
    {
        public MappingInfo Info { get; }
        public MappableProperties Properties { get; }
        public ProfilePairs Pairs { get; }

        public ProfilePlan(MappingInfo info, MappableProperties properties, ProfilePairs pairs)
        {
            Info = info;
            Properties = properties;
            Pairs = pairs;
        }
    }

    internal sealed class MappingInfo
    {
        public INamedTypeSymbol ProfileClass { get; }
        public List<(AttributeData Data, Location Location)> RawAttributes { get; }
        public AttributeConfig Config { get; }
        public Compilation Compilation { get; }

        public MappingInfo(
            INamedTypeSymbol profileClass,
            List<(AttributeData Data, Location Location)> rawAttributes,
            AttributeConfig config,
            Compilation compilation)
        {
            ProfileClass = profileClass;
            RawAttributes = rawAttributes;
            Config = config;
            Compilation = compilation;
        }
    }
}
