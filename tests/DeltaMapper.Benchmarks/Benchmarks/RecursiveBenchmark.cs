namespace DeltaMapper.Benchmarks.Benchmarks;

using BenchmarkDotNet.Attributes;
using DeltaMapper;
using Competitors;
using Models;

using AmMapper = AutoMapper.IMapper;
using DmConfig = MapperConfiguration;

[MemoryDiagnoser]
public class RecursiveBenchmark
{
    private const int TreeDepth = 3;
    private const int TreeFanOut = 3;

    private TreeSource _source = null!;

    private IMapper _deltaMapperRuntime = null!;
    private IMapper _deltaMapperSourceGen = null!;
    private AmMapper _autoMapper = null!;

    [GlobalSetup]
    public void Setup()
    {
        _source = BuildTree(TreeDepth, TreeFanOut);

        _deltaMapperRuntime = DmConfig
            .Create(cfg => cfg.AddProfile<RecursiveRuntimeProfile>())
            .CreateMapper();

        // Source-gen path: [ModuleInitializer] has already populated GeneratedMapRegistry
        _deltaMapperSourceGen = DmConfig
            .Create(cfg => cfg.AddProfile<SourceGenHostProfile>())
            .CreateMapper();

        _autoMapper = AutoMapperSetup.CreateMapper();
    }

    private static TreeSource BuildTree(int depth, int fanOut) => new()
    {
        Id = depth,
        Name = $"Node {depth}",
        Children = depth == 0
            ? []
            : Enumerable.Range(0, fanOut).Select(_ => BuildTree(depth - 1, fanOut)).ToList(),
    };

    [Benchmark(Baseline = true)]
    public TreeDest HandWritten() => HandWrittenMapper.MapTree(_source);

    [Benchmark]
    public TreeDest Mapperly() => MapperlyMapper.MapTree(_source);

    [Benchmark]
    public TreeDest AutoMapper() => _autoMapper.Map<TreeSource, TreeDest>(_source);

    [Benchmark]
    public TreeDest DeltaMapper_Runtime() => _deltaMapperRuntime.Map<TreeSource, TreeDest>(_source);

    [Benchmark]
    public TreeDest DeltaMapper_SourceGen() => _deltaMapperSourceGen.Map<TreeSource, TreeDest>(_source);
}

/// <summary>Runtime-only profile for the recursive benchmark.</summary>
public class RecursiveRuntimeProfile : Profile
{
    public RecursiveRuntimeProfile() => CreateMap<TreeSource, TreeDest>();
}
