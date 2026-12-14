# DeltaMapper Benchmark Results

These benchmarks compare DeltaMapper's three call paths against Mapperly, AutoMapper and hand-written code:

- **DeltaMapper_DirectCall** — calling a `[GenerateMap]` method directly (`FlatGenProfile.MapFlatSourceToFlatDest(src)`)
- **DeltaMapper_SourceGen** — `mapper.Map<TSrc, TDst>(src)` served by `[GenerateMap]` generated code
- **DeltaMapper_Runtime** — `mapper.Map<TSrc, TDst>(src)` with a runtime `Profile`, compiled when the configuration is built

---

## Environment

Measured on 2026-12-14 with DeltaMapper at commit 5bffc17 (version 1.3.2 plus the changes listed under Unreleased in the [changelog](CHANGELOG.md)).

Each table comes from one run of the `benchmarks.yml` workflow on a GitHub-hosted runner, with BenchmarkDotNet's default job, and lists its own environment. The runs used different CPUs: compare rows within a table, not across tables.

Results depend on hardware and load. Run the suite on your own machine for numbers that matter to you (see [Run locally](#run-locally)).

---

## Results

### Flat object (5 properties)

[Run 49310276525](https://github.com/OrodruinLabs/DeltaMapper/actions/runs/49310276525) on a GitHub-hosted runner.

```
BenchmarkDotNet v0.15.8, Linux Ubuntu 26.04.1 LTS (Resolute Raccoon)
AMD EPYC 9V45 4.53GHz, 1 CPU, 4 logical and 2 physical cores
.NET SDK 11.0.101
  [Host]     : .NET 10.0.16 (10.0.16, 10.0.1626.57010), X64 RyuJIT x86-64-v4
  DefaultJob : .NET 10.0.16 (10.0.16, 10.0.1626.57010), X64 RyuJIT x86-64-v4
```

| Method | Mean | Error | StdDev | Allocated |
|--------|-----:|------:|-------:|----------:|
| Mapperly | 5.848 ns | 0.1017 ns | 0.0951 ns | 48 B |
| DeltaMapper_DirectCall | 5.910 ns | 0.1444 ns | 0.1280 ns | 48 B |
| HandWritten | 5.925 ns | 0.1499 ns | 0.1540 ns | 48 B |
| DeltaMapper_SourceGen | 9.344 ns | 0.2255 ns | 0.2932 ns | 48 B |
| DeltaMapper_Runtime | 12.531 ns | 0.1488 ns | 0.1319 ns | 48 B |
| AutoMapper | 29.217 ns | 0.2984 ns | 0.2791 ns | 48 B |

---

### Nested object (parent + `Address` child)

[Run 49310283560](https://github.com/OrodruinLabs/DeltaMapper/actions/runs/49310283560) on a GitHub-hosted runner.

```
BenchmarkDotNet v0.15.8, Linux Ubuntu 26.04.1 LTS (Resolute Raccoon)
Intel Xeon 6975P-C 2.70GHz, 1 CPU, 4 logical and 2 physical cores
.NET SDK 11.0.101
  [Host]     : .NET 10.0.16 (10.0.16, 10.0.1626.57010), X64 RyuJIT x86-64-v4
  DefaultJob : .NET 10.0.16 (10.0.16, 10.0.1626.57010), X64 RyuJIT x86-64-v4
```

| Method | Mean | Error | StdDev | Allocated |
|--------|-----:|------:|-------:|----------:|
| DeltaMapper_DirectCall | 25.61 ns | 0.511 ns | 0.453 ns | 120 B |
| HandWritten | 26.15 ns | 0.570 ns | 1.151 ns | 120 B |
| Mapperly | 27.36 ns | 0.150 ns | 0.140 ns | 120 B |
| DeltaMapper_SourceGen | 31.33 ns | 0.138 ns | 0.122 ns | 120 B |
| DeltaMapper_Runtime | 41.65 ns | 0.243 ns | 0.216 ns | 120 B |
| AutoMapper | 56.37 ns | 0.196 ns | 0.183 ns | 120 B |

---

### Collection (10 items)

[Run 49310289844](https://github.com/OrodruinLabs/DeltaMapper/actions/runs/49310289844) on a GitHub-hosted runner.

```
BenchmarkDotNet v0.15.8, Linux Ubuntu 26.04.1 LTS (Resolute Raccoon)
AMD EPYC 7763 2.62GHz, 1 CPU, 4 logical and 2 physical cores
.NET SDK 11.0.101
  [Host]     : .NET 10.0.16 (10.0.16, 10.0.1626.57010), X64 RyuJIT x86-64-v3
  DefaultJob : .NET 10.0.16 (10.0.16, 10.0.1626.57010), X64 RyuJIT x86-64-v3
```

| Method | Mean | Error | StdDev | Allocated |
|--------|-----:|------:|-------:|----------:|
| Mapperly | 138.9 ns | 0.67 ns | 0.56 ns | 520 B |
| DeltaMapper_DirectCall | 159.0 ns | 1.64 ns | 1.53 ns | 592 B |
| DeltaMapper_SourceGen | 163.4 ns | 2.26 ns | 2.01 ns | 592 B |
| HandWritten | 173.6 ns | 1.62 ns | 1.43 ns | 592 B |
| DeltaMapper_Runtime | 267.8 ns | 1.82 ns | 1.62 ns | 568 B |
| AutoMapper | 292.8 ns | 3.15 ns | 2.94 ns | 712 B |

---

### Constructor destination (4 constructor parameters)

[Run 49310296909](https://github.com/OrodruinLabs/DeltaMapper/actions/runs/49310296909) on a GitHub-hosted runner.

```
BenchmarkDotNet v0.15.8, Linux Ubuntu 26.04.1 LTS (Resolute Raccoon)
Intel Xeon 6975P-C 2.70GHz, 1 CPU, 4 logical and 2 physical cores
.NET SDK 11.0.101
  [Host]     : .NET 10.0.16 (10.0.16, 10.0.1626.57010), X64 RyuJIT x86-64-v4
  DefaultJob : .NET 10.0.16 (10.0.16, 10.0.1626.57010), X64 RyuJIT x86-64-v4
```

| Method | Mean | Error | StdDev | Allocated |
|--------|-----:|------:|-------:|----------:|
| Mapperly | 8.683 ns | 0.2004 ns | 0.1875 ns | 40 B |
| HandWritten | 8.932 ns | 0.2286 ns | 0.2540 ns | 40 B |
| DeltaMapper_Runtime | 19.134 ns | 0.0760 ns | 0.0711 ns | 40 B |
| AutoMapper | 41.466 ns | 0.1632 ns | 0.1526 ns | 40 B |

---

### Recursive tree (depth 3, three children per node)

[Run 49310304047](https://github.com/OrodruinLabs/DeltaMapper/actions/runs/49310304047) on a GitHub-hosted runner.

```
BenchmarkDotNet v0.15.8, Linux Ubuntu 26.04.1 LTS (Resolute Raccoon)
AMD EPYC 9V45 4.48GHz, 1 CPU, 4 logical and 2 physical cores
.NET SDK 11.0.101
  [Host]     : .NET 10.0.16 (10.0.16, 10.0.1626.57010), X64 RyuJIT x86-64-v4
  DefaultJob : .NET 10.0.16 (10.0.16, 10.0.1626.57010), X64 RyuJIT x86-64-v4
```

| Method | Mean | Error | StdDev | Allocated |
|--------|-----:|------:|-------:|----------:|
| Mapperly | 1.027 us | 0.0182 us | 0.0231 us | 5.18 KB |
| DeltaMapper_SourceGen | 1.257 us | 0.0245 us | 0.0292 us | 7.48 KB |
| HandWritten | 1.311 us | 0.0203 us | 0.0190 us | 7.48 KB |
| DeltaMapper_Runtime | 1.880 us | 0.0346 us | 0.0307 us | 10.43 KB |
| AutoMapper | 3.579 us | 0.0483 us | 0.0452 us | 10.53 KB |

---

### Patch (map and compute a `MappingDiff<T>`)

[Run 49310311301](https://github.com/OrodruinLabs/DeltaMapper/actions/runs/49310311301) on a GitHub-hosted runner.

```
BenchmarkDotNet v0.15.8, Linux Ubuntu 26.04.1 LTS (Resolute Raccoon)
AMD EPYC 7763 2.65GHz, 1 CPU, 4 logical and 2 physical cores
.NET SDK 11.0.101
  [Host]     : .NET 10.0.16 (10.0.16, 10.0.1626.57010), X64 RyuJIT x86-64-v3
  DefaultJob : .NET 10.0.16 (10.0.16, 10.0.1626.57010), X64 RyuJIT x86-64-v3
```

| Method | Mean | Error | StdDev | Allocated |
|--------|-----:|------:|-------:|----------:|
| HandWritten_Overwrite | 12.44 ns | 0.310 ns | 0.331 ns | 48 B |
| AutoMapper_Map | 75.59 ns | 0.173 ns | 0.153 ns | 48 B |
| DeltaMapper_Patch_Runtime | 343.54 ns | 3.856 ns | 3.220 ns | 816 B |
| DeltaMapper_Patch_SourceGen | 583.35 ns | 5.723 ns | 5.353 ns | 1,104 B |

`Patch` maps **and** returns a structured `MappingDiff<T>` with per-property changes. The hand-written and AutoMapper rows are plain overwrites, for reference.

---

### Interface-typed member

[Run 49310318489](https://github.com/OrodruinLabs/DeltaMapper/actions/runs/49310318489) on a GitHub-hosted runner.

```
BenchmarkDotNet v0.15.8, Linux Ubuntu 26.04.1 LTS (Resolute Raccoon)
AMD EPYC 9V74 3.57GHz, 1 CPU, 4 logical and 2 physical cores
.NET SDK 11.0.101
  [Host]     : .NET 10.0.16 (10.0.16, 10.0.1626.57010), X64 RyuJIT x86-64-v4
  DefaultJob : .NET 10.0.16 (10.0.16, 10.0.1626.57010), X64 RyuJIT x86-64-v4
```

| Method | Mean | Error | StdDev | Allocated |
|--------|-----:|------:|-------:|----------:|
| DeltaMapper_Runtime | 81.10 ns | 0.548 ns | 0.458 ns | 344 B |

---

## Choosing a call path

| Path | Call | Flat mean | When |
|------|------|----------:|------|
| Direct call | `FlatGenProfile.MapFlatSourceToFlatDest(src)` | 5.9 ns | Hot paths; no middleware, hooks or DI |
| Generated, through `IMapper` | `mapper.Map<Src, Dest>(src)` with `[GenerateMap]` | 9.3 ns | DI, `Patch`, one API for everything |
| Runtime profile | `mapper.Map<Src, Dest>(src)` with a `Profile` | 12.5 ns | Full feature set (`ForMember`, hooks, `IncludeMembers`, `ProjectTo`), no code generation |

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
