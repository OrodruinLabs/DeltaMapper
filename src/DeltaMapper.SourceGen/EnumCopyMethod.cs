using System;
using System.Collections.Generic;
using System.Linq;
using DeltaMapper.Runtime;
using Microsoft.CodeAnalysis;

namespace DeltaMapper.SourceGen
{
    /// <summary>Lays out the private method that converts an enum member into another enum type.</summary>
    /// <remarks>The wording of both failures is the runtime's, from the shared MappingMessage.</remarks>
    internal static class EnumCopyMethod
    {
        private const string Indent = "    ";
        private const string EnumLocal = "named";
        private const string RemainingLocal = "remaining";
        private const string StrictLocal = "strict";
        private const string ResultLocal = "result";
        private const string NoMatch = "NoMatch()";
        private const string ObsoleteAttribute = "System.ObsoleteAttribute";
        private const string FlagsAttribute = "System.FlagsAttribute";
        private const string PragmaDisableObsolete = "#pragma warning disable CS0612, CS0618";
        private const string PragmaRestoreObsolete = "#pragma warning restore CS0612, CS0618";

        private static readonly SymbolDisplayFormat QualifiedFormat = SymbolDisplayFormat.FullyQualifiedFormat
            .WithMemberOptions(SymbolDisplayMemberOptions.IncludeContainingType);

        /// <summary>The lines of the method, inside a pragma when one of its enum types is obsolete.</summary>
        public static IReadOnlyList<string> Lines(EnumCopy copy)
        {
            var method = MethodLines(copy);
            if (!HasAttribute(copy.SourceEnum, ObsoleteAttribute) && !HasAttribute(copy.DestinationEnum, ObsoleteAttribute))
                return method;

            return new[] { PragmaDisableObsolete }.Concat(method).Append(PragmaRestoreObsolete).ToList();
        }

        private static List<string> MethodLines(EnumCopy copy)
        {
            var sourceNullable = ValueConversion.IsNullable(copy.SourceType);
            var value = sourceNullable ? EnumLocal : "value";
            var lines = new List<string>
            {
                $"private static {Qualified(copy.DestinationType)} {copy.MethodName}({Qualified(copy.SourceType)} value)",
                "{",
            };

            if (sourceNullable)
                lines.AddRange(NullSourceLines(copy));

            if (copy.ByNumber)
            {
                lines.Add($"{Indent}return unchecked(({Qualified(copy.DestinationEnum)}){value});");
            }
            else
            {
                var destination = MembersOf(copy.DestinationEnum).ToDictionary(field => field.Name);
                lines.AddRange(HasAttribute(copy.SourceEnum, FlagsAttribute) ? FlagsLines(copy, destination, value) : SwitchLines(copy, destination, value));
                lines.Add("");
                lines.Add($"{Indent}static global::DeltaMapper.DeltaMapperException NoMatch()");
                lines.Add($"{Indent}{Indent}=> new global::DeltaMapper.DeltaMapperException({NoMatchMessage(copy)});");
            }

            lines.Add("}");
            return lines;
        }

        private static IEnumerable<string> NullSourceLines(EnumCopy copy)
        {
            yield return $"{Indent}if (value is not {{ }} {EnumLocal})";
            yield return copy.NullSourceValue is { } nullValue
                ? $"{Indent}{Indent}return {nullValue};"
                : $"{Indent}{Indent}throw new global::DeltaMapper.DeltaMapperException({NullIntoNonNullableMessage(copy)});";
            yield return "";
        }

        // A non-Flags enum: each name the destination has maps to it, any other value does not match.
        private static IEnumerable<string> SwitchLines(EnumCopy copy, IReadOnlyDictionary<string, IFieldSymbol> destination, string value)
        {
            yield return $"{Indent}switch ({value})";
            yield return $"{Indent}{{";
            foreach (var line in MatchedCaseLines(copy, destination))
                yield return $"{Indent}{Indent}{line}";
            yield return $"{Indent}{Indent}default:";
            yield return $"{Indent}{Indent}{Indent}throw {NoMatch};";
            yield return $"{Indent}}}";
        }

        // A Flags enum: a defined name the destination has maps whole; any other value splits into its parts.
        private static IEnumerable<string> FlagsLines(EnumCopy copy, IReadOnlyDictionary<string, IFieldSymbol> destination, string value)
        {
            var strictRead = PartsWithoutName(copy, destination).Any();
            var matched = MatchedCaseLines(copy, destination).ToList();
            var exempt = strictRead ? DefinedWithoutName(copy, destination) : new List<IFieldSymbol>();

            if (strictRead)
                yield return $"{Indent}var {StrictLocal} = true;";

            if (matched.Count > 0 || exempt.Count > 0)
            {
                yield return $"{Indent}switch ({value})";
                yield return $"{Indent}{{";
                foreach (var line in matched)
                    yield return $"{Indent}{Indent}{line}";
                foreach (var member in exempt)
                    yield return $"{Indent}{Indent}case {Reference(member)}:";
                if (exempt.Count > 0)
                {
                    yield return $"{Indent}{Indent}{Indent}{StrictLocal} = false;";
                    yield return $"{Indent}{Indent}{Indent}break;";
                }

                yield return $"{Indent}}}";
                yield return "";
            }

            yield return $"{Indent}var {RemainingLocal} = unchecked((ulong){value});";
            yield return $"{Indent}if ({RemainingLocal} == 0)";
            yield return $"{Indent}{Indent}throw {NoMatch};";
            yield return "";
            yield return $"{Indent}var {ResultLocal} = default({Qualified(copy.DestinationEnum)});";
            foreach (var line in PartLines(copy, destination, strictRead))
                yield return $"{Indent}{line}";
            yield return $"{Indent}if ({RemainingLocal} != 0)";
            yield return $"{Indent}{Indent}throw {NoMatch};";
            yield return "";
            yield return $"{Indent}return {ResultLocal};";
        }

