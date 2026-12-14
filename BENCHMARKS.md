# DeltaMapper Benchmark Results

These benchmarks compare DeltaMapper's three call paths against Mapperly, AutoMapper and hand-written code:

- **DeltaMapper_DirectCall** — calling a `[GenerateMap]` method directly (`FlatGenProfile.MapFlatSourceToFlatDest(src)`)
- **DeltaMapper_SourceGen** — `mapper.Map<TSrc, TDst>(src)` served by `[GenerateMap]` generated code
- **DeltaMapper_Runtime** — `mapper.Map<TSrc, TDst>(src)` with a runtime `Profile`, compiled when the configuration is built

---

## Environment

Measured on 2026-12-14 with DeltaMapper at commit 0c7aff0 (the 1.4.0 release, see the [changelog](CHANGELOG.md)).

Each table comes from one run of the `benchmarks.yml` workflow on a GitHub-hosted runner, with BenchmarkDotNet's default job, and lists its own environment.

The peers are Mapperly 4.3.1 and AutoMapper 14.0.0. The runs used different CPUs: compare rows within a table, not across tables.

Results depend on hardware and load. Run the suite on your own machine for numbers that matter to you (see [Run locally](#run-locally)).

---

## Results

### Flat object (5 properties)

[Run 49417452798](https://github.com/OrodruinLabs/DeltaMapper/actions/runs/49417452798) on a GitHub-hosted runner.

```
BenchmarkDotNet v0.15.8, Linux Ubuntu 26.04.1 LTS (Resolute Raccoon)
Intel Xeon 6975P-C 2.70GHz, 1 CPU, 4 logical and 2 physical cores
.NET SDK 11.0.101
  [Host]     : .NET 10.0.16 (10.0.16, 10.0.1626.57010), X64 RyuJIT x86-64-v4
  DefaultJob : .NET 10.0.16 (10.0.16, 10.0.1626.57010), X64 RyuJIT x86-64-v4
```

| Method | Mean | Error | StdDev | Allocated |
|--------|-----:|------:|-------:|----------:|
| DeltaMapper_DirectCall | 8.691 ns | 0.2234 ns | 0.6041 ns | 48 B |
| Mapperly | 8.890 ns | 0.1825 ns | 0.1707 ns | 48 B |
| HandWritten | 9.169 ns | 0.2254 ns | 0.2595 ns | 48 B |
| DeltaMapper_SourceGen | 14.319 ns | 0.3447 ns | 1.0162 ns | 48 B |
| DeltaMapper_Runtime | 17.717 ns | 0.2423 ns | 0.2267 ns | 48 B |
| AutoMapper | 40.112 ns | 0.4289 ns | 0.4012 ns | 48 B |

---

### Nested object (parent + `Address` child)

[Run 49417461562](https://github.com/OrodruinLabs/DeltaMapper/actions/runs/49417461562) on a GitHub-hosted runner.

```
BenchmarkDotNet v0.15.8, Linux Ubuntu 26.04.1 LTS (Resolute Raccoon)
AMD EPYC 9V45 4.10GHz, 1 CPU, 4 logical and 2 physical cores
.NET SDK 11.0.101
  [Host]     : .NET 10.0.16 (10.0.16, 10.0.1626.57010), X64 RyuJIT x86-64-v4
  DefaultJob : .NET 10.0.16 (10.0.16, 10.0.1626.57010), X64 RyuJIT x86-64-v4
```

| Method | Mean | Error | StdDev | Allocated |
|--------|-----:|------:|-------:|----------:|
| Mapperly | 16.37 ns | 0.193 ns | 0.180 ns | 120 B |
| HandWritten | 16.43 ns | 0.246 ns | 0.218 ns | 120 B |
| DeltaMapper_DirectCall | 16.80 ns | 0.309 ns | 0.274 ns | 120 B |
| DeltaMapper_SourceGen | 19.80 ns | 0.268 ns | 0.237 ns | 120 B |
| DeltaMapper_Runtime | 27.25 ns | 0.341 ns | 0.319 ns | 120 B |
| AutoMapper | 38.97 ns | 0.316 ns | 0.280 ns | 120 B |

---

### Collection (10 items)

[Run 49417468900](https://github.com/OrodruinLabs/DeltaMapper/actions/runs/49417468900) on a GitHub-hosted runner.

```
BenchmarkDotNet v0.15.8, Linux Ubuntu 26.04.1 LTS (Resolute Raccoon)
AMD EPYC 9V74 3.69GHz, 1 CPU, 4 logical and 2 physical cores
.NET SDK 11.0.101
  [Host]     : .NET 10.0.16 (10.0.16, 10.0.1626.57010), X64 RyuJIT x86-64-v4
  DefaultJob : .NET 10.0.16 (10.0.16, 10.0.1626.57010), X64 RyuJIT x86-64-v4
```

| Method | Mean | Error | StdDev | Allocated |
|--------|-----:|------:|-------:|----------:|
| Mapperly | 116.6 ns | 0.82 ns | 0.73 ns | 520 B |
| HandWritten | 123.5 ns | 2.46 ns | 2.53 ns | 520 B |
| DeltaMapper_DirectCall | 125.4 ns | 2.55 ns | 3.57 ns | 520 B |
| DeltaMapper_SourceGen | 134.6 ns | 2.12 ns | 1.99 ns | 520 B |
| DeltaMapper_Runtime | 208.9 ns | 3.69 ns | 4.10 ns | 568 B |
| AutoMapper | 219.8 ns | 1.88 ns | 1.76 ns | 712 B |

The HandWritten row copies lists with a presized loop.

---

### Constructor destination (4 constructor parameters)

[Run 49417474791](https://github.com/OrodruinLabs/DeltaMapper/actions/runs/49417474791) on a GitHub-hosted runner.

```
BenchmarkDotNet v0.15.8, Linux Ubuntu 26.04.1 LTS (Resolute Raccoon)
AMD EPYC 7763 3.09GHz, 1 CPU, 4 logical and 2 physical cores
.NET SDK 11.0.101
  [Host]     : .NET 10.0.16 (10.0.16, 10.0.1626.57010), X64 RyuJIT x86-64-v3
  DefaultJob : .NET 10.0.16 (10.0.16, 10.0.1626.57010), X64 RyuJIT x86-64-v3
```

| Method | Mean | Error | StdDev | Allocated |
|--------|-----:|------:|-------:|----------:|
| HandWritten | 10.50 ns | 0.183 ns | 0.163 ns | 40 B |
| Mapperly | 10.50 ns | 0.268 ns | 0.287 ns | 40 B |
| DeltaMapper_Runtime | 24.75 ns | 0.309 ns | 0.274 ns | 40 B |
| AutoMapper | 80.00 ns | 0.142 ns | 0.119 ns | 40 B |

---

### Recursive tree (depth 3, three children per node)

[Run 49417482010](https://github.com/OrodruinLabs/DeltaMapper/actions/runs/49417482010) on a GitHub-hosted runner.

```
BenchmarkDotNet v0.15.8, Linux Ubuntu 26.04.1 LTS (Resolute Raccoon)
AMD EPYC 7763 2.72GHz, 1 CPU, 4 logical and 2 physical cores
.NET SDK 11.0.101
  [Host]     : .NET 10.0.16 (10.0.16, 10.0.1626.57010), X64 RyuJIT x86-64-v3
  DefaultJob : .NET 10.0.16 (10.0.16, 10.0.1626.57010), X64 RyuJIT x86-64-v3
```

| Method | Mean | Error | StdDev | Allocated |
|--------|-----:|------:|-------:|----------:|
| HandWritten | 1.314 us | 0.0258 us | 0.0265 us | 4.67 KB |
| DeltaMapper_SourceGen | 1.338 us | 0.0268 us | 0.0469 us | 4.67 KB |
| Mapperly | 1.617 us | 0.0310 us | 0.0345 us | 5.18 KB |
| DeltaMapper_Runtime | 4.227 us | 0.0416 us | 0.0389 us | 10.43 KB |
| AutoMapper | 7.219 us | 0.0361 us | 0.0338 us | 10.53 KB |

The HandWritten row copies lists with a presized loop.

---

### Patch (map and compute a `MappingDiff<T>`)

[Run 49417487618](https://github.com/OrodruinLabs/DeltaMapper/actions/runs/49417487618) on a GitHub-hosted runner.

```
BenchmarkDotNet v0.15.8, Linux Ubuntu 26.04.1 LTS (Resolute Raccoon)
AMD EPYC 9V45 4.19GHz, 1 CPU, 4 logical and 2 physical cores
.NET SDK 11.0.101
  [Host]     : .NET 10.0.16 (10.0.16, 10.0.1626.57010), X64 RyuJIT x86-64-v4
  DefaultJob : .NET 10.0.16 (10.0.16, 10.0.1626.57010), X64 RyuJIT x86-64-v4
```

| Method | Mean | Error | StdDev | Allocated |
|--------|-----:|------:|-------:|----------:|
| HandWritten_Overwrite | 8.859 ns | 0.1701 ns | 0.1591 ns | 48 B |
| AutoMapper_Map | 35.560 ns | 0.4619 ns | 0.3857 ns | 48 B |
| DeltaMapper_Patch_Runtime | 165.889 ns | 3.2197 ns | 3.5787 ns | 680 B |
| DeltaMapper_Patch_SourceGen | 172.433 ns | 2.4625 ns | 1.9226 ns | 680 B |

`Patch` maps **and** returns a structured `MappingDiff<T>` with per-property changes. The hand-written and AutoMapper rows are plain overwrites, for reference.

---

### Interface-typed member

[Run 49417494522](https://github.com/OrodruinLabs/DeltaMapper/actions/runs/49417494522) on a GitHub-hosted runner.

```
BenchmarkDotNet v0.15.8, Linux Ubuntu 26.04.1 LTS (Resolute Raccoon)
INTEL XEON PLATINUM 8573C 3.09GHz, 1 CPU, 4 logical and 2 physical cores
.NET SDK 11.0.101
  [Host]     : .NET 10.0.16 (10.0.16, 10.0.1626.57010), X64 RyuJIT x86-64-v4
  DefaultJob : .NET 10.0.16 (10.0.16, 10.0.1626.57010), X64 RyuJIT x86-64-v4
```

| Method | Mean | Error | StdDev | Allocated |
|--------|-----:|------:|-------:|----------:|
| DeltaMapper_Runtime | 113.8 ns | 0.41 ns | 0.34 ns | 344 B |

---

## Choosing a call path

| Path | Call | Flat mean | When |
|------|------|----------:|------|
| Direct call | `FlatGenProfile.MapFlatSourceToFlatDest(src)` | 8.691 ns | Hot paths; no middleware, hooks or DI |
| Generated, through `IMapper` | `mapper.Map<Src, Dest>(src)` with `[GenerateMap]` | 14.319 ns | DI, `Patch`, one API for everything |
| Runtime profile | `mapper.Map<Src, Dest>(src)` with a `Profile` | 17.717 ns | Full feature set (`ForMember`, hooks, `IncludeMembers`, `ProjectTo`), no code generation |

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
