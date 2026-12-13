using DeltaMapper.SourceGen.Tests.Helpers;
using FluentAssertions;
using Xunit;

namespace DeltaMapper.SourceGen.Tests;

/// <summary>Compiles generated maps, runs them and checks the mapped values against the runtime's rules.</summary>
public class GeneratedMapBehaviorTests
{
    private const string NullableMembersSource = """
        using DeltaMapper;

        namespace MyApp
        {
            public class Src
            {
                public int? ToLong { get; set; }
                public int? ToInt { get; set; }
                public int? ToNullableInt { get; set; }
                public int? ToNullableLong { get; set; }
                public int FromInt { get; set; }
                public long? Narrowing { get; set; }
                public int NotWidening { get; set; }
            }

            public class Dst
            {
                public long ToLong { get; set; }
                public int ToInt { get; set; }
                public int? ToNullableInt { get; set; }
                public long? ToNullableLong { get; set; }
                public long? FromInt { get; set; }
                public int Narrowing { get; set; }
                public float NotWidening { get; set; }
            }

            [GenerateMap(typeof(Src), typeof(Dst))]
            public partial class P { }
        }
        """;

    [Fact]
    public void NullableSource_WithValue_CopiesIntoWiderAndUnwrappedMembers()
    {
        var assembly = GeneratorTestHelper.CompileAndLoad(NullableMembersSource);
        dynamic src = assembly.New("MyApp.Src");
        src.ToLong = 5;
        src.ToInt = 6;
        src.ToNullableInt = 7;
        src.ToNullableLong = 8;
        src.FromInt = 9;

        dynamic dst = assembly.Map("MyApp.P", "MapSrcToDst", (object)src);

        ((long)dst.ToLong).Should().Be(5);
        ((int)dst.ToInt).Should().Be(6);
        ((int?)dst.ToNullableInt).Should().Be(7);
        ((long?)dst.ToNullableLong).Should().Be(8);
        ((long?)dst.FromInt).Should().Be(9);
    }

    [Fact]
    public void NullableSource_WithNull_GivesDefaultForValueMembersAndNullForNullableOnes()
    {
        var assembly = GeneratorTestHelper.CompileAndLoad(NullableMembersSource);
        dynamic src = assembly.New("MyApp.Src");

        dynamic dst = assembly.Map("MyApp.P", "MapSrcToDst", (object)src);

        ((long)dst.ToLong).Should().Be(0);
        ((int)dst.ToInt).Should().Be(0);
        ((int?)dst.ToNullableInt).Should().BeNull();
        ((long?)dst.ToNullableLong).Should().BeNull();
    }

    [Fact]
    public void ConversionsTheRuntimeDoesNotMake_LeaveTheMemberAtDefault()
    {
        var assembly = GeneratorTestHelper.CompileAndLoad(NullableMembersSource);
        dynamic src = assembly.New("MyApp.Src");
        src.Narrowing = 7L;
        src.NotWidening = 3;

        dynamic dst = assembly.Map("MyApp.P", "MapSrcToDst", (object)src);

        ((int)dst.Narrowing).Should().Be(0, "long? to int narrows, which Map leaves unmapped");
        ((float)dst.NotWidening).Should().Be(0, "int to float is not one of Map's widening pairs");
    }

    private const string InheritedSource = """
        using DeltaMapper;

        namespace MyApp
        {
            public class Entity
            {
                public int Id { get; set; }
                public string Label { get; set; } = "base";
            }

            public class Customer : Entity
            {
                public string Name { get; set; } = "";
                public new string Label { get; set; } = "derived";
            }

            public class CustomerDto
            {
                public int Id { get; set; }
                public string Name { get; set; } = "";
                public string Label { get; set; } = "";
            }

            [GenerateMap(typeof(Customer), typeof(CustomerDto))]
            public partial class P { }
        }
        """;

    [Fact]
    public void ClassSource_MapsInheritedPropertiesAndTheMostDerivedDeclarationWins()
    {
        var assembly = GeneratorTestHelper.CompileAndLoad(InheritedSource);
        dynamic src = assembly.New("MyApp.Customer");
        src.Id = 4;
        src.Name = "Ada";

        dynamic dst = assembly.Map("MyApp.P", "MapCustomerToCustomerDto", (object)src);

        ((int)dst.Id).Should().Be(4, "Id is declared on the base class Entity");
        ((string)dst.Name).Should().Be("Ada");
        ((string)dst.Label).Should().Be("derived", "Customer.Label hides Entity.Label, as in the runtime");
    }

