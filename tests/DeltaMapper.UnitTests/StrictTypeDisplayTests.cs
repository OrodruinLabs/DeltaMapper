using DeltaMapper.Configuration.Strict;
using FluentAssertions;
using Xunit;

namespace DeltaMapper.UnitTests;

/// <summary>The strict rules print a type the way the person who wrote it would.</summary>
public class StrictTypeDisplayTests
{
    public class Outer<TOuter>
    {
        public class Inner<TInner>;

        public class PlainInner;
    }

    public class Order;

    [Fact]
    public void Name_AGenericNestedInAGeneric_KeepsEachTypesOwnArguments()
        => TypeDisplay.Name(typeof(Outer<Order>.Inner<string>)).Should().Be("Outer<Order>.Inner<String>");

    [Fact]
    public void Name_ANonGenericNestedInAGeneric_NamesTheGenericOuterType()
        => TypeDisplay.Name(typeof(Outer<Order>.PlainInner)).Should().Be("Outer<Order>.PlainInner");

    [Fact]
    public void Name_ANullableValueType_IsPrintedWithAQuestionMark()
        => TypeDisplay.Name(typeof(int?)).Should().Be("Int32?");

    [Fact]
    public void Name_ANullableInsideAGeneric_IsPrintedWithAQuestionMark()
        => TypeDisplay.Name(typeof(List<int?>)).Should().Be("List<Int32?>");

    [Fact]
    public void Name_AnArrayOfAGeneric_NamesTheElementAndTheBrackets()
        => TypeDisplay.Name(typeof(List<int>[])).Should().Be("List<Int32>[]");

    [Fact]
    public void Name_AnArrayOfNullables_NamesTheElementAndTheBrackets()
        => TypeDisplay.Name(typeof(int?[])).Should().Be("Int32?[]");

    [Fact]
    public void Name_ARankTwoArrayOfAGenericNestedInAGeneric_NamesTheElementAndTheBrackets()
        => TypeDisplay.Name(typeof(Outer<Order>.Inner<string>[,])).Should().Be("Outer<Order>.Inner<String>[,]");

    [Fact]
    public void Name_AByRefAndAPointerOfAGeneric_NameTheElementAndTheSuffix()
    {
        TypeDisplay.Name(typeof(List<int>).MakeByRefType()).Should().Be("List<Int32>&");
        TypeDisplay.Name(typeof(int).MakePointerType()).Should().Be("Int32*");
    }

    [Fact]
    public void Name_ATypeNestedInAClass_IsItsSimpleName()
        => TypeDisplay.Name(typeof(Order)).Should().Be("Order");
}
