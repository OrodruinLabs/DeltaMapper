using System.Text;
using DeltaMapper.SourceGen.Tests.Helpers;
using FluentAssertions;
using Xunit;

namespace DeltaMapper.SourceGen.Tests;

/// <summary>A generated map converts an enum member into another enum type as runtime Map does.</summary>
public class GeneratedEnumConversionTests
{
    /// <summary>One pair of one member: its two types and the [NullSubstitute] constant, if any.</summary>
    private sealed record Row(string Name, string SourceType, string DestinationType, string? Substitute = null);

    private static readonly Row[] Rows =
    [
        new("Plain", "Color", "Shade"),
        new("PlainNullableSource", "Color?", "Shade"),
        new("PlainNullableBoth", "Color?", "Shade?"),
        new("PlainOtherNames", "Color", "Hue"),
        new("PlainOtherUnderlying", "Color", "ByteShade"),
        new("Row1", "Color", "Shade", "Shade.Green"),
        new("Row2", "Color?", "Shade", "Shade.Green"),
        new("Row3", "Color", "Shade?", "Shade.Green"),
        new("Row4", "Color?", "Shade?", "Shade.Green"),
        new("Row5", "Color", "Hue", "Hue.Navy"),
        new("Row6", "Color?", "Hue", "Hue.Navy"),
        new("Row7", "Color", "Hue?", "Hue.Navy"),
        new("Row8", "Color?", "Hue?", "Hue.Navy"),
        new("NullSubstituteIntoNullable", "Color?", "Shade?", "null"),
        new("NullSubstituteIntoEnum", "Color?", "Hue", "null"),
        new("SourceTypedSubstitute", "Color?", "Shade?", "Color.Blue"),
        new("MemberTypedOtherUnderlying", "Color?", "ByteShade", "ByteShade.Green"),
        new("SourceTypedOtherUnderlying", "Color?", "ByteShade", "Color.Blue"),
        new("FlagsPlain", "Perm", "Access"),
        new("FlagsNullable", "Perm?", "Access?"),
        new("MemberTypedOtherUnderlyingNonNullableSource", "Color", "ByteShade", "ByteShade.Green"),
        new("MemberTypedOtherUnderlyingBothNullable", "Color?", "ByteShade?", "ByteShade.Green"),
        new("NumberSubstituteIntoEnum", "Color?", "Shade", "1"),
        new("FlagsSubstituteIntoEnum", "Perm?", "Access", "Access.Read"),
        new("FlagsSubstituteIntoNullable", "Perm?", "Access?", "Access.Read"),
        new("FlagsIntoPlainEnum", "Perm", "Level"),
        new("FlagsSameMembers", "Mode", "ModeDto"),
        new("FlagsOnlyNoneMissing", "Mode", "ModeNoNone"),
        new("FlagsOfLong", "Wide", "WideDto"),
        new("FlagsOfSignedByte", "Signed", "SignedDto"),
        new("TwoNamesOneValue", "Twin", "TwinDto"),
        new("ObsoleteSource", "Retiring", "Current"),
        new("ObsoleteDestination", "Current", "Retiring"),
        new("ObsoleteFlags", "Rights", "RightsDto"),
        new("ObsoleteSourceType", "Aged", "Current"),
        new("ObsoleteDestinationType", "Current", "Aged"),
    ];

    private static string Declarations => """
        public enum Color { Red, Green, Blue }
        public enum Shade { Blue, Green, Red }
        public enum Hue { Crimson, Lime, Navy }
        public enum ByteShade : byte { Blue, Green, Red }
        [System.Flags] public enum Perm { None = 0, Read = 1, Write = 2, Execute = 4, ReadWrite = 3, All = 7, Special = 8 }
        [System.Flags] public enum Access { None = 0, Read = 1, Write = 2, Execute = 4 }
        public enum Level { None, Read, Write }
        [System.Flags] public enum Mode { None = 0, Read = 1, Write = 2 }
        [System.Flags] public enum ModeDto { None = 0, Read = 1, Write = 2 }
        [System.Flags] public enum ModeNoNone { Read = 1, Write = 2 }
        [System.Flags] public enum Wide : long { None = 0, Low = 1, High = 1L << 40 }
        [System.Flags] public enum WideDto : long { None = 0, Low = 1, High = 1L << 40 }
        [System.Flags] public enum Signed : sbyte { None = 0, A = 1, B = 2, Everything = -1 }
        [System.Flags] public enum SignedDto : sbyte { None = 0, A = 1, B = 2 }
        public enum Twin { One = 1, Uno = 1, Two = 2 }
        public enum TwinDto { One = 10, Uno = 20, Two = 30 }
        public enum Retiring { Low, [Obsolete("use Low")] Legacy, [Obsolete("gone", true)] Gone }
        public enum Current { Low, Legacy, Gone }
        [System.Flags] public enum Rights { None = 0, Read = 1, Write = 2, [Obsolete("gone", true)] ReadWrite = 3 }
        [System.Flags] public enum RightsDto { None = 0, Read = 1, Write = 2 }
        [Obsolete("retired")] public enum Aged { Low, High }
        """;