    private const string NestedStructSource = """
        using DeltaMapper;

        namespace MyApp
        {
            public class Address { public string City { get; set; } = ""; }
            public struct AddressDto { public string City { get; set; } }

            public struct Point { public int X { get; set; } }
            public struct PointDto { public int X { get; set; } }

            public class Order
            {
                public Address? Address { get; set; }
                public Point Origin { get; set; }
            }

            public class OrderDto
            {
                public AddressDto Address { get; set; }
                public PointDto Origin { get; set; }
            }

            [GenerateMap(typeof(Address), typeof(AddressDto))]
            [GenerateMap(typeof(Point), typeof(PointDto))]
            [GenerateMap(typeof(Order), typeof(OrderDto))]
            public partial class P { }
        }
        """;

    [Fact]
    public void NestedStructDestination_IsFilledFromClassAndStructSources()
    {
        var assembly = GeneratorTestHelper.CompileAndLoad(NestedStructSource);
        dynamic src = assembly.New("MyApp.Order");
        src.Address = assembly.New("MyApp.Address");
        src.Address.City = "Lima";
        dynamic origin = assembly.New("MyApp.Point");
        origin.X = 3;
        src.Origin = origin;

        dynamic dst = assembly.Map("MyApp.P", "MapOrderToOrderDto", (object)src);

        ((string)dst.Address.City).Should().Be("Lima");
        ((int)dst.Origin.X).Should().Be(3);
    }

    [Fact]
    public void NestedStructDestination_WithNullClassSource_StaysDefault()
    {
        var assembly = GeneratorTestHelper.CompileAndLoad(NestedStructSource);
        dynamic src = assembly.New("MyApp.Order");

        dynamic dst = assembly.Map("MyApp.P", "MapOrderToOrderDto", (object)src);

        ((string?)dst.Address.City).Should().BeNull("a null class source leaves the struct member at default");
    }

    [Fact]
    public void StructDestination_BuiltByTheFactory_HoldsItsNestedStructAndFlatMembers()
    {
        var assembly = GeneratorTestHelper.CompileAndLoad("""
            using DeltaMapper;

            namespace MyApp
            {
                public class Address { public string City { get; set; } = ""; }
                public struct AddressDto { public string City { get; set; } }

                public class Order { public int Id { get; set; } public Address? Address { get; set; } }
                public struct OrderDto { public int Id { get; set; } public AddressDto Address { get; set; } }

                [GenerateMap(typeof(Address), typeof(AddressDto))]
                [GenerateMap(typeof(Order), typeof(OrderDto))]
                public partial class P { }
            }
            """);
        dynamic src = assembly.New("MyApp.Order");
        src.Id = 8;
        src.Address = assembly.New("MyApp.Address");
        src.Address.City = "Cusco";

        dynamic dst = assembly.Map("MyApp.P", "MapOrderToOrderDto", (object)src);

        ((int)dst.Id).Should().Be(8);
        ((string)dst.Address.City).Should().Be("Cusco");
    }

    private const string StructMembersSource = """
        using System;
        using DeltaMapper;

        namespace MyApp
        {
            public class Src
            {
                public Guid? Key { get; set; }
                public DateTimeOffset? CreatedAt { get; set; }
                public Guid Same { get; set; }
            }

            public class Dst
            {
                public Guid Key { get; set; }
                public DateTimeOffset CreatedAt { get; set; }
                public Guid Same { get; set; }
            }

            [GenerateMap(typeof(Src), typeof(Dst))]
            public partial class P { }
        }
        """;

    [Fact]
    public void StructMembersWithoutASpecialType_AreCopiedAndUnwrapped()
    {
        var assembly = GeneratorTestHelper.CompileAndLoad(StructMembersSource);
        var key = Guid.NewGuid();
        var createdAt = new DateTimeOffset(2026, 12, 13, 8, 30, 0, TimeSpan.FromHours(-5));
        dynamic src = assembly.New("MyApp.Src");
        src.Key = key;
        src.CreatedAt = createdAt;
        src.Same = key;

        dynamic dst = assembly.Map("MyApp.P", "MapSrcToDst", (object)src);

        ((Guid)dst.Key).Should().Be(key);
        ((DateTimeOffset)dst.CreatedAt).Should().Be(createdAt);
        ((Guid)dst.Same).Should().Be(key);
    }

