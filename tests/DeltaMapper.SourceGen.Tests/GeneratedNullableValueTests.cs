using DeltaMapper.SourceGen.Tests.Helpers;
using FluentAssertions;
using Xunit;

namespace DeltaMapper.SourceGen.Tests;

/// <summary>A nullable source value fills a value member, and a struct destination is filled, as Map does.</summary>
public class GeneratedNullableValueTests
{
    private const string Source = """
        #nullable enable
        using DeltaMapper;

        namespace MyApp
        {
            public class Reading { public int? Count { get; set; } public int? Total { get; set; } }
            public class ReadingDto { public int Count { get; set; } public long Total { get; set; } }

            public class Floor { public int? Count { get; set; } public int? Total { get; set; } }
            public class FloorDto { public int Count { get; set; } public long Total { get; set; } }

            public class Address { public string City { get; set; } = ""; }
            public struct AddressDto { public string City { get; set; } }
            public class Order { public int Id { get; set; } public Address? Address { get; set; } }
            public class OrderDto { public int Id { get; set; } public AddressDto Address { get; set; } }
            public struct Ticket { public int Id { get; set; } public string Label { get; set; } }
            public class TicketSource { public int Id { get; set; } public string Label { get; set; } = ""; }

            [GenerateMap(typeof(Reading), typeof(ReadingDto))]
            [GenerateMap(typeof(Floor), typeof(FloorDto))]
            [NullSubstitute(typeof(Floor), typeof(FloorDto), "Count", -1)]
            [NullSubstitute(typeof(Floor), typeof(FloorDto), "Total", -1L)]
            [GenerateMap(typeof(Address), typeof(AddressDto))]
            [GenerateMap(typeof(Order), typeof(OrderDto))]
            [GenerateMap(typeof(TicketSource), typeof(Ticket))]
            public partial class P { }

            public class RuntimeProfile : Profile
            {
                public RuntimeProfile()
                {
                    CreateMap<Reading, ReadingDto>();
                    CreateMap<Floor, FloorDto>()
                        .ForMember(d => d.Count, o => o.NullSubstitute(-1))
                        .ForMember(d => d.Total, o => o.NullSubstitute(-1L));
                    CreateMap<Address, AddressDto>();
                    CreateMap<Order, OrderDto>();
                    CreateMap<TicketSource, Ticket>();
                }
            }

            public class Unrelated { }

            public class GeneratedOnlyProfile : Profile
            {
                public GeneratedOnlyProfile() => CreateMap<Unrelated, Unrelated>();
            }

            public static class Probe
            {
                private static IMapper Runtime => MapperConfiguration.Create(c => c.AddProfile<RuntimeProfile>()).CreateMapper();
                private static IMapper Generated => MapperConfiguration.Create(c => c.AddProfile<GeneratedOnlyProfile>()).CreateMapper();

                private static Reading ReadingOf(bool filled) => filled ? new Reading { Count = 5, Total = 5 } : new Reading();
                private static Floor FloorOf(bool filled) => filled ? new Floor { Count = 5, Total = 5 } : new Floor();
                private static Order OrderOf(bool filled) => filled
                    ? new Order { Id = 8, Address = new Address { City = "Cusco" } }
                    : new Order { Id = 8 };

                public static string ReadingRuntime(bool filled) => Describe(Runtime.Map<Reading, ReadingDto>(ReadingOf(filled)));
                public static string ReadingGenerated(bool filled) => Describe(P.MapReadingToReadingDto(ReadingOf(filled)));
                public static string ReadingGeneratedByMapper(bool filled)
                    => Describe((ReadingDto)Generated.Map(ReadingOf(filled), typeof(Reading), typeof(ReadingDto)));
                public static string ReadingGeneratedIntoExisting(bool filled)
                    => Describe(Generated.Map(ReadingOf(filled), new ReadingDto()));

                public static string FloorRuntime(bool filled) => Describe(Runtime.Map<Floor, FloorDto>(FloorOf(filled)));
                public static string FloorGenerated(bool filled) => Describe(P.MapFloorToFloorDto(FloorOf(filled)));

                public static string OrderRuntime(bool filled) => Describe(Runtime.Map<Order, OrderDto>(OrderOf(filled)));
                public static string OrderGenerated(bool filled) => Describe(P.MapOrderToOrderDto(OrderOf(filled)));
                public static string OrderGeneratedByMapper(bool filled)
                    => Describe((OrderDto)Generated.Map(OrderOf(filled), typeof(Order), typeof(OrderDto)));

                public static string TicketRuntime() => Describe(Runtime.Map<TicketSource, Ticket>(new TicketSource { Id = 3, Label = "VIP" }));
                public static string TicketGenerated() => Describe(P.MapTicketSourceToTicket(new TicketSource { Id = 3, Label = "VIP" }));
                public static string TicketGeneratedByMapper()
                    => Describe(Generated.Map<TicketSource, Ticket>(new TicketSource { Id = 3, Label = "VIP" }));

                private static string Describe(ReadingDto d) => $"{d.Count}|{d.Total}";
                private static string Describe(FloorDto d) => $"{d.Count}|{d.Total}";
                private static string Describe(OrderDto d) => $"{d.Id}|{d.Address.City}";
                private static string Describe(Ticket t) => $"{t.Id}|{t.Label}";
            }
        }
        """;