    private static readonly string Source = BuildSource();

    private static string BuildSource()
    {
        var text = new StringBuilder();
        text.AppendLine("#nullable enable\nusing System;\nusing DeltaMapper;\n\nnamespace MyApp\n{");
        text.AppendLine(Declarations);
        foreach (var row in Rows)
        {
            text.AppendLine($"public class {row.Name}Src {{ public {row.SourceType} Tint {{ get; set; }} }}");
            text.AppendLine($"public class {row.Name}Dst {{ public {row.DestinationType} Tint {{ get; set; }} }}");
        }

        foreach (var row in Rows)
            text.AppendLine($"[GenerateMap(typeof({row.Name}Src), typeof({row.Name}Dst))]");
        foreach (var row in Rows.Where(row => row.Substitute is not null))
            text.AppendLine($"[NullSubstitute(typeof({row.Name}Src), typeof({row.Name}Dst), \"Tint\", {row.Substitute})]");

        text.AppendLine("public partial class P { }");
        // One profile and one mapper per row: runtime Map keeps a route array per mapper that doubles at each new pair.
        foreach (var row in Rows)
        {
            var forMember = row.Substitute is null ? "" : $".ForMember(d => d.Tint, o => o.NullSubstitute({row.Substitute}))";
            text.AppendLine($"public class {row.Name}Profile : Profile {{ public {row.Name}Profile() {{ CreateMap<{row.Name}Src, {row.Name}Dst>(){forMember}; }} }}");
        }

        text.AppendLine("public static class Probe {");
        text.AppendLine("private static T? ParseNullable<T>(string value) where T : struct, Enum => value == \"null\" ? null : Enum.Parse<T>(value);");
        text.AppendLine("private static string Show(Func<object?> map)");
        text.AppendLine("{ try { var result = map(); return result is null ? \"null\" : $\"{result.GetType().Name}.{result}\"; }");
        text.AppendLine("  catch (Exception failure) { return $\"{failure.GetType().Name}: {failure.Message}\"; } }");
        text.AppendLine(Dispatch("Generated", row => $"P.Map{row.Name}SrcTo{row.Name}Dst(source)"));
        text.AppendLine(Dispatch("Runtime", row => $"MapperConfiguration.Create(c => c.AddProfile<{row.Name}Profile>()).CreateMapper().Map<{row.Name}Src, {row.Name}Dst>(source)"));
        text.AppendLine("} }");
        return text.ToString();
    }

    private static string Dispatch(string method, Func<Row, string> map)
    {
        var cases = Rows.Select(row =>
        {
            var type = row.SourceType.TrimEnd('?');
            var tint = row.SourceType.EndsWith('?') ? $"ParseNullable<{type}>(value)" : $"Enum.Parse<{type}>(value)";
            return $"case \"{row.Name}\": {{ var source = new {row.Name}Src {{ Tint = {tint} }}; return Show(() => {map(row)}.Tint); }}";
        });
        return $"public static string {method}(string row, string value) {{ switch (row) {{ {string.Join("\n", cases)}\n"
            + "default: throw new ArgumentException(row); } }";
    }

    private static readonly Lazy<System.Reflection.Assembly> Compiled = new(() => GeneratorTestHelper.CompileAndLoad(Source));

    private static (string Generated, string Runtime) Outcomes(string row, string value)
    {
        var assembly = Compiled.Value;
        return (assembly.Call<string>("MyApp.Probe", "Generated", row, value),
            assembly.Call<string>("MyApp.Probe", "Runtime", row, value));
    }

    private const string Failure = "DeltaMapperException";

    [Theory]
    [InlineData("Plain", "Green", "Shade.Green")]
    [InlineData("Plain", "Blue", "Shade.Blue")]
    [InlineData("PlainNullableSource", "Blue", "Shade.Blue")]
    [InlineData("PlainNullableSource", "null", Failure)]
    [InlineData("PlainNullableBoth", "Blue", "Shade.Blue")]
    [InlineData("PlainNullableBoth", "null", "null")]
    [InlineData("PlainOtherNames", "Blue", Failure)]
    [InlineData("PlainOtherUnderlying", "Green", "ByteShade.Green")]
    public void AMemberWithoutASubstituteConvertsByName(string row, string value, string expected)
    {
        var (generated, runtime) = Outcomes(row, value);

        runtime.Should().StartWith(expected);
        generated.Should().Be(runtime);
    }

