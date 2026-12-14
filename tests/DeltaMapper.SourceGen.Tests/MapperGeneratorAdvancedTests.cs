using FluentAssertions;
using Microsoft.CodeAnalysis;
using Xunit;
using DeltaMapper.SourceGen.Tests.Helpers;

namespace DeltaMapper.SourceGen.Tests;

/// <summary>Tests for nested types, collection mapping (List&lt;T&gt;/T[]), and [Ignore] support.</summary>
public class MapperGeneratorAdvancedTests
{
    // ─────────────────────────────────────────────────────────────────────────
    // Nested type tests
    // ─────────────────────────────────────────────────────────────────────────

    private const string NestedTypeSource = """
        using DeltaMapper;
        using System.Collections.Generic;

        namespace MyApp
        {
            public class Address
            {
                public string Street { get; set; } = "";
                public string City   { get; set; } = "";
            }

            public class AddressDto
            {
                public string Street { get; set; } = "";
                public string City   { get; set; } = "";
            }

            public class Order
            {
                public int     Id      { get; set; }
                public Address Address { get; set; } = new();
            }

            public class OrderDto
            {
                public int        Id      { get; set; }
                public AddressDto Address { get; set; } = new();
            }

            // Both pairs declared on the same profile so knownPairs resolves the nested type.
            [GenerateMap(typeof(Address), typeof(AddressDto))]
            [GenerateMap(typeof(Order),   typeof(OrderDto))]
            public partial class OrderProfile { }
        }
        """;

    [Fact]
    public void Generator_NestedType_EmitsRecursiveMapCall()
    {
        var result = GeneratorTestHelper.RunGenerator(NestedTypeSource);

        var mapTree = result.GeneratedTrees
            .SingleOrDefault(t => t.FilePath.EndsWith("MyApp.OrderProfile-MyApp.Order-MyApp.OrderDto.g.cs"));

        mapTree.Should().NotBeNull("Order_To_OrderDto file must be generated");

        var sourceText = mapTree!.ToString();
        sourceText.Should().Contain("Create_Address_To_AddressDto",
            "nested Address property should delegate to the Address->AddressDto factory");
        sourceText.Should().Contain("dst.Address = src.Address is null ? default! : Create_Address_To_AddressDto(src.Address);",
            "a null nested source gives null, as Map does");
    }

    [Fact]
    public void Generator_NestedType_FlatPropertiesStillMapped()
    {
        var result = GeneratorTestHelper.RunGenerator(NestedTypeSource);

        var mapTree = result.GeneratedTrees
            .SingleOrDefault(t => t.FilePath.EndsWith("MyApp.OrderProfile-MyApp.Order-MyApp.OrderDto.g.cs"));

        mapTree.Should().NotBeNull();
        var sourceText = mapTree!.ToString();

        sourceText.Should().Contain("dst.Id = src.Id;",
            "flat scalar property Id must still be mapped");
    }

    [Fact]
    public void Generator_NestedType_OutputCompilation_HasNoErrors()
    {
        var (_, outputCompilation) = GeneratorTestHelper.RunGeneratorWithCompilation(NestedTypeSource);

        var errors = outputCompilation.GetDiagnostics()
            .Where(d => d.Severity == DiagnosticSeverity.Error)
            .ToList();

        errors.Should().BeEmpty(
            $"output compilation must have no errors but got: {string.Join(", ", errors.Select(e => e.GetMessage()))}");
    }

