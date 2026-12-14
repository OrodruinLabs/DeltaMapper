using System.Reflection;
using System.Text;
using DeltaMapper.SourceGen.Tests.Helpers;
using FluentAssertions;
using Microsoft.CodeAnalysis;
using Xunit;

namespace DeltaMapper.SourceGen.Tests;

/// <summary>A generated map fills a flattened member (InnerTotal from Inner.Total) as runtime Map does.</summary>
public class GeneratedFlatteningTests
{
    /// <summary>One source and its expected result, shown as the destination's members in name order.</summary>
    private sealed record Case(string Name, string Source, string Expected);

    /// <summary>One pair: declarations (<c>__</c> is the row name), cases, and the same configuration twice.</summary>
    private sealed record Row(string Name, string Declarations, Case[] Cases, string Attributes = "", string ForMember = "");

    private static readonly Row[] Rows =
    [
        new("Single", """
            public class __Customer { public string? Name { get; set; } }
            public class __Src { public __Customer? Customer { get; set; } }
            public class __Dst { public string? CustomerName { get; set; } }
            """,
        [
            new("Full", """new __Src { Customer = new __Customer { Name = "Ann" } }""", "CustomerName=Ann"),
            new("NullLeaf", "new __Src { Customer = new __Customer() }", "CustomerName=null"),
            new("NullIntermediate", "new __Src()", "CustomerName=null"),
        ]),
        new("Deep", """
            public class __Address { public string? City { get; set; } }
            public class __Customer { public __Address? Address { get; set; } }
            public class __Order { public __Customer? Customer { get; set; } }
            public class __Src { public __Order? Order { get; set; } }
            public class __Dst { public string? OrderCustomerAddressCity { get; set; } }
            """,
        [
            new("Full", """new __Src { Order = new __Order { Customer = new __Customer { Address = new __Address { City = "Lima" } } } }""", "OrderCustomerAddressCity=Lima"),
            new("NullAtDepth2", "new __Src { Order = new __Order() }", "OrderCustomerAddressCity=null"),
            new("NullAtDepth3", "new __Src { Order = new __Order { Customer = new __Customer() } }", "OrderCustomerAddressCity=null"),
            new("NullAtRoot", "new __Src()", "OrderCustomerAddressCity=null"),
        ]),
        new("ValueLeaf", """
            public class __Customer { public int Age { get; set; } }
            public class __Src { public __Customer? Customer { get; set; } }
            public class __Dst { public int CustomerAge { get; set; } = 99; }
            """,
        [
            new("Full", "new __Src { Customer = new __Customer { Age = 31 } }", "CustomerAge=31"),
            new("NullIntermediateKeepsTheMemberAsItIs", "new __Src()", "CustomerAge=99"),
        ]),
        new("NullableLeafIntoValue", """
            public class __Customer { public int? Age { get; set; } }
            public class __Src { public __Customer? Customer { get; set; } }
            public class __Dst { public int CustomerAge { get; set; } = 99; }
            """,
        [
            new("Full", "new __Src { Customer = new __Customer { Age = 31 } }", "CustomerAge=31"),
            new("NullLeaf", "new __Src { Customer = new __Customer() }", "CustomerAge=99"),
            new("NullIntermediate", "new __Src()", "CustomerAge=99"),
        ]),
        new("NullableLeafIntoNullable", """
            public class __Customer { public int? Age { get; set; } }
            public class __Src { public __Customer? Customer { get; set; } }
            public class __Dst { public int? CustomerAge { get; set; } = 99; }
            """,
        [
            new("Full", "new __Src { Customer = new __Customer { Age = 31 } }", "CustomerAge=31"),
            new("NullLeafAssignsNull", "new __Src { Customer = new __Customer() }", "CustomerAge=null"),
            new("NullIntermediateAssignsNull", "new __Src()", "CustomerAge=null"),
        ]),
        new("ValueLeafIntoNullable", """
            public class __Customer { public int Age { get; set; } }
            public class __Src { public __Customer? Customer { get; set; } }
            public class __Dst { public int? CustomerAge { get; set; } = 99; }
            """,
        [
            new("Full", "new __Src { Customer = new __Customer { Age = 31 } }", "CustomerAge=31"),
            new("NullIntermediateAssignsNull", "new __Src()", "CustomerAge=null"),
        ]),
        new("EnumLeaf", """
            public enum __Level { Low, High }
            public class __Customer { public __Level? Tier { get; set; } public __Level Rank { get; set; } }
            public class __Src { public __Customer? Customer { get; set; } }
            public class __Dst { public __Level CustomerTier { get; set; } = __Level.High; public __Level? CustomerRank { get; set; } }
            """,
        [
            new("Full", "new __Src { Customer = new __Customer { Tier = __Level.Low, Rank = __Level.High } }", "CustomerRank=High;CustomerTier=Low"),
            new("NullLeaf", "new __Src { Customer = new __Customer() }", "CustomerRank=Low;CustomerTier=High"),
            new("NullIntermediate", "new __Src()", "CustomerRank=null;CustomerTier=High"),
        ]),
        new("NonNullableReferenceDestination", """
            public class __Customer { public string? Name { get; set; } }
            public class __Src { public __Customer? Customer { get; set; } }
            public class __Dst { public string CustomerName { get; set; } = "unset"; }
            """,
        [
            new("Full", """new __Src { Customer = new __Customer { Name = "Ann" } }""", "CustomerName=Ann"),
            new("NullIntermediateAssignsNull", "new __Src()", "CustomerName=null"),
        ]),
        new("StructIntermediate", """
            public struct __Money { public int Amount { get; set; } public string? Currency { get; set; } }
            public class __Src { public __Money Price { get; set; } }
            public class __Dst { public int PriceAmount { get; set; } public string? PriceCurrency { get; set; } }
            """,
        [
            new("Full", """new __Src { Price = new __Money { Amount = 5, Currency = "PEN" } }""", "PriceAmount=5;PriceCurrency=PEN"),
            new("Default", "new __Src()", "PriceAmount=0;PriceCurrency=null"),
        ]),
        new("NullableStructIntermediate", """
            public struct __Point { public int X { get; set; } public string? Label { get; set; } }
            public class __Src { public __Point? Origin { get; set; } }
            public class __Dst { public int OriginX { get; set; } = 99; public string? OriginLabel { get; set; } = "unset"; }
            """,
        [
            new("Full", """new __Src { Origin = new __Point { X = 3, Label = "A" } }""", "OriginLabel=A;OriginX=3"),
            new("Null", "new __Src()", "OriginLabel=null;OriginX=99"),
        ]),
        new("CollectionCount", """
            public class __Src { public System.Collections.Generic.List<int>? Items { get; set; } public string[]? Tags { get; set; } }
            public class __Dst { public int ItemsCount { get; set; } = -1; public int TagsLength { get; set; } = -1; }
            """,
        [
            new("Filled", """new __Src { Items = new() { 1, 2, 3 }, Tags = new[] { "a", "b" } }""", "ItemsCount=3;TagsLength=2"),
            new("Null", "new __Src()", "ItemsCount=-1;TagsLength=-1"),
        ]),
        new("StructMemberOfAFrameworkType", """
            public class __Src { public System.DateTime Created { get; set; } }
            public class __Dst { public int CreatedYear { get; set; } }
            """,
        [
            new("Date", "new __Src { Created = new System.DateTime(2024, 5, 1) }", "CreatedYear=2024"),
        ]),
        new("StringIsNotWalked", """
            public class __Src { public string Name { get; set; } = "abc"; }
            public class __Dst { public int NameLength { get; set; } = -1; }
            """,
        [
            new("Text", "new __Src()", "NameLength=-1"),
        ]),
        new("IncompatibleLeaf", """
            public class __Customer { public string? Name { get; set; } }
            public class __Src { public __Customer? Customer { get; set; } }
            public class __Dst { public int CustomerName { get; set; } = 99; }
            """,
        [
            new("Full", """new __Src { Customer = new __Customer { Name = "Ann" } }""", "CustomerName=99"),
        ]),
        new("WideningLeafIsIncompatible", """
            public class __Customer { public int Age { get; set; } }
            public class __Src { public __Customer? Customer { get; set; } }
            public class __Dst { public long CustomerAge { get; set; } = 99; }
            """,
        [
            new("Full", "new __Src { Customer = new __Customer { Age = 31 } }", "CustomerAge=99"),
        ]),
        new("WideningLeafWithASubstituteTheChainNeverNeeds", """
            public struct __Money { public int Amount { get; set; } }
            public class __Src { public __Money Price { get; set; } }
            public class __Dst { public long PriceAmount { get; set; } = 99; }
            """,
        [
            new("Full", "new __Src { Price = new __Money { Amount = 5 } }", "PriceAmount=5"),
            new("Default", "new __Src()", "PriceAmount=0"),
        ],
        Attributes: """[NullSubstitute(typeof(__Src), typeof(__Dst), "PriceAmount", -1)]""",
        ForMember: ".ForMember(d => d.PriceAmount, o => o.NullSubstitute(-1))"),
        new("NullableLeafIntoObject", """
            public struct __Customer { public int? Age { get; set; } }
            public class __Src { public __Customer Customer { get; set; } }
            public class __Dst { public object CustomerAge { get; set; } = "unset"; }
            """,
        [
            new("Full", "new __Src { Customer = new __Customer { Age = 31 } }", "CustomerAge=31"),
            new("NullLeaf", "new __Src()", "CustomerAge=null"),
        ]),
        new("InterfaceSource", """
            public interface __Customer { string? Name { get; } }
            public interface __Src { __Customer? Customer { get; } }
            public class __CustomerImpl : __Customer { public string? Name { get; set; } }
            public class __SrcImpl : __Src { public __Customer? Customer { get; set; } }
            public class __Dst { public string? CustomerName { get; set; } }
            """,
        [
            new("Full", """new __SrcImpl { Customer = new __CustomerImpl { Name = "Ann" } }""", "CustomerName=Ann"),
            new("NullIntermediate", "new __SrcImpl()", "CustomerName=null"),
        ]),
        new("InheritedLinkAndLeaf", """
            public class __CustomerBase { public string? Name { get; set; } }
            public class __Customer : __CustomerBase { }
            public class __SrcBase { public __Customer? Customer { get; set; } }
            public class __Src : __SrcBase { }
            public class __Dst { public string? CustomerName { get; set; } }
            """,
        [
            new("Full", """new __Src { Customer = new __Customer { Name = "Ann" } }""", "CustomerName=Ann"),
            new("NullIntermediate", "new __Src()", "CustomerName=null"),
        ]),
        new("LeafOfADerivedType", """
            public class __Pet { public string? Kind { get; set; } }
            public class __Dog : __Pet { }
            public class __Customer { public __Dog? Pet { get; set; } }
            public class __Src { public __Customer? Customer { get; set; } }
            public class __Dst { public __Pet? CustomerPet { get; set; } public object? CustomerPetKind { get; set; } }
            """,
        [
            new("Full", """new __Src { Customer = new __Customer { Pet = new __Dog { Kind = "dog" } } }""", "CustomerPet=__Dog;CustomerPetKind=dog"),
            new("Null", "new __Src()", "CustomerPet=null;CustomerPetKind=null"),
        ]),
        new("OwnMemberWins", """
            public class __Inner { public int Total { get; set; } }
            public class __Src { public int InnerTotal { get; set; } public __Inner? Inner { get; set; } }
            public class __Dst { public int InnerTotal { get; set; } }
            """,
        [
            new("Both", "new __Src { InnerTotal = 5, Inner = new __Inner { Total = 7 } }", "InnerTotal=5"),
        ]),
        new("OwnMemberOfAnotherTypeBlocksFlattening", """
            public class __Inner { public int Total { get; set; } }
            public class __Src { public string InnerTotal { get; set; } = "x"; public __Inner? Inner { get; set; } }
            public class __Dst { public int InnerTotal { get; set; } = 99; }
            """,
        [
            new("Both", "new __Src { Inner = new __Inner { Total = 7 } }", "InnerTotal=99"),
        ]),
        new("MapMemberWins", """
            public class __Customer { public string? Name { get; set; } }
            public class __Src { public __Customer? Customer { get; set; } public string? Alias { get; set; } }
            public class __Dst { public string? CustomerName { get; set; } }
            """,
        [
            new("Both", """new __Src { Customer = new __Customer { Name = "Ann" }, Alias = "Al" }""", "CustomerName=Al"),
        ],
        Attributes: """[MapMember(typeof(__Src), typeof(__Dst), "CustomerName", "Alias")]""",
        ForMember: ".ForMember(d => d.CustomerName, o => o.MapFrom(s => s.Alias))"),
        new("IgnoreMemberWins", """
            public class __Customer { public string? Name { get; set; } }
            public class __Src { public __Customer? Customer { get; set; } }
            public class __Dst { public string? CustomerName { get; set; } = "unset"; }
            """,
        [
            new("Full", """new __Src { Customer = new __Customer { Name = "Ann" } }""", "CustomerName=unset"),
        ],
        Attributes: """[IgnoreMember(typeof(__Src), typeof(__Dst), "CustomerName")]""",
        ForMember: ".ForMember(d => d.CustomerName, o => o.Ignore())"),
        new("LongestPrefixFirst", """
            public class __Order { public string? ItemName { get; set; } }
            public class __OrderItem { public string? Name { get; set; } }
            public class __Src { public __Order? Order { get; set; } public __OrderItem? OrderItem { get; set; } }
            public class __Dst { public string? OrderItemName { get; set; } }
            """,
        [
            new("Both", """new __Src { Order = new __Order { ItemName = "short" }, OrderItem = new __OrderItem { Name = "long" } }""", "OrderItemName=long"),
        ]),
        new("ShorterPrefixWhenTheLongerOneFails", """
            public class __Order { public string? ItemName { get; set; } }
            public class __OrderItem { public int Id { get; set; } }
            public class __Src { public __Order? Order { get; set; } public __OrderItem? OrderItem { get; set; } }
            public class __Dst { public string? OrderItemName { get; set; } }
            """,
        [
            new("Both", """new __Src { Order = new __Order { ItemName = "short" }, OrderItem = new __OrderItem() }""", "OrderItemName=short"),
        ]),
        new("PrefixMatchIgnoresCase", """
            public class __Customer { public string? name { get; set; } }
            public class __Src { public __Customer? CUSTOMER { get; set; } }
            public class __Dst { public string? CustomerName { get; set; } }
            """,
        [
            new("Full", """new __Src { CUSTOMER = new __Customer { name = "Ann" } }""", "CustomerName=Ann"),
        ]),
        new("InitOnlyDestination", """
            public class __Customer { public int Age { get; set; } public string? Name { get; set; } }
            public class __Src { public __Customer? Customer { get; set; } }
            public class __Dst { public int CustomerAge { get; init; } public string? CustomerName { get; init; } = "unset"; }
            """,
        [
            new("Full", """new __Src { Customer = new __Customer { Age = 31, Name = "Ann" } }""", "CustomerAge=31;CustomerName=Ann"),
            new("NullIntermediate", "new __Src()", "CustomerAge=0;CustomerName=null"),
        ]),
        new("NullSubstituteOnANullableLeaf", """
            public class __Inner { public int? Total { get; set; } }
            public class __Src { public __Inner? Inner { get; set; } }
            public class __Dst { public int InnerTotal { get; set; } = 99; }
            """,
        [
            new("Full", "new __Src { Inner = new __Inner { Total = 7 } }", "InnerTotal=7"),
            new("NullLeaf", "new __Src { Inner = new __Inner() }", "InnerTotal=-1"),
            new("NullIntermediate", "new __Src()", "InnerTotal=-1"),
        ],
        Attributes: """[NullSubstitute(typeof(__Src), typeof(__Dst), "InnerTotal", -1)]""",
        ForMember: ".ForMember(d => d.InnerTotal, o => o.NullSubstitute(-1))"),
        new("NullSubstituteOnAValueLeaf", """
            public class __Inner { public int Total { get; set; } }
            public class __Src { public __Inner? Inner { get; set; } }
            public class __Dst { public int InnerTotal { get; set; } = 99; }
            """,
        [
            new("Full", "new __Src { Inner = new __Inner { Total = 7 } }", "InnerTotal=7"),
            new("NullIntermediate", "new __Src()", "InnerTotal=-1"),
        ],
        Attributes: """[NullSubstitute(typeof(__Src), typeof(__Dst), "InnerTotal", -1)]""",
        ForMember: ".ForMember(d => d.InnerTotal, o => o.NullSubstitute(-1))"),
        new("NullSubstituteThatWidens", """
            public class __Inner { public int? Total { get; set; } }
            public class __Src { public __Inner? Inner { get; set; } }
            public class __Dst { public long InnerTotal { get; set; } = 99; }
            """,
        [
            new("Full", "new __Src { Inner = new __Inner { Total = 7 } }", "InnerTotal=7"),
            new("NullIntermediate", "new __Src()", "InnerTotal=-1"),
        ],
        Attributes: """[NullSubstitute(typeof(__Src), typeof(__Dst), "InnerTotal", -1)]""",
        ForMember: ".ForMember(d => d.InnerTotal, o => o.NullSubstitute(-1))"),
        new("NullSubstituteThatWidensANullableLeaf", """
            public class __Inner { public int? Total { get; set; } }
            public class __Src { public __Inner? Inner { get; set; } }
            public class __Dst { public long InnerTotal { get; set; } = 99; }
            """,
        [
            new("Set", "new __Src { Inner = new __Inner { Total = 7 } }", "InnerTotal=7"),
            new("NullLeaf", "new __Src { Inner = new __Inner() }", "InnerTotal=-1"),
        ],
        Attributes: """[NullSubstitute(typeof(__Src), typeof(__Dst), "InnerTotal", -1)]""",
        ForMember: ".ForMember(d => d.InnerTotal, o => o.NullSubstitute(-1))"),
        new("NullSubstituteThatWidensALeafBehindANullLink", """
            public class __Inner { public int Total { get; set; } }
            public class __Src { public __Inner? Inner { get; set; } }
            public class __Dst { public long InnerTotal { get; set; } = 99; }
            """,
        [
            new("Set", "new __Src { Inner = new __Inner { Total = 7 } }", "InnerTotal=7"),
            new("NullLink", "new __Src()", "InnerTotal=-1"),
        ],
        Attributes: """[NullSubstitute(typeof(__Src), typeof(__Dst), "InnerTotal", -1)]""",
        ForMember: ".ForMember(d => d.InnerTotal, o => o.NullSubstitute(-1))"),
        new("NullSubstituteOnAReference", """
            public class __Home { public string? City { get; set; } }
            public class __Place { public __Home? Home { get; set; } }
            public class __Src { public __Place? Place { get; set; } }
            public class __Dst { public string PlaceHomeCity { get; set; } = ""; }
            """,
        [
            new("Full", """new __Src { Place = new __Place { Home = new __Home { City = "Lima" } } }""", "PlaceHomeCity=Lima"),
            new("NullLeaf", "new __Src { Place = new __Place { Home = new __Home() } }", "PlaceHomeCity=none"),
            new("NullAtDepth2", "new __Src { Place = new __Place() }", "PlaceHomeCity=none"),
            new("NullAtRoot", "new __Src()", "PlaceHomeCity=none"),
        ],
        Attributes: """[NullSubstitute(typeof(__Src), typeof(__Dst), "PlaceHomeCity", "none")]""",
        ForMember: """.ForMember(d => d.PlaceHomeCity, o => o.NullSubstitute("none"))"""),
        new("NullSubstituteOnAnIncompatibleLeaf", """
            public class __Inner { public string? Name { get; set; } }
            public class __Src { public __Inner? Inner { get; set; } }
            public class __Dst { public int InnerName { get; set; } = 99; }
            """,
        [
            new("Text", """new __Src { Inner = new __Inner { Name = "abc" } }""", "InnerName=-1"),
            new("NullIntermediate", "new __Src()", "InnerName=-1"),
        ],
        Attributes: """[NullSubstitute(typeof(__Src), typeof(__Dst), "InnerName", -1)]""",
        ForMember: ".ForMember(d => d.InnerName, o => o.NullSubstitute(-1))"),
        new("NullSubstituteOfNullOnAValueMember", """
            public class __Inner { public int? Total { get; set; } }
            public class __Src { public __Inner? Inner { get; set; } }
            public class __Dst { public int InnerTotal { get; set; } = 99; }
            """,
        [
            new("Full", "new __Src { Inner = new __Inner { Total = 7 } }", "InnerTotal=7"),
            new("NullIntermediate", "new __Src()", "InnerTotal=0"),
        ],
        Attributes: """[NullSubstitute(typeof(__Src), typeof(__Dst), "InnerTotal", null)]""",
        ForMember: ".ForMember(d => d.InnerTotal, o => o.NullSubstitute(null))"),
    ];

