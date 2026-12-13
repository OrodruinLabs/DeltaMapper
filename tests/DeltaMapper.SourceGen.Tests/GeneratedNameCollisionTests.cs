using DeltaMapper.SourceGen.Tests.Helpers;
using FluentAssertions;
using Xunit;

namespace DeltaMapper.SourceGen.Tests;

/// <summary>One source mapped to destinations that share a simple name in one profile maps through IMapper.</summary>
public class GeneratedNameCollisionTests
{
    /// <summary>A mapper with one unrelated runtime map, as a configuration needs one.</summary>
    internal const string MapperSupport = """

        namespace Support
        {
            public class Unrelated { }

            public class UnrelatedProfile : DeltaMapper.Profile
            {
                public UnrelatedProfile() => CreateMap<Unrelated, Unrelated>();
            }

            public static class MapperFactory
            {
                public static DeltaMapper.IMapper Create()
                    => DeltaMapper.MapperConfiguration.Create(cfg => cfg.AddProfile<UnrelatedProfile>()).CreateMapper();
            }
        }
        """;

    private const string DestinationsInTwoNamespaces = """
        using DeltaMapper;

        namespace NsA { public class Dto { public int Id { get; set; } } }
        namespace NsB { public class Dto { public int Id { get; set; } } }

        namespace MyApp
        {
            public class Order { public int Id { get; set; } }

            [GenerateMap(typeof(Order), typeof(NsA.Dto))]
            [GenerateMap(typeof(Order), typeof(NsB.Dto))]
            public partial class P { }

            public static class Probe
            {
                private static IMapper Mapper() => Support.MapperFactory.Create();

                public static int ToA() => Mapper().Map<Order, NsA.Dto>(new Order { Id = 1 }).Id;
                public static int ToB() => Mapper().Map<Order, NsB.Dto>(new Order { Id = 2 }).Id;
                public static int ToAByMap() => Mapper().Map<NsA.Dto>(new Order { Id = 3 }).Id;
                public static int ToBByMap() => Mapper().Map<NsB.Dto>(new Order { Id = 4 }).Id;
            }
        }
        """;

    private const string ConstructedGenericDestinations = """
        using DeltaMapper;

        namespace MyApp
        {
            public class Order { public int Id { get; set; } }
            public class Box<T> { public int Id { get; set; } }

            [GenerateMap(typeof(Order), typeof(Box<int>))]
            [GenerateMap(typeof(Order), typeof(Box<string>))]
            public partial class P { }

            public static class Probe
            {
                private static IMapper Mapper() => Support.MapperFactory.Create();

                public static int ToInt() => Mapper().Map<Order, Box<int>>(new Order { Id = 1 }).Id;
                public static int ToString() => Mapper().Map<Order, Box<string>>(new Order { Id = 2 }).Id;
            }
        }
        """;

    private const string EscapeWouldBeLossyIfSanitised = """
        using DeltaMapper;

        namespace A.B { public class Dto { public int Id { get; set; } } }
        namespace A_B { public class Dto { public int Id { get; set; } } }

        namespace MyApp
        {
            public class Order { public int Id { get; set; } }

            [GenerateMap(typeof(Order), typeof(A.B.Dto))]
            [GenerateMap(typeof(Order), typeof(A_B.Dto))]
            public partial class P { }

            public static class Probe
            {
                private static IMapper Mapper() => Support.MapperFactory.Create();

                public static int Dotted() => Mapper().Map<Order, A.B.Dto>(new Order { Id = 1 }).Id;
                public static int Underscored() => Mapper().Map<Order, A_B.Dto>(new Order { Id = 2 }).Id;
            }
        }
        """;

    private const string CollidingPairsUsedAsNestedMembers = """
        using System.Collections.Generic;
        using DeltaMapper;

        namespace NsA { public class CustomerDto { public int Id { get; set; } } }
        namespace NsB { public class CustomerDto { public int Id { get; set; } } }

        namespace MyApp
        {
            public class Customer { public int Id { get; set; } }

            public class Order
            {
                public Customer Buyer { get; set; } = new();
                public List<Customer> Others { get; set; } = new();
            }

            public class OrderDto
            {
                public NsA.CustomerDto Buyer { get; set; } = new();
                public List<NsB.CustomerDto> Others { get; set; } = new();
            }

            [GenerateMap(typeof(Customer), typeof(NsA.CustomerDto))]
            [GenerateMap(typeof(Customer), typeof(NsB.CustomerDto))]
            [GenerateMap(typeof(Order), typeof(OrderDto))]
            public partial class P { }

            public static class Probe
            {
                private static IMapper Mapper() => Support.MapperFactory.Create();

                public static int Buyer()
                    => Mapper().Map<Order, OrderDto>(new Order { Buyer = new Customer { Id = 7 } }).Buyer.Id;

                public static int Other()
                    => Mapper().Map<Order, OrderDto>(new Order { Others = { new Customer { Id = 8 } } }).Others[0].Id;
            }
        }
        """;

    private const string CollidingPairBesideAPlainPair = """
        using DeltaMapper;

        namespace NsA { public class Dto { public int Id { get; set; } } }
        namespace NsB { public class Dto { public int Id { get; set; } } }

        namespace MyApp
        {
            public class Order { public int Id { get; set; } }
            public class Invoice { public int Id { get; set; } }

            [GenerateMap(typeof(Order), typeof(NsA.Dto))]
            [GenerateMap(typeof(Order), typeof(NsB.Dto))]
            [GenerateMap(typeof(Invoice), typeof(NsA.Dto))]
            public partial class P { }

            public static class Probe
            {
                public static int Plain() => P.MapInvoiceToDto(new Invoice { Id = 5 }).Id;
            }
        }
        """;