    [Theory]
    [InlineData(true, "5|5")]
    [InlineData(false, "0|0")]
    public void ANullableInt_FillsAnIntAndALongMember_AsMapDoes(bool filled, string expected)
    {
        var assembly = GeneratorTestHelper.CompileAndLoad(Source);

        assembly.Call<string>("MyApp.Probe", "ReadingRuntime", filled).Should().Be(expected);
        assembly.Call<string>("MyApp.Probe", "ReadingGenerated", filled).Should().Be(expected);
        assembly.Call<string>("MyApp.Probe", "ReadingGeneratedByMapper", filled).Should().Be(expected);
        assembly.Call<string>("MyApp.Probe", "ReadingGeneratedIntoExisting", filled).Should().Be(expected);
    }

    [Fact]
    public void ANullNullableInt_TakesTheNullSubstitute_OnAnIntAndALongMember_AsMapDoes()
    {
        var assembly = GeneratorTestHelper.CompileAndLoad(Source);

        assembly.Call<string>("MyApp.Probe", "FloorRuntime", false).Should().Be("-1|-1");
        assembly.Call<string>("MyApp.Probe", "FloorGenerated", false).Should().Be("-1|-1");
    }

    [Fact]
    public void ANonNullNullableInt_KeepsItsValue_OnAnIntAndALongMemberWithANullSubstitute()
    {
        var assembly = GeneratorTestHelper.CompileAndLoad(Source);

        assembly.Call<string>("MyApp.Probe", "FloorGenerated", true).Should().Be("5|5");
    }

    private static string PairSource(string sourceType, string destinationType, string literal) => $$"""
        #nullable enable
        using System;
        using System.Globalization;
        using DeltaMapper;

        namespace MyApp
        {
            public class Holder { public {{sourceType}}? Value { get; set; } }
            public class HolderDto { public {{destinationType}} Value { get; set; } }

            [GenerateMap(typeof(Holder), typeof(HolderDto))]
            [NullSubstitute(typeof(Holder), typeof(HolderDto), "Value", {{literal}})]
            public partial class GeneratedProfile { }

            public class RuntimeProfile : Profile
            {
                public RuntimeProfile()
                    => CreateMap<Holder, HolderDto>().ForMember(d => d.Value, o => o.NullSubstitute({{literal}}));
            }

            public static class Probe
            {
                public static string Generated() => Show(GeneratedProfile.MapHolderToHolderDto(new Holder()));

                public static string Runtime()
                {
                    var mapper = MapperConfiguration.Create(c => c.AddProfile<RuntimeProfile>()).CreateMapper();
                    try { return Show(mapper.Map<Holder, HolderDto>(new Holder())); }
                    catch (Exception) { return "throws"; }
                }

                private static string Show(HolderDto dto) => Convert.ToString(dto.Value, CultureInfo.InvariantCulture) ?? "null";
            }
        }
        """;

