using System.Reflection;
using FluentAssertions;
using Xunit;
using static DeltaMapper.UnitTests.TestMappers;

namespace DeltaMapper.UnitTests;

/// <summary>Pins that one mapper maps many distinct pairs through <see cref="IMapper.Map{TSource, TDestination}(TSource)"/>.</summary>
public class PairRoutesGrowthTests
{
    private static readonly Type[] Markers =
        [typeof(int), typeof(long), typeof(short), typeof(byte), typeof(uint), typeof(ulong), typeof(ushort), typeof(sbyte)];

    private static readonly MethodInfo RegisterPair = PairMethod(nameof(Register));
    private static readonly MethodInfo MapPair = PairMethod(nameof(MapAndCheck));

    [Fact]
    public void Map_SixtyFourDistinctPairsOnOneMapper_EachCallReturnsItsOwnResult()
    {
        var pairs = Markers.SelectMany(first => Markers.Select(second => (first, second))).ToArray();
        var mapper = MapperFor(maps =>
        {
            foreach (var (first, second) in pairs)
                RegisterPair.MakeGenericMethod(first, second).Invoke(null, [maps]);
        });

        pairs.Should().HaveCount(64);
        foreach (var (first, second) in pairs)
            MapPair.MakeGenericMethod(first, second).Invoke(null, [mapper]);
    }

    private static void Register<TFirst, TSecond>(MapsProfile maps) => maps.Add<Src<TFirst, TSecond>, Dst<TFirst, TSecond>>();

    private static void MapAndCheck<TFirst, TSecond>(IMapper mapper)
    {
        var destination = mapper.Map<Src<TFirst, TSecond>, Dst<TFirst, TSecond>>(new Src<TFirst, TSecond> { Name = "n" });

        destination.Name.Should().Be("n");
    }

    private static MethodInfo PairMethod(string name)
        => typeof(PairRoutesGrowthTests).GetMethod(name, BindingFlags.NonPublic | BindingFlags.Static)!;

    public sealed class Src<TFirst, TSecond>
    {
        public string Name { get; set; } = "";
    }

    public sealed class Dst<TFirst, TSecond>
    {
        public string Name { get; set; } = "";
    }
}
