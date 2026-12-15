using DeltaMapper.SourceGen.AttributeSources;
using DeltaMapper.SourceGen.Diagnostics;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Threading;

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
            context.RegisterPostInitializationOutput(ctx =>
                ctx.AddSource(SkipNullSourceMembersAttributeSource.HintName, SkipNullSourceMembersAttributeSource.Source));

            // 2. Analyze and emit each profile where its symbols are live; only text and diagnostics leave
            var profileOutputs = context.SyntaxProvider
                .ForAttributeWithMetadataName(
                    GenerateMapAttributeSource.AttributeName,
                    predicate: static (node, _) => node is ClassDeclarationSyntax,
                    transform: static (ctx, cancellationToken) => BuildProfileOutput(ctx, cancellationToken))
                .WithTrackingName(TrackingNames.ProfileOutput);

            // 3. Report each profile's diagnostics, and add the files of all profiles under names unique across them
            var diagnostics = profileOutputs
                .Select(static (output, _) => output.Diagnostics)
                .WithTrackingName(TrackingNames.Diagnostics);
            context.RegisterSourceOutput(diagnostics, static (spc, profileDiagnostics) => ReportDiagnostics(spc, profileDiagnostics));

            var generatedSources = profileOutputs
                .Select(static (output, _) => output.Stems)
                .Collect()
                .WithTrackingName(TrackingNames.GeneratedSources);
            context.RegisterSourceOutput(generatedSources, static (spc, profiles) => AddSources(spc, profiles));
        }

        private static ProfileOutput BuildProfileOutput(GeneratorAttributeSyntaxContext context, CancellationToken cancellationToken)
        {
            var info = GetMappingInfo(context);
            if (info is null) return ProfileOutput.None;

            var diagnostics = new List<DiagnosticInfo>();
            var plan = Analyze(diagnostics, info, cancellationToken);
            var stems = plan is null ? new List<GeneratedStem>() : Emit(plan, cancellationToken);
            return new ProfileOutput(new EquatableArray<GeneratedStem>(stems), new EquatableArray<DiagnosticInfo>(diagnostics));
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

            // Parse companion attributes: [IgnoreMember], [NullSubstitute], [MapMember], [SkipNullSourceMembers]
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
                    // NullSubstituteAttribute(Type sourceType, Type destinationType, string memberName, object? value)
                    if (args.Length == 4
                        && args[0].Value is INamedTypeSymbol nullSrc
                        && args[1].Value is INamedTypeSymbol nullDst
                        && args[2].Value is string nullMember)
                    {
                        var nullValue = ConstantOrNull(args[3]);
                        config.NullSubstitutes.Add(
                            new NullSubstituteConfig(
                                nullSrc, nullDst, nullMember, nullValue, UnderlyingType(args[3]), EnumTypeOf(args[3]), attrLoc));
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
                else if (attrFullName == SkipNullSourceMembersAttributeSource.AttributeName)
                {
                    // SkipNullSourceMembersAttribute(Type sourceType, Type destinationType) { AllowNull = ... }
                    if (args.Length == 2
                        && args[0].Value is INamedTypeSymbol skipSrc
                        && args[1].Value is INamedTypeSymbol skipDst)
                    {
                        config.SkipNullSourceMembers.Add(
                            new SkipNullSourceMembersConfig(skipSrc, skipDst, AllowNullNames(attr), attrLoc));
                    }
                }
            }

            return new MappingInfo(classSymbol, rawAttributes, config, context.SemanticModel.Compilation);
        }

        /// <summary>The names in the attribute's AllowNull argument; none when it is not given.</summary>
        private static List<string> AllowNullNames(AttributeData attribute)
            => attribute.NamedArguments
                .Where(named => named.Key == SkipNullSourceMembersAttributeSource.AllowNullName
                    && named.Value.Kind == TypedConstantKind.Array)
                .SelectMany(named => named.Value.Values)
                .Select(name => name.Value as string)
                .OfType<string>()
                .ToList();

        /// <summary>The argument's constant, or null for an array or a type, which are no substitute.</summary>
        private static object? ConstantOrNull(TypedConstant argument)
            => argument.Kind == TypedConstantKind.Primitive || argument.Kind == TypedConstantKind.Enum
                ? argument.Value
                : null;

        /// <summary>The enum type of an enum constant argument; null for any other argument.</summary>
        private static INamedTypeSymbol? EnumTypeOf(TypedConstant argument)
            => argument.Type is INamedTypeSymbol { TypeKind: TypeKind.Enum } enumType ? enumType : null;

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

        private static void ReportDiagnostics(SourceProductionContext context, EquatableArray<DiagnosticInfo> diagnostics)
        {
            foreach (var diagnostic in diagnostics)
                context.ReportDiagnostic(diagnostic.ToDiagnostic());
        }

        /// <summary>Adds every profile's sources, so one rule can name the files of all of them.</summary>
        private static void AddSources(SourceProductionContext context, ImmutableArray<EquatableArray<GeneratedStem>> profiles)
        {
            var stems = profiles.SelectMany(profileStems => profileStems).ToList();
            foreach (var (hintName, text) in HintNames.Resolve(stems))
                context.AddSource(hintName, text);
        }

        /// <summary>Collects the profile's diagnostics and keeps its pairs; null when none is left to emit.</summary>
        private static ProfilePlan? Analyze(List<DiagnosticInfo> diagnostics, MappingInfo info, CancellationToken cancellationToken)
        {
            var properties = new MappableProperties(info.Compilation, info.ProfileClass);

            // DM002 and DM005 drop a pair; each candidate is listed once, before the required members are judged.
            var candidates = new List<(INamedTypeSymbol Src, INamedTypeSymbol Dst, Location Location)>();
            var candidatePairs = new List<(INamedTypeSymbol Src, INamedTypeSymbol Dst)>();

            foreach (var (attr, location) in info.RawAttributes)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var pair = MappingAnalyzer.ResolveAndValidateTypes(diagnostics, attr, location);
                if (pair is null || PropertyAssignment.HasPair(candidatePairs, pair.Value.Src, pair.Value.Dst)) continue;

                if (!properties.CanConstruct(pair.Value.Dst))
                {
                    ReportNotConstructible(diagnostics, location, pair.Value, NoCallableConstructor);
                    continue;
                }

                candidatePairs.Add((pair.Value.Src, pair.Value.Dst));
                candidates.Add((pair.Value.Src, pair.Value.Dst, location));
            }

            var validMappings = KeepBuildablePairs(diagnostics, properties, candidates, info.Config, cancellationToken);
            var pairs = new ProfilePairs(validMappings.Select(mapping => (mapping.Src, mapping.Dst)).ToList());

            // DM001, DM003, DM004, DM010 and the opt-in DM006 to DM009 cover kept pairs; DM002 or DM005 drops one.
            foreach (var (src, dst, location) in validMappings)
            {
                cancellationToken.ThrowIfCancellationRequested();
                MappingAnalyzer.ReportUnmappedProperties(diagnostics, properties, src, dst, pairs, location, info.Config);
                MappingAnalyzer.ReportInvalidIgnoreMembers(diagnostics, properties, src, dst, info.Config);
                MappingAnalyzer.ReportSkipNullOnInitializerOnlyDestination(diagnostics, properties, src, dst, info.Config);
                MappingAnalyzer.ReportIncompatibleMapMembers(diagnostics, properties, src, dst, pairs, info.Config);
                ReportOptInDiagnostics(diagnostics, properties, src, dst, pairs, location, info.Config);
            }

            return validMappings.Count == 0 ? null : new ProfilePlan(info, properties, pairs);
        }

        /// <summary>Reports DM006 to DM008 for the members the pair maps; DM009 comes with DM001.</summary>
        private static void ReportOptInDiagnostics(
            List<DiagnosticInfo> diagnostics,
            MappableProperties properties,
            INamedTypeSymbol src,
            INamedTypeSymbol dst,
            ProfilePairs pairs,
            Location location,
            AttributeConfig config)
        {
            var members = EmitHelper.MembersOf(properties, src, dst, pairs, config);
            new MappedMemberAnalyzer(diagnostics, properties, src, dst, members, config, location).Report();
        }

        /// <summary>Drops pairs whose required members stay unset, repeating until the kept pairs are stable.</summary>
        /// <remarks>Nested members read the kept pairs, so dropping one pair can leave its parent unset too.</remarks>
        private static List<(INamedTypeSymbol Src, INamedTypeSymbol Dst, Location Location)> KeepBuildablePairs(
            List<DiagnosticInfo> diagnostics,
            MappableProperties properties,
            List<(INamedTypeSymbol Src, INamedTypeSymbol Dst, Location Location)> candidates,
            AttributeConfig config,
            CancellationToken cancellationToken)
        {
            var kept = candidates;
            while (true)
            {
                var keptPairs = new ProfilePairs(kept.Select(pair => (pair.Src, pair.Dst)).ToList());
                var unsetByPair = new List<((INamedTypeSymbol Src, INamedTypeSymbol Dst, Location Location) Pair, IReadOnlyList<string> Unset)>();
                foreach (var pair in kept)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    var unset = EmitHelper.UnsetRequiredMembers(properties, pair.Src, pair.Dst, keptPairs, config);
                    if (unset.Count > 0)
                        unsetByPair.Add((pair, unset));
                }

                if (unsetByPair.Count == 0)
                    return kept;

                foreach (var (pair, unset) in unsetByPair)
                    ReportNotConstructible(diagnostics, pair.Location, (pair.Src, pair.Dst), UnsetRequiredMembersReason(unset));

                kept = kept.Except(unsetByPair.Select(judged => judged.Pair)).ToList();
            }
        }

        private static string UnsetRequiredMembersReason(IReadOnlyList<string> unsetMembers)
            => "its required members " + string.Join(", ", unsetMembers) +
               " are not set by generated code, and its constructor is not marked [SetsRequiredMembers]";

        private static void ReportNotConstructible(
            List<DiagnosticInfo> diagnostics,
            Location location,
            (INamedTypeSymbol Src, INamedTypeSymbol Dst) pair,
            string reason)
            => diagnostics.Add(DiagnosticInfo.Create(
                DiagnosticDescriptors.DestinationNotConstructible, location, pair.Dst.Name, pair.Src.Name, reason));

        private static List<GeneratedStem> Emit(ProfilePlan plan, CancellationToken cancellationToken)
        {
            var info = plan.Info;
            var stems = new List<GeneratedStem>();

            // Each pair's members are resolved once; the cycle edges and both emitters read that one list.
            var members = plan.Pairs
                .Select(pair => EmitHelper.MembersOf(plan.Properties, pair.Src, pair.Dst, plan.Pairs, info.Config))
                .ToList();
            var pairsOnCycles = PairCycles.Find(plan.Pairs, members.Select(EmitHelper.ChildPairs).ToList());

            // Emit one map-method file and one factory file per (src, dst) pair.
            for (var position = 0; position < plan.Pairs.Count; position++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var (src, dst) = plan.Pairs[position];
                var checksStack = pairsOnCycles.Contains(position);
                var mapSource = EmitHelper.EmitMapMethod(
                    info.ProfileClass, plan.Properties, src, dst, plan.Pairs, members[position], checksStack);
                var factorySource = EmitHelper.EmitFactoryMethod(
                    info.ProfileClass, plan.Properties, src, dst, plan.Pairs, members[position], checksStack);
                stems.Add(new GeneratedStem(
                    HintNames.PairKey(info.ProfileClass, src, dst),
                    HintNames.PairStem(info.ProfileClass, src, dst),
                    new EquatableArray<GeneratedSource>(new[]
                    {
                        new GeneratedSource(HintNames.NoSuffix, mapSource),
                        new GeneratedSource(HintNames.FactorySuffix, factorySource),
                    })));
            }

            // Emit one ModuleInitializer file per profile class (covers all pairs)
            var initSource = EmitHelper.EmitModuleInitializer(info.ProfileClass, plan.Pairs);
            stems.Add(new GeneratedStem(
                HintNames.ModuleInitializerKey(info.ProfileClass),
                HintNames.ModuleInitializerStem(info.ProfileClass),
                new EquatableArray<GeneratedSource>(new[] { new GeneratedSource(HintNames.NoSuffix, initSource) })));
            return stems;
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