    [Fact]
    public void StructMembersWithoutASpecialType_GiveDefaultForANullSource()
    {
        var assembly = GeneratorTestHelper.CompileAndLoad(StructMembersSource);
        dynamic src = assembly.New("MyApp.Src");

        dynamic dst = assembly.Map("MyApp.P", "MapSrcToDst", (object)src);

        ((Guid)dst.Key).Should().Be(Guid.Empty);
        ((DateTimeOffset)dst.CreatedAt).Should().Be(default(DateTimeOffset));
    }

    [Fact]
    public void StructElements_OfAListPair_AreMapped()
    {
        var assembly = GeneratorTestHelper.CompileAndLoad("""
            using System.Collections.Generic;
            using DeltaMapper;

            namespace MyApp
            {
                public struct Point { public int X { get; set; } }
                public struct PointDto { public int X { get; set; } }
                public class Path { public List<Point> Points { get; set; } = new(); }
                public class PathDto { public List<PointDto> Points { get; set; } = new(); }

                [GenerateMap(typeof(Point), typeof(PointDto))]
                [GenerateMap(typeof(Path), typeof(PathDto))]
                public partial class P { }
            }
            """);
        dynamic src = assembly.New("MyApp.Path");
        dynamic point = assembly.New("MyApp.Point");
        point.X = 5;
        src.Points.Add(point);

        dynamic dst = assembly.Map("MyApp.P", "MapPathToPathDto", (object)src);

        ((int)dst.Points[0].X).Should().Be(5);
    }

    [Fact]
    public void ClassDestination_ReceivesItsInheritedWritableProperties()
    {
        var assembly = GeneratorTestHelper.CompileAndLoad("""
            using DeltaMapper;

            namespace MyApp
            {
                public class Src { public int Id { get; set; } public string Name { get; set; } = ""; }
                public class EntityDto { public int Id { get; set; } }
                public class CustomerDto : EntityDto { public string Name { get; set; } = ""; }

                [GenerateMap(typeof(Src), typeof(CustomerDto))]
                public partial class P { }
            }
            """);
        dynamic src = assembly.New("MyApp.Src");
        src.Id = 12;
        src.Name = "Ada";

        dynamic dst = assembly.Map("MyApp.P", "MapSrcToCustomerDto", (object)src);

        ((int)dst.Id).Should().Be(12, "Id is declared on the destination's base class");
        ((string)dst.Name).Should().Be("Ada");
    }

    private const string SameTypeClassSource = """
        using DeltaMapper;

        namespace MyApp
        {
            public class Address { public string City { get; set; } = ""; }

            public class Src { public Address? Home { get; set; } }

            public class Dst { public Address? Home { get; set; } = new Address { City = "initializer" }; }

            [GenerateMap(typeof(Src), typeof(Dst))]
            public partial class P { }
        }
        """;

    [Fact]
    public void SameTypeClassMember_WithoutAPair_CopiesTheSourceReference()
    {
        var assembly = GeneratorTestHelper.CompileAndLoad(SameTypeClassSource);
        dynamic src = assembly.New("MyApp.Src");
        src.Home = assembly.New("MyApp.Address");
        src.Home.City = "Lima";

        dynamic dst = assembly.Map("MyApp.P", "MapSrcToDst", (object)src);

        ((object)dst.Home).Should().BeSameAs((object)src.Home, "Map copies a same-type reference as it is");
    }

    [Fact]
    public void SameTypeClassMember_WithANullSource_KeepsTheDestinationInitializer()
    {
        var assembly = GeneratorTestHelper.CompileAndLoad(SameTypeClassSource);
        dynamic src = assembly.New("MyApp.Src");

        dynamic dst = assembly.Map("MyApp.P", "MapSrcToDst", (object)src);

        ((string)dst.Home.City).Should().Be("initializer", "a null source leaves the destination member as it is");
    }
}
