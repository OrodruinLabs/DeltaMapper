namespace DeltaMapper.Benchmarks.Benchmarks;

using BenchmarkDotNet.Attributes;
using DeltaMapper;
using Models;

using DmConfig = MapperConfiguration;

/// <summary>Maps an object whose interface-typed member is mapped through the map of the instance it holds.</summary>
[MemoryDiagnoser]
public class InterfaceMemberBenchmark
{
    // Runtime-only row: it tracks the cost of the by-instance interface member path and is not a comparison.
    private InterfaceMemberSource _source = null!;
    private IMapper _deltaMapperRuntime = null!;

    [GlobalSetup]
    public void Setup()
    {
        _source = new InterfaceMemberSource { Id = 1, Shape = new RoundShape { Label = "circle" } };

        _deltaMapperRuntime = DmConfig
            .Create(cfg => cfg.AddProfile<InterfaceMemberRuntimeProfile>())
            .CreateMapper();
    }

    [Benchmark]
    public InterfaceMemberDest DeltaMapper_Runtime()
        => _deltaMapperRuntime.Map<InterfaceMemberSource, InterfaceMemberDest>(_source);
}

/// <summary>Runtime-only profile for the interface member benchmark.</summary>
public class InterfaceMemberRuntimeProfile : Profile
{
    public InterfaceMemberRuntimeProfile()
    {
        CreateMap<RoundShape, ShapeDest>();
        CreateMap<InterfaceMemberSource, InterfaceMemberDest>();
    }
}
