namespace DeltaMapper.Benchmarks.Benchmarks;

using BenchmarkDotNet.Attributes;
using DeltaMapper;
using Competitors;
using Models;

using AmMapper = AutoMapper.IMapper;
using DmConfig = MapperConfiguration;

[MemoryDiagnoser]
public class CtorBenchmark
{
    // No source-generated row: the generator cannot yet build a destination without a parameterless constructor (#54).
    private CtorSource _source = null!;

    private IMapper _deltaMapperRuntime = null!;
    private AmMapper _autoMapper = null!;

    [GlobalSetup]
    public void Setup()
    {
        _source = new CtorSource
        {
            Id = 1,
            Name = "Alice",
            Email = "alice@example.com",
            Age = 30,
        };

        _deltaMapperRuntime = DmConfig
            .Create(cfg => cfg.AddProfile<CtorRuntimeProfile>())
            .CreateMapper();

        _autoMapper = AutoMapperSetup.CreateMapper();
    }

    [Benchmark(Baseline = true)]
    public CtorDest HandWritten() => HandWrittenMapper.MapCtor(_source);

    [Benchmark]
    public CtorDest Mapperly() => MapperlyMapper.MapCtor(_source);

    [Benchmark]
    public CtorDest AutoMapper() => _autoMapper.Map<CtorSource, CtorDest>(_source);

    [Benchmark]
    public CtorDest DeltaMapper_Runtime() => _deltaMapperRuntime.Map<CtorSource, CtorDest>(_source);
}

/// <summary>Runtime-only profile for the constructor benchmark.</summary>
public class CtorRuntimeProfile : Profile
{
    public CtorRuntimeProfile() => CreateMap<CtorSource, CtorDest>();
}