    [Fact]
    public void Generator_ClassIntoStructMember_EmitsANullGuard_AndCompiles()
    {
        const string source = """
            using DeltaMapper;

            namespace MyApp
            {
                public class MoneyView { public int Amount { get; set; } }
                public struct Money { public int Amount { get; set; } }

                public class Wallet    { public int Id { get; set; } public MoneyView? Price { get; set; } }
                public class WalletDto { public int Id { get; set; } public Money Price { get; set; } }

                [GenerateMap(typeof(MoneyView), typeof(Money))]
                [GenerateMap(typeof(Wallet), typeof(WalletDto))]
                public partial class WalletProfile { }
            }
            """;

        var (result, outputCompilation) = GeneratorTestHelper.RunGeneratorWithCompilation(source);

        var mapTree = result.GeneratedTrees.Single(t => t.FilePath.EndsWith("MyApp.WalletProfile-MyApp.Wallet-MyApp.WalletDto.g.cs"));
        mapTree.ToString().Should().Contain("if (src.Price is not null)",
            "the nested struct is assigned only when the class source is not null");
        outputCompilation.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error).Should().BeEmpty();
    }

    [Fact]
    public void Generator_NestedType_SkippedWhenNoPairExists()
    {
        // Address only — no GenerateMap for the nested pair, so Address property is skipped.
        const string source = """
            using DeltaMapper;

            namespace MyApp
            {
                public class Address    { public string Street { get; set; } = ""; }
                public class AddressDto { public string Street { get; set; } = ""; }

                public class Order    { public int Id { get; set; } public Address Address { get; set; } = new(); }
                public class OrderDto { public int Id { get; set; } public AddressDto Address { get; set; } = new(); }

                // Only Order->OrderDto declared; no Address->AddressDto in knownPairs
                [GenerateMap(typeof(Order), typeof(OrderDto))]
                public partial class OrderOnlyProfile { }
            }
            """;

        var result = GeneratorTestHelper.RunGenerator(source);

        var mapTree = result.GeneratedTrees
            .SingleOrDefault(t => t.FilePath.EndsWith("MyApp.OrderOnlyProfile-MyApp.Order-MyApp.OrderDto.g.cs"));

        mapTree.Should().NotBeNull();
        var sourceText = mapTree!.ToString();

        // Address must NOT be emitted because no pair exists for it
        sourceText.Should().NotContain("dst.Address",
            "Address property must be skipped when no [GenerateMap] pair covers Address->AddressDto");
        // But the flat scalar must still appear
        sourceText.Should().Contain("dst.Id = src.Id;");
    }

    // ─────────────────────────────────────────────────────────────────────────
    // List<T> collection tests
    // ─────────────────────────────────────────────────────────────────────────

    private const string ListCollectionSource = """
        using DeltaMapper;
        using System.Collections.Generic;

        namespace MyApp
        {
            public class Item    { public string Name { get; set; } = ""; }
            public class ItemDto { public string Name { get; set; } = ""; }

            public class Cart
            {
                public int         Id    { get; set; }
                public List<Item>  Items { get; set; } = new();
            }

            public class CartDto
            {
                public int            Id    { get; set; }
                public List<ItemDto>  Items { get; set; } = new();
            }

            [GenerateMap(typeof(Item),  typeof(ItemDto))]
            [GenerateMap(typeof(Cart),  typeof(CartDto))]
            public partial class CartProfile { }
        }
        """;

    [Fact]
    public void Generator_ListProperty_EmitsPresizedListCopy()
    {
        var result = GeneratorTestHelper.RunGenerator(ListCollectionSource);

        var mapTree = result.GeneratedTrees
            .SingleOrDefault(t => t.FilePath.EndsWith("MyApp.CartProfile-MyApp.Cart-MyApp.CartDto.g.cs"));

        mapTree.Should().NotBeNull("Cart_To_CartDto file must be generated");

        var sourceText = mapTree!.ToString();
        sourceText.Should().Contain("CollectionsMarshal.AsSpan(_items)", "a List source is read as the snapshot 1.3.2 read");
        sourceText.Should().Contain("new global::System.Collections.Generic.List<global::MyApp.ItemDto>(_source.Length)",
            "a List<T> source and destination is copied into a list sized once");
        sourceText.Should().NotContain(" \n", "a blank line of the copy method carries no indent");
        sourceText.Should().NotContain(".Select(", "the presized copy replaces the LINQ chain");
        sourceText.Should().Contain("Create_Item_To_ItemDto",
            "collection element factory must be called");
    }

    [Fact]
    public void Generator_ListProperty_OutputCompilation_HasNoErrors()
    {
        var (_, outputCompilation) = GeneratorTestHelper.RunGeneratorWithCompilation(ListCollectionSource);

        var errors = outputCompilation.GetDiagnostics()
            .Where(d => d.Severity == DiagnosticSeverity.Error)
            .ToList();

        errors.Should().BeEmpty(
            $"output compilation must have no errors but got: {string.Join(", ", errors.Select(e => e.GetMessage()))}");
    }

    [Fact]
    public void Generator_PrimitiveList_EmitsDirectToList()
    {
        const string source = """
            using DeltaMapper;
            using System.Collections.Generic;

            namespace MyApp
            {
                public class Src { public List<string> Tags { get; set; } = new(); }
                public class Dst { public List<string> Tags { get; set; } = new(); }

                [GenerateMap(typeof(Src), typeof(Dst))]
                public partial class PrimitiveListProfile { }
            }
            """;

        var result = GeneratorTestHelper.RunGenerator(source);

        var mapTree = result.GeneratedTrees
            .SingleOrDefault(t => t.FilePath.EndsWith("MyApp.PrimitiveListProfile-MyApp.Src-MyApp.Dst.g.cs"));

        mapTree.Should().NotBeNull();
        var sourceText = mapTree!.ToString();

        sourceText.Should().Contain("dst.Tags = src.Tags?.ToList();",
            "primitive/string List<T> must use direct .ToList() without Select");
        sourceText.Should().NotContain(".Select(",
            "no Select needed for same-element-type list");
    }

    // ─────────────────────────────────────────────────────────────────────────
    // Array collection tests
    // ─────────────────────────────────────────────────────────────────────────

    private const string ArrayCollectionSource = """
        using DeltaMapper;

        namespace MyApp
        {
            public class Tag    { public string Value { get; set; } = ""; }
            public class TagDto { public string Value { get; set; } = ""; }

            public class Document
            {
                public string  Title { get; set; } = "";
                public Tag[]   Tags  { get; set; } = System.Array.Empty<Tag>();
            }

            public class DocumentDto
            {
                public string    Title { get; set; } = "";
                public TagDto[]  Tags  { get; set; } = System.Array.Empty<TagDto>();
            }

            [GenerateMap(typeof(Tag),      typeof(TagDto))]
            [GenerateMap(typeof(Document), typeof(DocumentDto))]
            public partial class DocumentProfile { }
        }
        """;

    [Fact]
    public void Generator_ArrayProperty_EmitsPresizedArrayCopy()
    {
        var result = GeneratorTestHelper.RunGenerator(ArrayCollectionSource);

        var mapTree = result.GeneratedTrees
            .SingleOrDefault(t => t.FilePath.EndsWith("MyApp.DocumentProfile-MyApp.Document-MyApp.DocumentDto.g.cs"));

        mapTree.Should().NotBeNull("Document_To_DocumentDto file must be generated");

        var sourceText = mapTree!.ToString();
        sourceText.Should().Contain("new global::MyApp.TagDto[_source.Length]",
            "an array source and destination is copied into an array sized once");
        sourceText.Should().Contain("global::System.Array.Empty<global::MyApp.TagDto>()", "an empty source gives the shared empty array");
        sourceText.Should().NotContain(".Select(", "the presized copy replaces the LINQ chain");
        sourceText.Should().Contain("Create_Tag_To_TagDto",
            "element factory must be called for arrays");
    }

    [Fact]
    public void Generator_ArrayProperty_OutputCompilation_HasNoErrors()
    {
        var (_, outputCompilation) = GeneratorTestHelper.RunGeneratorWithCompilation(ArrayCollectionSource);

        var errors = outputCompilation.GetDiagnostics()
            .Where(d => d.Severity == DiagnosticSeverity.Error)
            .ToList();

        errors.Should().BeEmpty(
            $"output compilation must have no errors but got: {string.Join(", ", errors.Select(e => e.GetMessage()))}");
    }

    [Fact]
    public void Generator_PrimitiveArray_EmitsDirectToArray()
    {
        const string source = """
            using DeltaMapper;

            namespace MyApp
            {
                public class Src { public string[] Codes { get; set; } = System.Array.Empty<string>(); }
                public class Dst { public string[] Codes { get; set; } = System.Array.Empty<string>(); }

                [GenerateMap(typeof(Src), typeof(Dst))]
                public partial class PrimitiveArrayProfile { }
            }
            """;

        var result = GeneratorTestHelper.RunGenerator(source);

        var mapTree = result.GeneratedTrees
            .SingleOrDefault(t => t.FilePath.EndsWith("MyApp.PrimitiveArrayProfile-MyApp.Src-MyApp.Dst.g.cs"));

        mapTree.Should().NotBeNull();
        var sourceText = mapTree!.ToString();

        sourceText.Should().Contain("dst.Codes = src.Codes?.ToArray();",
            "primitive/string array must use direct .ToArray() without Select");
        sourceText.Should().NotContain(".Select(",
            "no Select needed for same-element-type array");
    }

    // ─────────────────────────────────────────────────────────────────────────
    // Ignore attribute tests
    // ─────────────────────────────────────────────────────────────────────────

    [Fact]
    public void Generator_IgnoredDestinationProperty_IsSkipped()
    {
        const string source = """
            using DeltaMapper;

            namespace MyApp
            {
                // Declare a custom Ignore attribute in the same compilation
                public sealed class IgnoreAttribute : System.Attribute { }

                public class UserSrc
                {
                    public int    Id       { get; set; }
                    public string Name     { get; set; } = "";
                    public string Password { get; set; } = "";
                }

                public class UserDst
                {
                    public int    Id       { get; set; }
                    public string Name     { get; set; } = "";

                    [Ignore]
                    public string Password { get; set; } = "";  // must be skipped
                }

                [GenerateMap(typeof(UserSrc), typeof(UserDst))]
                public partial class UserIgnoreProfile { }
            }
            """;

        var result = GeneratorTestHelper.RunGenerator(source);

        var mapTree = result.GeneratedTrees
            .SingleOrDefault(t => t.FilePath.EndsWith("MyApp.UserIgnoreProfile-MyApp.UserSrc-MyApp.UserDst.g.cs"));

        mapTree.Should().NotBeNull("UserSrc_To_UserDst file must be generated");

        var sourceText = mapTree!.ToString();
        sourceText.Should().Contain("dst.Id = src.Id;", "Id must be mapped normally");
        sourceText.Should().Contain("dst.Name = src.Name;", "Name must be mapped normally");
        sourceText.Should().NotContain("dst.Password", "Password must be skipped due to [Ignore]");
    }

    [Fact]
    public void Generator_IgnoredProperty_OutputCompilation_HasNoErrors()
    {
        const string source = """
            using DeltaMapper;

            namespace MyApp
            {
                public sealed class IgnoreAttribute : System.Attribute { }

                public class Src { public int X { get; set; } public string Secret { get; set; } = ""; }
                public class Dst
                {
                    public int X { get; set; }
                    [Ignore] public string Secret { get; set; } = "";
                }

                [GenerateMap(typeof(Src), typeof(Dst))]
                public partial class IgnoreCompileProfile { }
            }
            """;

        var (_, outputCompilation) = GeneratorTestHelper.RunGeneratorWithCompilation(source);

        var errors = outputCompilation.GetDiagnostics()
            .Where(d => d.Severity == DiagnosticSeverity.Error)
            .ToList();

        errors.Should().BeEmpty(
            $"output compilation must have no errors but got: {string.Join(", ", errors.Select(e => e.GetMessage()))}");
    }

    [Fact]
    public void Generator_DeltaMapperIgnoreAttribute_IsSkipped()
    {
        const string source = """
            using DeltaMapper;

            namespace MyApp
            {
                public sealed class DeltaMapperIgnoreAttribute : System.Attribute { }

                public class Src { public int A { get; set; } public int B { get; set; } }
                public class Dst
                {
                    public int A { get; set; }
                    [DeltaMapperIgnore] public int B { get; set; }
                }

                [GenerateMap(typeof(Src), typeof(Dst))]
                public partial class AltIgnoreProfile { }
            }
            """;

        var result = GeneratorTestHelper.RunGenerator(source);

        var mapTree = result.GeneratedTrees
            .SingleOrDefault(t => t.FilePath.EndsWith("MyApp.AltIgnoreProfile-MyApp.Src-MyApp.Dst.g.cs"));

        mapTree.Should().NotBeNull();
        var sourceText = mapTree!.ToString();
        sourceText.Should().Contain("dst.A = src.A;", "A must be mapped");
        sourceText.Should().NotContain("dst.B", "B must be skipped due to [DeltaMapperIgnore]");
    }
}
