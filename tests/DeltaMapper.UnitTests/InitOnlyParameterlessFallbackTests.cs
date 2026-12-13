using DeltaMapper.Configuration;
using FluentAssertions;
using Xunit;

namespace DeltaMapper.UnitTests;

/// <summary>An init member on a type with no public constructor falls back to its parameterless constructor.</summary>
public class InitOnlyParameterlessFallbackTests
{
    public class PtDto { public int Id { get; set; } public string Name { get; set; } = ""; }
    public class OrderDto { public string Name { get; set; } = ""; }
    public class EmptyDto { public int Other { get; set; } }

    public struct Pt { public int Id { get; init; } public string Name { get; init; } }

    public class PrivateCtorOrder
    {
        private PrivateCtorOrder() { }
        public static PrivateCtorOrder Named(string name) => new() { Name = name };
        public string Name { get; init; } = "";
    }

    public class UnresolvableCtorOrder
    {
        public UnresolvableCtorOrder(int missing) => Missing = missing;
        public int Missing { get; }
        public string Name { get; init; } = "";
    }

    public class PublicUnresolvableAndPrivateCtorOrder
    {
        private PublicUnresolvableAndPrivateCtorOrder() { }
        public PublicUnresolvableAndPrivateCtorOrder(int missing) => Missing = missing;
        public int Missing { get; }
        public string Name { get; init; } = "";
    }

    public readonly record struct Coordinate(int X, int Y);

    public abstract class AbstractOrder
    {
        protected AbstractOrder() { }
        public string Name { get; init; } = "";
    }

    private sealed class MapsProfile : Profile
    {
        public MapsProfile(Action<MapsProfile> configure) => configure(this);
        public void Add<TSrc, TDst>() => CreateMap<TSrc, TDst>();
    }

    private static MapperConfiguration ConfigurationFor<TSrc, TDst>()
        => MapperConfiguration.Create(cfg => cfg.AddProfile(new MapsProfile(p => p.Add<TSrc, TDst>())));

    private static IMapper MapperFor<TSrc, TDst>() => ConfigurationFor<TSrc, TDst>().CreateMapper();

    [Fact]
    public void ProjectTo_InitOnlyStructWithoutAConstructor_FillsTheStruct()
    {
        var source = new[] { new PtDto { Id = 7, Name = "n" } }.AsQueryable();

        var result = MapperFor<PtDto, Pt>().ProjectTo<PtDto, Pt>(source).Single();

        result.Id.Should().Be(7);
        result.Name.Should().Be("n");
    }

    [Fact]
    public void Map_InitOnlyClassWithAPrivateParameterlessConstructor_FillsTheMembers()
    {
        var result = MapperFor<OrderDto, PrivateCtorOrder>().Map<OrderDto, PrivateCtorOrder>(new OrderDto { Name = "n" });

        result.Name.Should().Be("n");
    }

    [Fact]
    public void Map_WithAnExistingInitOnlyClass_ReturnsANewInstanceAndLeavesTheExistingOne()
    {
        var existing = PrivateCtorOrder.Named("old");

        var result = MapperFor<OrderDto, PrivateCtorOrder>().Map(new OrderDto { Name = "new" }, existing);

        result.Should().NotBeSameAs(existing);
        result.Name.Should().Be("new");
        existing.Name.Should().Be("old");
    }

    [Fact]
    public void Patch_InitOnlyClassWithAPrivateParameterlessConstructor_ReturnsANewInstanceWithTheChange()
    {
        var existing = PrivateCtorOrder.Named("old");

        var diff = MapperFor<OrderDto, PrivateCtorOrder>().Patch(new OrderDto { Name = "new" }, existing);

        diff.Result.Should().NotBeSameAs(existing);
        diff.Result.Name.Should().Be("new");
        existing.Name.Should().Be("old");
        diff.Changes.Should().ContainSingle(c => c.PropertyName == "Name");
    }

    [Fact]
    public void ProjectTo_InitOnlyClassWithAPrivateParameterlessConstructor_FillsTheMembers()
    {
        var source = new[] { new OrderDto { Name = "n" } }.AsQueryable();

        var result = MapperFor<OrderDto, PrivateCtorOrder>().ProjectTo<OrderDto, PrivateCtorOrder>(source).Single();

        result.Name.Should().Be("n");
    }

    [Fact]
    public void AssertConfigurationIsValid_UnmappedInitMemberOnAFallbackType_IsReported()
    {
        var act = () => ConfigurationFor<EmptyDto, PrivateCtorOrder>().AssertConfigurationIsValid();

        act.Should().Throw<Exception>().WithMessage("*Unmapped property 'Name'*PrivateCtorOrder*");
    }

    [Fact]
    public void Build_InitOnlyClassWhoseOnlyPublicConstructorDoesNotResolve_StillThrows()
    {
        var act = () => MapperFor<OrderDto, UnresolvableCtorOrder>();

        act.Should().Throw<DeltaMapperException>().WithMessage("*Unresolved parameters*missing*");
    }

    [Fact]
    public void Build_InitOnlyClassWithAnUnresolvablePublicConstructorAndAPrivateOne_StillThrows()
    {
        var act = () => MapperFor<OrderDto, PublicUnresolvableAndPrivateCtorOrder>();

        act.Should().Throw<DeltaMapperException>().WithMessage("*Unresolved parameters*missing*");
    }

    [Fact]
    public void Build_RecordStructWhoseConstructorParametersHaveNoSource_StillThrows()
    {
        var act = () => MapperFor<OrderDto, Coordinate>();

        act.Should().Throw<DeltaMapperException>().WithMessage("*Unresolved parameters*X*Y*");
    }

    [Fact]
    public void Build_AbstractInitOnlyClassWithAProtectedConstructor_StillThrows()
    {
        var act = () => MapperFor<OrderDto, AbstractOrder>();

        act.Should().Throw<DeltaMapperException>().WithMessage("*AbstractOrder*no public constructor*");
    }
}