    private static readonly string Source = BuildSource();

    private static string Named(Row row, string text) => text.Replace("__", row.Name);

    private static string BuildSource()
    {
        var text = new StringBuilder();
        text.AppendLine("#nullable enable\nusing System;\nusing System.Linq;\nusing DeltaMapper;\n\nnamespace MyApp\n{");
        foreach (var row in Rows)
            text.AppendLine(Named(row, row.Declarations));

        foreach (var row in Rows)
        {
            text.AppendLine(Named(row, "[GenerateMap(typeof(__Src), typeof(__Dst))]"));
            if (row.Attributes.Length > 0)
                text.AppendLine(Named(row, row.Attributes));
        }

        text.AppendLine("public partial class P { }");
        // One profile and one mapper per row: runtime Map keeps a route array per mapper that doubles at each new pair.
        foreach (var row in Rows)
            text.AppendLine(Named(row, $"public class __Profile : Profile {{ public __Profile() {{ CreateMap<__Src, __Dst>(){row.ForMember}; }} }}"));

        text.AppendLine("public static class Probe {");
        text.AppendLine("private static string Format(object? value) => value is null ? \"null\" : value is Enum or string or ValueType ? value.ToString()! : value.GetType().Name;");
        text.AppendLine("private static string Describe(object result) => string.Join(\";\", result.GetType().GetProperties().OrderBy(p => p.Name, StringComparer.Ordinal).Select(p => $\"{p.Name}={Format(p.GetValue(result))}\"));");
        text.AppendLine("private static string Show(Func<object> map)");
        text.AppendLine("{ try { return Describe(map()); } catch (Exception failure) { return $\"{failure.GetType().Name}: {failure.Message}\"; } }");
        text.AppendLine(Dispatch("Generated", row => Named(row, "P.Map__SrcTo__Dst(source)")));
        text.AppendLine(Dispatch("Runtime", row => Named(row, "MapperConfiguration.Create(c => c.AddProfile<__Profile>()).CreateMapper().Map<__Src, __Dst>(source)")));
        text.AppendLine("} }");
        return text.ToString();
    }