    [Theory]
    [InlineData("int", "long", "-1L", "-1", "-1")]
    [InlineData("int", "long?", "-1L", "-1", "-1")]
    [InlineData("short", "float", "7.5f", "7.5", "7.5")]
    [InlineData("byte", "short", "(short)300", "300", "300")]
    [InlineData("int", "long", "-1", "-1", "-1")]
    [InlineData("int", "long?", "-1", "-1", "-1")]
    [InlineData("uint", "long", "-1", "-1", "-1")]
    [InlineData("short", "long", "(short)-1", "-1", "-1")]
    [InlineData("int", "double", "-1", "-1", "-1")]
    public void ANullSource_TakesTheSubstitute_WhenTheLiteralHasOrWidensToTheDestinationsType_AsMapDoes(
        string sourceType, string destinationType, string literal, string generated, string runtime)
    {
        var assembly = GeneratorTestHelper.CompileAndLoad(PairSource(sourceType, destinationType, literal));

        assembly.Call<string>("MyApp.Probe", "Generated").Should().Be(generated);
        assembly.Call<string>("MyApp.Probe", "Runtime").Should().Be(runtime);
    }

    [Theory]
    [InlineData("int", "decimal", "7.5", "0", "throws")]
    [InlineData("int", "long", "7.5", "0", "throws")]
    [InlineData("short", "int", "7L", "0", "throws")]
    [InlineData("byte", "short", "300", "0", "throws")]
    [InlineData("int", "int", "7L", "0", "throws")]
    [InlineData("int", "int?", "7L", "", "throws")]
    [InlineData("byte", "byte", "300", "0", "throws")]
    [InlineData("uint", "uint", "-1", "0", "throws")]
    [InlineData("float", "float", "7.5", "0", "throws")]
    public void ANullSource_KeepsThePlainCopyAndCompiles_WhenTheLiteralNeitherHasNorWidensToTheDestinationsType(
        string sourceType, string destinationType, string literal, string generated, string runtime)
    {
        var assembly = GeneratorTestHelper.CompileAndLoad(PairSource(sourceType, destinationType, literal));

        assembly.Call<string>("MyApp.Probe", "Generated").Should().Be(generated);
        assembly.Call<string>("MyApp.Probe", "Runtime").Should().Be(runtime);
    }

    [Theory]
    [InlineData("byte", "byte", "5", "5")]
    [InlineData("byte", "byte?", "5", "5")]
    [InlineData("short", "short", "5", "5")]
    [InlineData("uint", "uint", "5", "5")]
    [InlineData("ulong", "ulong", "5L", "5")]
    [InlineData("float", "float", "5", "5")]
    [InlineData("int", "int?", "'a'", "97")]
    [InlineData("ushort", "ushort", "'a'", "97")]
    [InlineData("double", "double", "'a'", "97")]
    public void ANullSource_TakesTheSubstitute_WhenCSharpConvertsTheConstantToTheDestinationsType_WhereMapThrows(
        string sourceType, string destinationType, string literal, string generated)
    {
        var assembly = GeneratorTestHelper.CompileAndLoad(PairSource(sourceType, destinationType, literal));

        assembly.Call<string>("MyApp.Probe", "Generated").Should().Be(generated);
        assembly.Call<string>("MyApp.Probe", "Runtime").Should().Be("throws");
    }

    [Theory]
    [InlineData(true, "8|Cusco")]
    [InlineData(false, "8|")]
    public void ANestedStructDestination_IsFilledFromAClassSource_AsMapDoes(bool filled, string expected)
    {
        var assembly = GeneratorTestHelper.CompileAndLoad(Source);

        assembly.Call<string>("MyApp.Probe", "OrderRuntime", filled).Should().Be(expected);
        assembly.Call<string>("MyApp.Probe", "OrderGenerated", filled).Should().Be(expected);
        assembly.Call<string>("MyApp.Probe", "OrderGeneratedByMapper", filled).Should().Be(expected);
    }

    [Fact]
    public void ARootStructDestination_IsFilled_AsMapDoes()
    {
        var assembly = GeneratorTestHelper.CompileAndLoad(Source);

        assembly.Call<string>("MyApp.Probe", "TicketRuntime").Should().Be("3|VIP");
        assembly.Call<string>("MyApp.Probe", "TicketGenerated").Should().Be("3|VIP");
        assembly.Call<string>("MyApp.Probe", "TicketGeneratedByMapper").Should().Be("3|VIP");
    }

    [Fact]
    public void ANarrowingPair_WithANullSubstitute_CompilesAndLeavesTheMemberUnfilled()
    {
        var assembly = GeneratorTestHelper.CompileAndLoad(PairSource("long", "int", "-1"));

        assembly.Call<string>("MyApp.Probe", "Generated").Should().Be("0");
    }
}