        // The non-zero source members the destination has no name for: the ones a strict split refuses.
        private static IEnumerable<IFieldSymbol> PartsWithoutName(EnumCopy copy, IReadOnlyDictionary<string, IFieldSymbol> destination)
            => MembersOf(copy.SourceEnum).Where(member => ValueOf(member) != 0 && !destination.ContainsKey(member.Name));

        // The defined non-zero values whose name the destination lacks: such a value splits leniently, not strictly.
        private static List<IFieldSymbol> DefinedWithoutName(EnumCopy copy, IReadOnlyDictionary<string, IFieldSymbol> destination)
            => DistinctDefinedValues(copy.SourceEnum)
                .Where(member => ValueOf(member) != 0 && !destination.ContainsKey(member.Name))
                .ToList();

        // One test per non-zero source member, highest value first, as the runtime splits a value.
        private static IEnumerable<string> PartLines(EnumCopy copy, IReadOnlyDictionary<string, IFieldSymbol> destination, bool strictRead)
        {
            var parts = MembersOf(copy.SourceEnum).Where(member => ValueOf(member) != 0).OrderByDescending(ValueOf);
            foreach (var member in parts)
            {
                var bit = Literal(member);
                var contains = $"({RemainingLocal} & {bit}) == {bit}";
                if (destination.TryGetValue(member.Name, out var target))
                {
                    yield return $"if ({contains})";
                    yield return "{";
                    yield return $"{Indent}{ResultLocal} |= {Reference(target)};";
                    yield return $"{Indent}{RemainingLocal} &= ~{bit};";
                    yield return "}";
                }
                else if (strictRead)
                {
                    yield return $"if ({StrictLocal} && {contains})";
                    yield return $"{Indent}throw {NoMatch};";
                }
            }
        }

        // The case labels of the defined values whose name the destination has, one per distinct value.
        private static IEnumerable<string> MatchedCaseLines(EnumCopy copy, IReadOnlyDictionary<string, IFieldSymbol> destination)
        {
            foreach (var member in DistinctDefinedValues(copy.SourceEnum))
            {
                if (destination.TryGetValue(member.Name, out var target))
                    yield return $"case {Reference(member)}: return {Reference(target)};";
            }
        }

        // The first declared name of each value, as the name the runtime finds for it.
        private static IEnumerable<IFieldSymbol> DistinctDefinedValues(INamedTypeSymbol enumType)
            => MembersOf(enumType).GroupBy(ValueOf).Select(group => group.First());

        private static IEnumerable<IFieldSymbol> MembersOf(INamedTypeSymbol enumType)
            => enumType.GetMembers().OfType<IFieldSymbol>().Where(field => field.HasConstantValue);

        // The value as the runtime orders it: a signed one sign-extended to 64 bits.
        private static ulong ValueOf(IFieldSymbol member)
            => member.ConstantValue switch
            {
                sbyte or short or int or long => unchecked((ulong)Convert.ToInt64(member.ConstantValue)),
                _ => Convert.ToUInt64(member.ConstantValue),
            };

        // A member as code names it; an obsolete one by value, so the build gets no CS0612, CS0618 or CS0619.
        private static string Reference(IFieldSymbol member)
            => HasAttribute(member, ObsoleteAttribute)
                ? $"unchecked(({Qualified(member.ContainingType)}){Literal(member)})"
                : Qualified(member);

        private static string Literal(IFieldSymbol member) => $"{ValueOf(member)}UL";

        private static bool HasAttribute(ISymbol symbol, string attributeName)
            => symbol.GetAttributes().Any(attribute => attribute.AttributeClass?.ToDisplayString() == attributeName);

        private static string Qualified(ISymbol symbol) => symbol.ToDisplayString(QualifiedFormat);

        private static string NoMatchMessage(EnumCopy copy)
            => EmitHelper.FormatConstantLiteral(
                MappingMessage.NoMatchingEnumName(copy.DestinationMember, copy.SourceEnum.Name, copy.DestinationEnum.Name));

        private static string NullIntoNonNullableMessage(EnumCopy copy)
            => EmitHelper.FormatConstantLiteral(
                MappingMessage.NullIntoNonNullableEnum(copy.DestinationMember, copy.DestinationEnum.Name));
    }
}