    [Theory]
    [InlineData("Row1", "Green", "Shade.Green")]
    [InlineData("Row1", "Blue", "Shade.Red")]
    [InlineData("Row2", "Blue", "Shade.Red")]
    [InlineData("Row2", "null", "Shade.Green")]
    [InlineData("Row3", "Blue", "Shade.Red")]
    [InlineData("Row4", "Blue", "Shade.Blue")]
    [InlineData("Row4", "Red", "Shade.Red")]
    [InlineData("Row4", "null", "Shade.Green")]
    [InlineData("Row5", "Green", "Hue.Lime")]
    [InlineData("Row5", "Blue", "Hue.Navy")]
    [InlineData("Row6", "Blue", "Hue.Navy")]
    [InlineData("Row6", "null", "Hue.Navy")]
    [InlineData("Row7", "Green", "Hue.Lime")]
    [InlineData("Row8", "Green", Failure)]
    [InlineData("Row8", "Blue", Failure)]
    [InlineData("Row8", "null", "Hue.Navy")]
    public void ANullSubstituteMemberConvertsAsTheRulingTableSays(string row, string value, string expected)
    {
        var (generated, runtime) = Outcomes(row, value);

        runtime.Should().StartWith(expected);
        generated.Should().Be(runtime);
    }

    [Theory]
    [InlineData("NullSubstituteIntoNullable", "Blue", "Shade.Red")]
    [InlineData("NullSubstituteIntoNullable", "null", "null")]
    [InlineData("NullSubstituteIntoEnum", "Blue", "Hue.Navy")]
    [InlineData("NullSubstituteIntoEnum", "null", "Hue.Crimson")]
    [InlineData("SourceTypedSubstitute", "Red", "Shade.Blue")]
    [InlineData("SourceTypedSubstitute", "null", "Shade.Red")]
    [InlineData("MemberTypedOtherUnderlying", "Blue", "ByteShade.Blue")]
    [InlineData("MemberTypedOtherUnderlying", "null", "ByteShade.Green")]
    [InlineData("SourceTypedOtherUnderlying", "Blue", "ByteShade.Red")]
    [InlineData("SourceTypedOtherUnderlying", "null", "ByteShade.Red")]
    [InlineData("MemberTypedOtherUnderlyingNonNullableSource", "Blue", "ByteShade.Red")]
    [InlineData("MemberTypedOtherUnderlyingNonNullableSource", "Red", "ByteShade.Blue")]
    [InlineData("MemberTypedOtherUnderlyingNonNullableSource", "Green", "ByteShade.Green")]
    [InlineData("MemberTypedOtherUnderlyingBothNullable", "Blue", "ByteShade.Blue")]
    [InlineData("MemberTypedOtherUnderlyingBothNullable", "Green", "ByteShade.Green")]
    [InlineData("MemberTypedOtherUnderlyingBothNullable", "null", "ByteShade.Green")]
    [InlineData("NumberSubstituteIntoEnum", "Blue", "Shade.Red")]
    [InlineData("NumberSubstituteIntoEnum", "null", "Shade.Green")]
    public void ASubstituteOfAnotherTypeKeepsTheNumberAsReleasedMapDoes(string row, string value, string expected)
    {
        var (generated, runtime) = Outcomes(row, value);

        runtime.Should().StartWith(expected);
        generated.Should().Be(runtime);
    }