    private static string Dispatch(string method, Func<Row, string> map)
    {
        var cases = Rows.SelectMany(row => row.Cases.Select(c =>
            $"case \"{row.Name}.{c.Name}\": {{ var source = {Named(row, c.Source)}; return Show(() => {map(row)}); }}"));
        return $"public static string {method}(string row) {{ switch (row) {{ {string.Join("\n", cases)}\n"
            + "default: throw new ArgumentException(row); } }";
    }

    private static readonly Lazy<Assembly> Compiled = new(() => GeneratorTestHelper.CompileAndLoad(Source));

    public static TheoryData<string, string> AllCases()
    {
        var data = new TheoryData<string, string>();
        foreach (var row in Rows)
        {
            foreach (var c in row.Cases)
                data.Add($"{row.Name}.{c.Name}", Named(row, c.Expected));
        }

        return data;
    }

    [Fact]
    public void TheGeneratedCodeRaisesNoNullabilityOrOtherCompilerWarning()
    {
        var (_, output) = GeneratorTestHelper.RunGeneratorWithCompilation(Source);

        output.GetDiagnostics()
            .Where(d => d.IsInGeneratedCode() && d.Severity >= DiagnosticSeverity.Warning)
            .Select(d => d.ToString())
            .Should().BeEmpty();
    }

    [Theory]
    [MemberData(nameof(AllCases))]
    public void AFlattenedMemberIsFilledAsRuntimeMapFillsIt(string row, string expected)
    {
        var assembly = Compiled.Value;

        var runtime = assembly.Call<string>("MyApp.Probe", "Runtime", row);
        var generated = assembly.Call<string>("MyApp.Probe", "Generated", row);

        runtime.Should().Be(expected, "the runtime is the specification of the row");
        generated.Should().Be(runtime);
    }
}
