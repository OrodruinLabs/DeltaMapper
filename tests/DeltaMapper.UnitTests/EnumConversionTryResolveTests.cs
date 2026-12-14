using DeltaMapper.Runtime;
using FluentAssertions;
using Xunit;

namespace DeltaMapper.UnitTests;

/// <summary>TryResolveEnumValue and ResolveEnumValue agree: one value, or a failure for one name.</summary>
public class EnumConversionTryResolveTests
{
    public enum Colour { Red, Green, Blue }
    public enum Shade { Red, Green }
    [Flags] public enum Allowed { None = 0, Read = 1, Write = 2, Execute = 4 }
    [Flags] public enum Granted { None = 0, Read = 1, Write = 2 }

    private static bool TryResolve(object value, Type destination, out object? resolved, out string name)
        => EnumConversion.TryResolveEnumValue(value, EnumConversion.GetOrCreateEnumNameMap(destination), destination, out resolved, out name);

    private static object? Resolve(object value, Type destination)
        => EnumConversion.ResolveEnumValue(value, EnumConversion.GetOrCreateEnumNameMap(destination), destination, false, "Prop");

    private static void AssertResolves(object value, Type destination, object expected, string expectedName)
    {
        var found = TryResolve(value, destination, out var resolved, out var name);

        found.Should().BeTrue();
        resolved.Should().Be(expected);
        name.Should().Be(expectedName);
        Resolve(value, destination).Should().Be(expected);
    }

    private static void AssertFails(object value, Type destination, string expectedName)
    {
        var found = TryResolve(value, destination, out _, out var name);

        found.Should().BeFalse();
        name.Should().Be(expectedName);
        var resolve = () => Resolve(value, destination);
        resolve.Should().Throw<DeltaMapperException>();
    }

    [Fact]
    public void ZeroValuedNameTheDestinationHas_ResolvesIt()
        => AssertResolves(Colour.Red, typeof(Shade), Shade.Red, "Red");

    [Fact]
    public void NameTheDestinationHas_ResolvesIt()
        => AssertResolves(Colour.Green, typeof(Shade), Shade.Green, "Green");

    [Fact]
    public void NameTheDestinationLacks_FailsAndNamesTheValue()
        => AssertFails(Colour.Blue, typeof(Shade), "Blue");

    [Fact]
    public void NumberNoNameCoversInAPlainEnum_FailsAndNamesTheNumber()
        => AssertFails((Colour)7, typeof(Shade), "7");

    [Fact]
    public void FlagsTheDestinationComposesFromItsNames_ResolvesTheComposite()
        => AssertResolves(Allowed.Read | Allowed.Write, typeof(Granted), Granted.Read | Granted.Write, "Read, Write");

    [Fact]
    public void FlagsWithAPartTheDestinationLacks_FailsAndNamesTheComposite()
        => AssertFails(Allowed.Read | Allowed.Execute, typeof(Granted), "Read, Execute");

    [Fact]
    public void NumberNoNameCoversInAFlagsEnum_FailsAndNamesTheNumber()
        => AssertFails((Allowed)8, typeof(Granted), "8");
}