    private const string PlainPairCalledFromUserPartialClass = """
        using DeltaMapper;

        namespace NsA { public class Dto { public int Id { get; set; } } }
        namespace NsB { public class Dto { public int Id { get; set; } } }

        namespace MyApp
        {
            public class Order { public int Id { get; set; } }
            public class Invoice { public int Id { get; set; } }

            [GenerateMap(typeof(Order), typeof(NsA.Dto))]
            [GenerateMap(typeof(Order), typeof(NsB.Dto))]
            [GenerateMap(typeof(Invoice), typeof(NsA.Dto))]
            public partial class P
            {
                public static int ThroughFactory() => Create_Invoice_To_Dto(new Invoice { Id = 6 }).Id;

                public static int ThroughMapMethod()
                {
                    var dst = new NsA.Dto();
                    Map_Invoice_To_Dto(new Invoice { Id = 7 }, dst);
                    return dst.Id;
                }
            }
        }
        """;

    private const string CollidingPairMappedIntoAnExistingDestination = """
        using DeltaMapper;

        namespace NsA { public class Dto { public int Id { get; set; } } }
        namespace NsB { public class Dto { public int Id { get; set; } } }

        namespace MyApp
        {
            public class Order { public int Id { get; set; } }

            [GenerateMap(typeof(Order), typeof(NsA.Dto))]
            [GenerateMap(typeof(Order), typeof(NsB.Dto))]
            public partial class P { }

            public static class Probe
            {
                public static int IntoA()
                {
                    var existing = new NsA.Dto { Id = 0 };
                    return Support.MapperFactory.Create().Map(new Order { Id = 9 }, existing).Id;
                }

                public static int IntoB()
                {
                    var existing = new NsB.Dto { Id = 0 };
                    return Support.MapperFactory.Create().Map(new Order { Id = 10 }, existing).Id;
                }
            }
        }
        """;

    [Fact]
    public void DestinationsWithOneNameInDifferentNamespaces_BothMapThroughIMapper()
    {
        var assembly = GeneratorTestHelper.CompileAndLoad(DestinationsInTwoNamespaces + MapperSupport);

        assembly.Call<int>("MyApp.Probe", "ToA").Should().Be(1);
        assembly.Call<int>("MyApp.Probe", "ToB").Should().Be(2);
        assembly.Call<int>("MyApp.Probe", "ToAByMap").Should().Be(3);
        assembly.Call<int>("MyApp.Probe", "ToBByMap").Should().Be(4);
    }

    [Fact]
    public void DestinationsThatAreOneGenericConstructedTwice_BothMapThroughIMapper()
    {
        var assembly = GeneratorTestHelper.CompileAndLoad(ConstructedGenericDestinations + MapperSupport);

        assembly.Call<int>("MyApp.Probe", "ToInt").Should().Be(1);
        assembly.Call<int>("MyApp.Probe", "ToString").Should().Be(2);
    }

    [Fact]
    public void DestinationsWhoseNamespacesDifferOnlyByDotAndUnderscore_BothMapThroughIMapper()
    {
        var assembly = GeneratorTestHelper.CompileAndLoad(EscapeWouldBeLossyIfSanitised + MapperSupport);

        assembly.Call<int>("MyApp.Probe", "Dotted").Should().Be(1);
        assembly.Call<int>("MyApp.Probe", "Underscored").Should().Be(2);
    }

    [Fact]
    public void CollidingPairsUsedAsNestedMemberAndCollectionElement_AreMapped()
    {
        var assembly = GeneratorTestHelper.CompileAndLoad(CollidingPairsUsedAsNestedMembers + MapperSupport);

        assembly.Call<int>("MyApp.Probe", "Buyer").Should().Be(7);
        assembly.Call<int>("MyApp.Probe", "Other").Should().Be(8);
    }

    [Fact]
    public void PairThatDoesNotCollide_KeepsItsPublicMethodBesideCollidingPairs()
    {
        var assembly = GeneratorTestHelper.CompileAndLoad(CollidingPairBesideAPlainPair);

        assembly.Call<int>("MyApp.Probe", "Plain").Should().Be(5);
    }

    [Fact]
    public void PairThatDoesNotCollide_KeepsItsPrivateMethodNamesBesideCollidingPairs()
    {
        var assembly = GeneratorTestHelper.CompileAndLoad(PlainPairCalledFromUserPartialClass);

        assembly.Call<int>("MyApp.P", "ThroughFactory").Should().Be(6);
        assembly.Call<int>("MyApp.P", "ThroughMapMethod").Should().Be(7);
    }

    [Fact]
    public void CollidingPairs_MapIntoAnExistingDestination()
    {
        var assembly = GeneratorTestHelper.CompileAndLoad(CollidingPairMappedIntoAnExistingDestination + MapperSupport);

        assembly.Call<int>("MyApp.Probe", "IntoA").Should().Be(9);
        assembly.Call<int>("MyApp.Probe", "IntoB").Should().Be(10);
    }

    [Fact]
    public void CollidingPair_HasNoPublicDirectMethod()
    {
        var assembly = GeneratorTestHelper.CompileAndLoad(DestinationsInTwoNamespaces + MapperSupport);

        assembly.GetType("MyApp.P", throwOnError: true)!
            .GetMethods(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static)
            .Select(m => m.Name)
            .Should().NotContain("MapOrderToDto");
    }
}
