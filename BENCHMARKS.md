# DeltaMapper Benchmark Results

These benchmarks compare DeltaMapper's three call paths against Mapperly, AutoMapper and hand-written code:

- **DeltaMapper_DirectCall** — calling a `[GenerateMap]` method directly (`FlatGenProfile.MapFlatSourceToFlatDest(src)`)
- **DeltaMapper_SourceGen** — `mapper.Map<TSrc, TDst>(src)` served by `[GenerateMap]` generated code
- **DeltaMapper_Runtime** — `mapper.Map<TSrc, TDst>(src)` with a runtime `Profile`, compiled when the configuration is built

---

## Environment

Measured on 2026-12-14 with DeltaMapper at commit 4876d39 (version 1.3.2 plus the changes listed under Unreleased in the [changelog](CHANGELOG.md)).

Each table comes from one run of the `benchmarks.yml` workflow on a GitHub-hosted runner, with BenchmarkDotNet's default job, and lists its own environment. The runs used different CPUs: compare rows within a table, not across tables.

Results depend on hardware and load. Run the suite on your own machine for numbers that matter to you (see [Run locally](#run-locally)).

---

## Results

### Flat object (5 properties)

[Run 49294099501](https://github.com/OrodruinLabs/DeltaMapper/actions/runs/49294099501) on a GitHub-hosted runner.

```
BenchmarkDotNet v0.15.8, Linux Ubuntu 26.04.1 LTS (Resolute Raccoon)
AMD EPYC 9V74 3.69GHz, 1 CPU, 4 logical and 2 physical cores
.NET SDK 11.0.101
  [Host]     : .NET 10.0.16 (10.0.16, 10.0.1626.57010), X64 RyuJIT x86-64-v4
  DefaultJob : .NET 10.0.16 (10.0.16, 10.0.1626.57010), X64 RyuJIT x86-64-v4
```

| Method | Mean | Error | StdDev | Allocated |
|--------|-----:|------:|-------:|----------:|
| HandWritten | 9.200 ns | 0.0841 ns | 0.0746 ns | 48 B |
| DeltaMapper_DirectCall | 9.720 ns | 0.2263 ns | 0.2117 ns | 48 B |
| Mapperly | 9.765 ns | 0.1036 ns | 0.0865 ns | 48 B |
| DeltaMapper_SourceGen | 15.304 ns | 0.3537 ns | 0.5402 ns | 48 B |
| DeltaMapper_Runtime | 36.157 ns | 0.1625 ns | 0.1357 ns | 48 B |
| AutoMapper | 53.105 ns | 0.0407 ns | 0.0318 ns | 48 B |

---

### Nested object (parent + `Address` child)

[Run 49294112113](https://github.com/OrodruinLabs/DeltaMapper/actions/runs/49294112113) on a GitHub-hosted runner.

```
BenchmarkDotNet v0.15.8, Linux Ubuntu 26.04.1 LTS (Resolute Raccoon)
AMD EPYC 9V74 3.69GHz, 1 CPU, 4 logical and 2 physical cores
.NET SDK 11.0.101
  [Host]     : .NET 10.0.16 (10.0.16, 10.0.1626.57010), X64 RyuJIT x86-64-v4
  DefaultJob : .NET 10.0.16 (10.0.16, 10.0.1626.57010), X64 RyuJIT x86-64-v4
```

| Method | Mean | Error | StdDev | Allocated |
|--------|-----:|------:|-------:|----------:|
| HandWritten | 21.25 ns | 0.213 ns | 0.189 ns | 120 B |
| Mapperly | 21.25 ns | 0.146 ns | 0.136 ns | 120 B |
| DeltaMapper_DirectCall | 21.43 ns | 0.373 ns | 0.349 ns | 120 B |
| DeltaMapper_SourceGen | 25.85 ns | 0.245 ns | 0.217 ns | 120 B |
| DeltaMapper_Runtime | 48.87 ns | 0.278 ns | 0.260 ns | 120 B |
| AutoMapper | 61.98 ns | 0.092 ns | 0.082 ns | 120 B |

---

### Collection (10 items)

[Run 49294126544](https://github.com/OrodruinLabs/DeltaMapper/actions/runs/49294126544) on a GitHub-hosted runner.

```
BenchmarkDotNet v0.15.8, Linux Ubuntu 26.04.1 LTS (Resolute Raccoon)
AMD EPYC 9V74 3.69GHz, 1 CPU, 4 logical and 2 physical cores
.NET SDK 11.0.101
  [Host]     : .NET 10.0.16 (10.0.16, 10.0.1626.57010), X64 RyuJIT x86-64-v4
  DefaultJob : .NET 10.0.16 (10.0.16, 10.0.1626.57010), X64 RyuJIT x86-64-v4
```

| Method | Mean | Error | StdDev | Allocated |
|--------|-----:|------:|-------:|----------:|
| Mapperly | 134.3 ns | 2.49 ns | 2.33 ns | 520 B |
| DeltaMapper_DirectCall | 134.5 ns | 1.54 ns | 1.44 ns | 592 B |
| DeltaMapper_SourceGen | 142.5 ns | 2.51 ns | 2.35 ns | 592 B |
| HandWritten | 160.0 ns | 3.25 ns | 2.88 ns | 592 B |
| DeltaMapper_Runtime | 209.8 ns | 2.75 ns | 2.57 ns | 568 B |
| AutoMapper | 226.0 ns | 3.34 ns | 3.12 ns | 712 B |

---

### Constructor destination (4 constructor parameters)

[Run 49294139057](https://github.com/OrodruinLabs/DeltaMapper/actions/runs/49294139057) on a GitHub-hosted runner.

```
BenchmarkDotNet v0.15.8, Linux Ubuntu 26.04.1 LTS (Resolute Raccoon)
Intel Xeon 6975P-C 2.70GHz, 1 CPU, 4 logical and 2 physical cores
.NET SDK 11.0.101
  [Host]     : .NET 10.0.16 (10.0.16, 10.0.1626.57010), X64 RyuJIT x86-64-v4
  DefaultJob : .NET 10.0.16 (10.0.16, 10.0.1626.57010), X64 RyuJIT x86-64-v4
```

| Method | Mean | Error | StdDev | Allocated |
|--------|-----:|------:|-------:|----------:|
| Mapperly | 8.259 ns | 0.2113 ns | 0.3916 ns | 40 B |
| HandWritten | 9.836 ns | 0.2462 ns | 0.2528 ns | 40 B |
| DeltaMapper_Runtime | 25.536 ns | 0.1579 ns | 0.1477 ns | 40 B |
| AutoMapper | 41.307 ns | 0.0738 ns | 0.0616 ns | 40 B |

---

### Recursive tree (depth 3, three children per node)

[Run 49294152712](https://github.com/OrodruinLabs/DeltaMapper/actions/runs/49294152712) on a GitHub-hosted runner.

```
BenchmarkDotNet v0.15.8, Linux Ubuntu 26.04.1 LTS (Resolute Raccoon)
AMD EPYC 7763 2.63GHz, 1 CPU, 4 logical and 2 physical cores
.NET SDK 11.0.101
  [Host]     : .NET 10.0.16 (10.0.16, 10.0.1626.57010), X64 RyuJIT x86-64-v3
  DefaultJob : .NET 10.0.16 (10.0.16, 10.0.1626.57010), X64 RyuJIT x86-64-v3
```

| Method | Mean | Error | StdDev | Allocated |
|--------|-----:|------:|-------:|----------:|
| Mapperly | 1.571 us | 0.0301 us | 0.0282 us | 5.18 KB |
| HandWritten | 2.130 us | 0.0244 us | 0.0216 us | 7.48 KB |
| DeltaMapper_SourceGen | 2.158 us | 0.0285 us | 0.0267 us | 7.48 KB |
| DeltaMapper_Runtime | 3.884 us | 0.0259 us | 0.0217 us | 10.43 KB |
| AutoMapper | 7.193 us | 0.0577 us | 0.0540 us | 10.53 KB |

---

### Patch (map and compute a `MappingDiff<T>`)

[Run 49294164592](https://github.com/OrodruinLabs/DeltaMapper/actions/runs/49294164592) on a GitHub-hosted runner.

```
BenchmarkDotNet v0.15.8, Linux Ubuntu 26.04.1 LTS (Resolute Raccoon)
AMD EPYC 9V45 4.10GHz, 1 CPU, 4 logical and 2 physical cores
.NET SDK 11.0.101
  [Host]     : .NET 10.0.16 (10.0.16, 10.0.1626.57010), X64 RyuJIT x86-64-v4
  DefaultJob : .NET 10.0.16 (10.0.16, 10.0.1626.57010), X64 RyuJIT x86-64-v4
```

| Method | Mean | Error | StdDev | Allocated |
|--------|-----:|------:|-------:|----------:|
| HandWritten_Overwrite | 9.047 ns | 0.2259 ns | 0.3381 ns | 48 B |
| AutoMapper_Map | 36.520 ns | 0.4418 ns | 0.3917 ns | 48 B |
| DeltaMapper_Patch_Runtime | 405.002 ns | 8.1181 ns | 17.3002 ns | 1,656 B |
| DeltaMapper_Patch_SourceGen | 439.774 ns | 8.5798 ns | 17.1348 ns | 1,656 B |

`Patch` maps **and** returns a structured `MappingDiff<T>` with per-property changes. The hand-written and AutoMapper rows are plain overwrites, for reference.

---

### Interface-typed member

[Run 49294175436](https://github.com/OrodruinLabs/DeltaMapper/actions/runs/49294175436) on a GitHub-hosted runner.

```
BenchmarkDotNet v0.15.8, Linux Ubuntu 26.04.1 LTS (Resolute Raccoon)
AMD EPYC 7763 3.24GHz, 1 CPU, 4 logical and 2 physical cores
.NET SDK 11.0.101
  [Host]     : .NET 10.0.16 (10.0.16, 10.0.1626.57010), X64 RyuJIT x86-64-v3
  DefaultJob : .NET 10.0.16 (10.0.16, 10.0.1626.57010), X64 RyuJIT x86-64-v3
```

| Method | Mean | Error | StdDev | Allocated |
|--------|-----:|------:|-------:|----------:|
| DeltaMapper_Runtime | 217.8 ns | 0.95 ns | 0.84 ns | 344 B |

---

## Choosing a call path

| Path | Call | Flat mean | When |
|------|------|----------:|------|
| Direct call | `FlatGenProfile.MapFlatSourceToFlatDest(src)` | 9.7 ns | Hot paths; no middleware, hooks or DI |
| Generated, through `IMapper` | `mapper.Map<Src, Dest>(src)` with `[GenerateMap]` | 15.3 ns | DI, `Patch`, one API for everything |
| Runtime profile | `mapper.Map<Src, Dest>(src)` with a `Profile` | 36.2 ns | Full feature set (`ForMember`, hooks, `IncludeMembers`, `ProjectTo`), no code generation |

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
