# DeltaMapper Benchmark Results

These benchmarks compare DeltaMapper's three call paths against Mapperly, AutoMapper and hand-written code:

- **DeltaMapper_DirectCall** — calling a `[GenerateMap]` method directly (`FlatGenProfile.MapFlatSourceToFlatDest(src)`)
- **DeltaMapper_SourceGen** — `mapper.Map<TSrc, TDst>(src)` served by `[GenerateMap]` generated code
- **DeltaMapper_Runtime** — `mapper.Map<TSrc, TDst>(src)` with a runtime `Profile`, compiled when the configuration is built

---

## Environment

Measured on 2026-12-14 with DeltaMapper at commit 73c6d33 (version 1.3.2 plus the changes listed under Unreleased in the [changelog](CHANGELOG.md)).

Each table comes from one run of the `benchmarks.yml` workflow on a GitHub-hosted runner, with BenchmarkDotNet's default job, and lists its own environment.

The peers are Mapperly 4.3.1 and AutoMapper 14.0.0. The runs used different CPUs: compare rows within a table, not across tables.

Results depend on hardware and load. Run the suite on your own machine for numbers that matter to you (see [Run locally](#run-locally)).

---

## Results

### Flat object (5 properties)

[Run 49324725815](https://github.com/OrodruinLabs/DeltaMapper/actions/runs/49324725815) on a GitHub-hosted runner.

```
BenchmarkDotNet v0.15.8, Linux Ubuntu 26.04.1 LTS (Resolute Raccoon)
Intel Xeon 6975P-C 2.70GHz, 1 CPU, 4 logical and 2 physical cores
.NET SDK 11.0.101
  [Host]     : .NET 10.0.16 (10.0.16, 10.0.1626.57010), X64 RyuJIT x86-64-v4
  DefaultJob : .NET 10.0.16 (10.0.16, 10.0.1626.57010), X64 RyuJIT x86-64-v4
```

| Method | Mean | Error | StdDev | Allocated |
|--------|-----:|------:|-------:|----------:|
| HandWritten | 8.534 ns | 0.2096 ns | 0.3833 ns | 48 B |
| Mapperly | 8.832 ns | 0.1915 ns | 0.3955 ns | 48 B |
| DeltaMapper_DirectCall | 9.814 ns | 0.2429 ns | 0.2272 ns | 48 B |
| DeltaMapper_SourceGen | 17.130 ns | 0.3868 ns | 0.6774 ns | 48 B |
| DeltaMapper_Runtime | 19.166 ns | 0.1237 ns | 0.1157 ns | 48 B |
| AutoMapper | 41.991 ns | 0.2531 ns | 0.2368 ns | 48 B |

---

### Nested object (parent + `Address` child)

[Run 49324990862](https://github.com/OrodruinLabs/DeltaMapper/actions/runs/49324990862) on a GitHub-hosted runner.

```
BenchmarkDotNet v0.15.8, Linux Ubuntu 26.04.1 LTS (Resolute Raccoon)
AMD EPYC 9V45 4.30GHz, 1 CPU, 4 logical and 2 physical cores
.NET SDK 11.0.101
  [Host]     : .NET 10.0.16 (10.0.16, 10.0.1626.57010), X64 RyuJIT x86-64-v4
  DefaultJob : .NET 10.0.16 (10.0.16, 10.0.1626.57010), X64 RyuJIT x86-64-v4
```

| Method | Mean | Error | StdDev | Allocated |
|--------|-----:|------:|-------:|----------:|
| DeltaMapper_DirectCall | 16.79 ns | 0.368 ns | 0.344 ns | 120 B |
| Mapperly | 16.94 ns | 0.370 ns | 0.440 ns | 120 B |
| HandWritten | 16.95 ns | 0.363 ns | 0.340 ns | 120 B |
| DeltaMapper_SourceGen | 20.11 ns | 0.438 ns | 0.767 ns | 120 B |
| DeltaMapper_Runtime | 26.35 ns | 0.562 ns | 0.923 ns | 120 B |
| AutoMapper | 40.84 ns | 0.847 ns | 0.792 ns | 120 B |

---

### Collection (10 items)

[Run 49324493777](https://github.com/OrodruinLabs/DeltaMapper/actions/runs/49324493777) on a GitHub-hosted runner.

```
BenchmarkDotNet v0.15.8, Linux Ubuntu 26.04.1 LTS (Resolute Raccoon)
AMD EPYC 7763 2.64GHz, 1 CPU, 4 logical and 2 physical cores
.NET SDK 11.0.101
  [Host]     : .NET 10.0.16 (10.0.16, 10.0.1626.57010), X64 RyuJIT x86-64-v3
  DefaultJob : .NET 10.0.16 (10.0.16, 10.0.1626.57010), X64 RyuJIT x86-64-v3
```

| Method | Mean | Error | StdDev | Allocated |
|--------|-----:|------:|-------:|----------:|
| DeltaMapper_DirectCall | 120.3 ns | 1.06 ns | 0.99 ns | 520 B |
| DeltaMapper_SourceGen | 130.0 ns | 1.43 ns | 1.34 ns | 520 B |
| HandWritten | 131.5 ns | 1.08 ns | 0.96 ns | 520 B |
| Mapperly | 133.2 ns | 1.33 ns | 1.25 ns | 520 B |
| DeltaMapper_Runtime | 278.0 ns | 4.23 ns | 3.95 ns | 568 B |
| AutoMapper | 282.1 ns | 0.85 ns | 0.66 ns | 712 B |

The HandWritten row copies lists with a presized loop.

---

### Constructor destination (4 constructor parameters)

[Run 49324510750](https://github.com/OrodruinLabs/DeltaMapper/actions/runs/49324510750) on a GitHub-hosted runner.

```
BenchmarkDotNet v0.15.8, Linux Ubuntu 26.04.1 LTS (Resolute Raccoon)
AMD EPYC 9V45 4.38GHz, 1 CPU, 4 logical and 2 physical cores
.NET SDK 11.0.101
  [Host]     : .NET 10.0.16 (10.0.16, 10.0.1626.57010), X64 RyuJIT x86-64-v4
  DefaultJob : .NET 10.0.16 (10.0.16, 10.0.1626.57010), X64 RyuJIT x86-64-v4
```

| Method | Mean | Error | StdDev | Allocated |
|--------|-----:|------:|-------:|----------:|
| HandWritten | 6.134 ns | 0.1241 ns | 0.1100 ns | 40 B |
| Mapperly | 6.243 ns | 0.1646 ns | 0.2361 ns | 40 B |
| DeltaMapper_Runtime | 13.309 ns | 0.3063 ns | 0.3405 ns | 40 B |
| AutoMapper | 31.288 ns | 0.6618 ns | 0.7621 ns | 40 B |

---

### Recursive tree (depth 3, three children per node)

[Run 49324531130](https://github.com/OrodruinLabs/DeltaMapper/actions/runs/49324531130) on a GitHub-hosted runner.

```
BenchmarkDotNet v0.15.8, Linux Ubuntu 26.04.1 LTS (Resolute Raccoon)
Intel Xeon 6973P-C 4.08GHz, 1 CPU, 4 logical and 2 physical cores
.NET SDK 11.0.101
  [Host]     : .NET 10.0.16 (10.0.16, 10.0.1626.57010), X64 RyuJIT x86-64-v4
  DefaultJob : .NET 10.0.16 (10.0.16, 10.0.1626.57010), X64 RyuJIT x86-64-v4
```

| Method | Mean | Error | StdDev | Allocated |
|--------|-----:|------:|-------:|----------:|
| HandWritten | 1.182 us | 0.0221 us | 0.0217 us | 4.67 KB |
| DeltaMapper_SourceGen | 1.228 us | 0.0189 us | 0.0167 us | 4.67 KB |
| Mapperly | 1.487 us | 0.0295 us | 0.0451 us | 5.18 KB |
| DeltaMapper_Runtime | 2.825 us | 0.0564 us | 0.1017 us | 10.43 KB |
| AutoMapper | 4.578 us | 0.0909 us | 0.1443 us | 10.53 KB |

The HandWritten row copies lists with a presized loop.

---

### Patch (map and compute a `MappingDiff<T>`)

[Run 49324548166](https://github.com/OrodruinLabs/DeltaMapper/actions/runs/49324548166) on a GitHub-hosted runner.

```
BenchmarkDotNet v0.15.8, Linux Ubuntu 26.04.1 LTS (Resolute Raccoon)
AMD EPYC 9V74 2.87GHz, 1 CPU, 4 logical and 2 physical cores
.NET SDK 11.0.101
  [Host]     : .NET 10.0.16 (10.0.16, 10.0.1626.57010), X64 RyuJIT x86-64-v3
  DefaultJob : .NET 10.0.16 (10.0.16, 10.0.1626.57010), X64 RyuJIT x86-64-v3
```

| Method | Mean | Error | StdDev | Allocated |
|--------|-----:|------:|-------:|----------:|
| HandWritten_Overwrite | 14.18 ns | 0.156 ns | 0.146 ns | 48 B |
| AutoMapper_Map | 71.56 ns | 0.389 ns | 0.364 ns | 48 B |
| DeltaMapper_Patch_Runtime | 251.21 ns | 1.865 ns | 1.654 ns | 680 B |
| DeltaMapper_Patch_SourceGen | 271.62 ns | 3.051 ns | 2.704 ns | 680 B |

`Patch` maps **and** returns a structured `MappingDiff<T>` with per-property changes. The hand-written and AutoMapper rows are plain overwrites, for reference.

---

### Interface-typed member

[Run 49324566160](https://github.com/OrodruinLabs/DeltaMapper/actions/runs/49324566160) on a GitHub-hosted runner.

```
BenchmarkDotNet v0.15.8, Linux Ubuntu 26.04.1 LTS (Resolute Raccoon)
INTEL XEON PLATINUM 8573C 2.87GHz, 1 CPU, 4 logical and 2 physical cores
.NET SDK 11.0.101
  [Host]     : .NET 10.0.16 (10.0.16, 10.0.1626.57010), X64 RyuJIT x86-64-v4
  DefaultJob : .NET 10.0.16 (10.0.16, 10.0.1626.57010), X64 RyuJIT x86-64-v4
```

| Method | Mean | Error | StdDev | Allocated |
|--------|-----:|------:|-------:|----------:|
| DeltaMapper_Runtime | 161.3 ns | 2.18 ns | 1.93 ns | 344 B |

---

## Choosing a call path

| Path | Call | Flat mean | When |
|------|------|----------:|------|
| Direct call | `FlatGenProfile.MapFlatSourceToFlatDest(src)` | 9.814 ns | Hot paths; no middleware, hooks or DI |
| Generated, through `IMapper` | `mapper.Map<Src, Dest>(src)` with `[GenerateMap]` | 17.130 ns | DI, `Patch`, one API for everything |
| Runtime profile | `mapper.Map<Src, Dest>(src)` with a `Profile` | 19.166 ns | Full feature set (`ForMember`, hooks, `IncludeMembers`, `ProjectTo`), no code generation |

---

## Run locally

```bash
cd tests/DeltaMapper.Benchmarks
dotnet run -c Release -- --filter '*'
```

Run one scenario:

```bash
dotnet run -c Release -- --filter '*FlatObject*'
dotnet run -c Release -- --filter '*NestedObject*'
dotnet run -c Release -- --filter '*Collection*'
dotnet run -c Release -- --filter '*Ctor*'
dotnet run -c Release -- --filter '*Recursive*'
dotnet run -c Release -- --filter '*Patch*'
dotnet run -c Release -- --filter '*InterfaceMember*'
```

Close other applications first for stable results.

---

## Methodology

- **Framework**: [BenchmarkDotNet](https://github.com/dotnet/BenchmarkDotNet), default job
- **Memory**: `[MemoryDiagnoser]` reports allocated bytes per operation
- **Build**: Release configuration
- **Isolation**: each library uses its own mapper instance, created once in `[GlobalSetup]`
- **Statistics**: `Mean`; `Error` is half of the 99.9% confidence interval; `StdDev` is the standard deviation of the measurements

---

## See Also

- [README.md](README.md) — overview, install instructions, and quick start
- `tests/DeltaMapper.Benchmarks/` — benchmark source code