    [Theory]
    [InlineData("FlagsPlain", "Read", "Access.Read")]
    [InlineData("FlagsPlain", "None", "Access.None")]
    [InlineData("FlagsPlain", "Read, Execute", "Access.Read, Execute")]
    [InlineData("FlagsPlain", "All", "Access.Read, Write, Execute")]
    [InlineData("FlagsPlain", "ReadWrite", "Access.Read, Write")]
    [InlineData("FlagsPlain", "Special", Failure)]
    [InlineData("FlagsPlain", "Read, Special", Failure)]
    [InlineData("FlagsPlain", "16", Failure)]
    [InlineData("FlagsPlain", "Write, Execute", "Access.Write, Execute")]
    [InlineData("FlagsNullable", "Write", "Access.Write")]
    [InlineData("FlagsNullable", "null", "null")]
    [InlineData("FlagsSubstituteIntoEnum", "Write", "Access.Write")]
    [InlineData("FlagsSubstituteIntoEnum", "null", "Access.Read")]
    [InlineData("FlagsSubstituteIntoNullable", "Write", "Access.Write")]
    [InlineData("FlagsSubstituteIntoNullable", "null", "Access.Read")]
    [InlineData("FlagsIntoPlainEnum", "Write", "Level.Write")]
    [InlineData("FlagsIntoPlainEnum", "Read, Write", "Level.3")]
    [InlineData("FlagsIntoPlainEnum", "Execute", Failure)]
    [InlineData("FlagsSameMembers", "None", "ModeDto.None")]
    [InlineData("FlagsSameMembers", "Read, Write", "ModeDto.Read, Write")]
    [InlineData("FlagsSameMembers", "4", Failure)]
    [InlineData("FlagsOnlyNoneMissing", "None", Failure)]
    [InlineData("FlagsOnlyNoneMissing", "Read, Write", "ModeNoNone.Read, Write")]
    [InlineData("FlagsOfLong", "High", "WideDto.High")]
    [InlineData("FlagsOfLong", "Low, High", "WideDto.Low, High")]
    [InlineData("FlagsOfLong", "2", Failure)]
    [InlineData("FlagsOfSignedByte", "A, B", "SignedDto.A, B")]
    [InlineData("FlagsOfSignedByte", "Everything", Failure)]
    [InlineData("FlagsOfSignedByte", "-4", Failure)]
    [InlineData("ObsoleteFlags", "ReadWrite", "RightsDto.Read, Write")]
    [InlineData("ObsoleteFlags", "Read", "RightsDto.Read")]
    public void AFlagsValueConvertsByTheNamesOfItsParts(string row, string value, string expected)
    {
        var (generated, runtime) = Outcomes(row, value);

        runtime.Should().StartWith(expected);
        generated.Should().Be(runtime);
    }

    [Theory]
    [InlineData("ObsoleteSource", "Low", "Current.Low")]
    [InlineData("ObsoleteSource", "Legacy", "Current.Legacy")]
    [InlineData("ObsoleteSource", "Gone", "Current.Gone")]
    [InlineData("ObsoleteDestination", "Legacy", "Retiring.Legacy")]
    [InlineData("ObsoleteDestination", "Gone", "Retiring.Gone")]
    [InlineData("ObsoleteSourceType", "Low", "Current.Low")]
    [InlineData("ObsoleteDestinationType", "Low", "Aged.Low")]
    public void AnObsoleteMemberOrTypeOfEitherEnumConvertsByNameWithoutAWarning(string row, string value, string expected)
    {
        var (generated, runtime) = Outcomes(row, value);

        runtime.Should().StartWith(expected);
        generated.Should().Be(runtime);
    }

    // Enum.GetName does not say which of two names for one value it returns, so only the generator's choice is pinned.
    [Fact]
    public void TwoNamesForOneValueConvertAsTheFirstDeclaredName()
        => Outcomes("TwoNamesOneValue", "Uno").Generated.Should().Be("TwinDto.One");

    [Theory]
    [InlineData("Plain", "7")]
    [InlineData("Row4", "7")]
    public void AValueWithoutAnEnumNameFailsAsMapDoes(string row, string value)
    {
        var (generated, runtime) = Outcomes(row, value);

        runtime.Should().StartWith(Failure);
        generated.Should().Be(runtime);
    }

    [Fact]
    public void TheConversionMethodsCompileWithoutAWarning()
    {
        var (_, output) = GeneratorTestHelper.RunGeneratorWithCompilation(Source);

        var warnings = output.GetDiagnostics()
            .Where(d => d.IsInGeneratedCode() && d.Severity >= Microsoft.CodeAnalysis.DiagnosticSeverity.Warning)
            .Select(d => d.ToString());

        string.Join("\n", warnings).Should().BeEmpty();
    }

    [Fact]
    public void NoEnumMemberOfTheTableIsReportedAsUnmapped()
        => GeneratorTestHelper.Dm001Messages(Source).Should().BeEmpty();

    // Runtime Map throws InvalidCastException for a number constant into a nullable enum or another underlying type.
    [Theory]
    [InlineData("Shade?", "1")]
    [InlineData("Shade", "1L")]
    public void ANumberConstantRuntimeCannotAssignStaysUnmapped(string destinationType, string constant)
    {
        var source = $$"""
            using DeltaMapper;
            namespace MyApp
            {
                public enum Color { Red, Green }
                public enum Shade { Green, Red }
                public class Src { public Color? Tint { get; set; } }
                public class Dst { public {{destinationType}} Tint { get; set; } }

                [GenerateMap(typeof(Src), typeof(Dst))]
                [NullSubstitute(typeof(Src), typeof(Dst), "Tint", {{constant}})]
                public partial class P { }
            }
            """;

        GeneratorTestHelper.Dm001Messages(source).Should().ContainSingle(message => message.Contains("'Tint'"));
        GeneratorTestHelper.CompileAndLoad(source);
    }
}
