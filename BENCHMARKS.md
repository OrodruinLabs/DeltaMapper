# DeltaMapper Benchmark Results

These benchmarks compare DeltaMapper's three call paths against Mapperly, AutoMapper and hand-written code:

- **DeltaMapper_DirectCall** — calling a `[GenerateMap]` method directly (`FlatGenProfile.MapFlatSourceToFlatDest(src)`)
- **DeltaMapper_SourceGen** — `mapper.Map<TSrc, TDst>(src)` served by `[GenerateMap]` generated code
- **DeltaMapper_Runtime** — `mapper.Map<TSrc, TDst>(src)` with a runtime `Profile`, compiled when the configuration is built

---

## Environment

Measured on 2026-12-12 with the version of DeltaMapper in this repository (1.3.0).

```
BenchmarkDotNet v0.15.8, macOS Tahoe 26.5.1 (25F80) [Darwin 25.5.0]
Apple M1 Max, 1 CPU, 10 logical and 10 physical cores
.NET SDK 11.0.100
  [Host]     : .NET 10.0.13 (10.0.13, 10.0.1326.50504), Arm64 RyuJIT armv8.0-a
  DefaultJob : .NET 10.0.13 (10.0.13, 10.0.1326.50504), Arm64 RyuJIT armv8.0-a
```

Results depend on hardware and load. Run the suite on your own machine for numbers that matter to you (see [Run locally](#run-locally)).

---

## Results

### Flat object (5 properties)

| Method | Mean | Error | StdDev | Allocated |
|--------|-----:|------:|-------:|----------:|
| HandWritten | 6.965 ns | 0.1342 ns | 0.2242 ns | 48 B |
| Mapperly | 7.610 ns | 0.1955 ns | 0.3101 ns | 48 B |
| DeltaMapper_DirectCall | 8.599 ns | 0.4019 ns | 1.1467 ns | 48 B |
| DeltaMapper_SourceGen | 24.284 ns | 0.5303 ns | 1.3303 ns | 48 B |
| AutoMapper | 53.837 ns | 1.3806 ns | 4.0052 ns | 48 B |
| DeltaMapper_Runtime | 116.398 ns | 2.3459 ns | 5.5295 ns | 456 B |

---

### Nested object (parent + `Address` child)

| Method | Mean | Error | StdDev | Allocated |
|--------|-----:|------:|-------:|----------:|
| HandWritten | 34.06 ns | 3.253 ns | 8.959 ns | 120 B |
| Mapperly | 40.04 ns | 6.553 ns | 18.160 ns | 120 B |
| DeltaMapper_SourceGen | 41.77 ns | 1.525 ns | 4.252 ns | 120 B |
| AutoMapper | 74.92 ns | 4.191 ns | 11.613 ns | 120 B |
| DeltaMapper_Runtime | 217.66 ns | 15.166 ns | 40.741 ns | 536 B |

---

### Collection (10 items)

| Method | Mean | Error | StdDev | Allocated |
|--------|-----:|------:|-------:|----------:|
| Mapperly | 113.1 ns | 3.37 ns | 9.33 ns | 520 B |
| HandWritten | 136.1 ns | 2.89 ns | 8.19 ns | 592 B |
| DeltaMapper_SourceGen | 142.5 ns | 2.86 ns | 6.28 ns | 592 B |
| AutoMapper | 236.9 ns | 5.97 ns | 17.22 ns | 712 B |
| DeltaMapper_Runtime | 1,509.6 ns | 35.72 ns | 103.05 ns | 3,336 B |

---

### Patch (map and compute a `MappingDiff<T>`)

| Method | Mean | Error | StdDev | Allocated |
|--------|-----:|------:|-------:|----------:|
| HandWritten_Overwrite | 14.08 ns | 1.079 ns | 3.114 ns | 48 B |
| AutoMapper_Map | 65.35 ns | 3.337 ns | 9.357 ns | 48 B |
| DeltaMapper_Patch_SourceGen | 646.41 ns | 12.798 ns | 13.693 ns | 1,704 B |
| DeltaMapper_Patch_Runtime | 673.50 ns | 13.940 ns | 39.545 ns | 1,776 B |

`Patch` maps **and** returns a structured `MappingDiff<T>` with per-property changes. The hand-written and AutoMapper rows are plain overwrites, for reference.

---

## Choosing a call path

| Path | Call | Flat mean | When |
|------|------|----------:|------|
| Direct call | `FlatGenProfile.MapFlatSourceToFlatDest(src)` | 8.6 ns | Hot paths; no middleware, hooks or DI |
| Generated, through `IMapper` | `mapper.Map<Src, Dest>(src)` with `[GenerateMap]` | 24 ns | DI, `Patch`, one API for everything |
| Runtime profile | `mapper.Map<Src, Dest>(src)` with a `Profile` | 116 ns | Full feature set (`ForMember`, hooks, `IncludeMembers`, `ProjectTo`), no code generation |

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
dotnet run -c Release -- --filter '*Patch*'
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
