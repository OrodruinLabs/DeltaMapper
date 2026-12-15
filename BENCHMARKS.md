# DeltaMapper Benchmark Results

These benchmarks compare DeltaMapper's three call paths against Mapperly, AutoMapper and hand-written code:

- **DeltaMapper_DirectCall** — calling a `[GenerateMap]` method directly (`FlatGenProfile.MapFlatSourceToFlatDest(src)`)
- **DeltaMapper_SourceGen** — `mapper.Map<TSrc, TDst>(src)` served by `[GenerateMap]` generated code
- **DeltaMapper_Runtime** — `mapper.Map<TSrc, TDst>(src)` with a runtime `Profile`, compiled when the configuration is built

---

## Environment

Measured on 2026-12-15 with DeltaMapper at commit ab83507 (the 1.5.0 release, see the [changelog](CHANGELOG.md)).

Each table comes from one run of the `benchmarks.yml` workflow on a GitHub-hosted runner, with BenchmarkDotNet's default job, and lists its own environment.

The peers are Mapperly 4.3.1 and AutoMapper 14.0.0. The runs used different CPUs: compare rows within a table, not across tables.

Results depend on hardware and load. Run the suite on your own machine for numbers that matter to you (see [Run locally](#run-locally)).

---

## Results

### Flat object (5 properties)

[Run 49537359610](https://github.com/OrodruinLabs/DeltaMapper/actions/runs/49537359610) on a GitHub-hosted runner.

```
BenchmarkDotNet v0.15.8, Linux Ubuntu 26.04.1 LTS (Resolute Raccoon)
Intel Xeon 6975P-C 2.70GHz, 1 CPU, 4 logical and 2 physical cores
.NET SDK 11.0.101
  [Host]     : .NET 10.0.16 (10.0.16, 10.0.1626.57010), X64 RyuJIT x86-64-v4
  DefaultJob : .NET 10.0.16 (10.0.16, 10.0.1626.57010), X64 RyuJIT x86-64-v4
```

| Method | Mean | Error | StdDev | Allocated |
|--------|-----:|------:|-------:|----------:|
| HandWritten | 9.180 ns | 0.2321 ns | 0.2763 ns | 48 B |
| DeltaMapper_DirectCall | 10.052 ns | 0.1152 ns | 0.1077 ns | 48 B |
| Mapperly | 10.396 ns | 0.1987 ns | 0.1859 ns | 48 B |
| DeltaMapper_SourceGen | 15.556 ns | 0.0580 ns | 0.0514 ns | 48 B |
| DeltaMapper_Runtime | 18.318 ns | 0.1180 ns | 0.1104 ns | 48 B |
| AutoMapper | 40.781 ns | 0.1151 ns | 0.1076 ns | 48 B |

---

### Nested object (parent + `Address` child)

[Run 49537370910](https://github.com/OrodruinLabs/DeltaMapper/actions/runs/49537370910) on a GitHub-hosted runner.

```
BenchmarkDotNet v0.15.8, Linux Ubuntu 26.04.1 LTS (Resolute Raccoon)
AMD EPYC 9V45 4.50GHz, 1 CPU, 4 logical and 2 physical cores
.NET SDK 11.0.101
  [Host]     : .NET 10.0.16 (10.0.16, 10.0.1626.57010), X64 RyuJIT x86-64-v4
  DefaultJob : .NET 10.0.16 (10.0.16, 10.0.1626.57010), X64 RyuJIT x86-64-v4
```

| Method | Mean | Error | StdDev | Allocated |
|--------|-----:|------:|-------:|----------:|
| Mapperly | 15.73 ns | 0.356 ns | 0.350 ns | 120 B |
| HandWritten | 16.15 ns | 0.349 ns | 0.373 ns | 120 B |
| DeltaMapper_DirectCall | 16.96 ns | 0.377 ns | 0.434 ns | 120 B |
| DeltaMapper_SourceGen | 19.70 ns | 0.366 ns | 0.305 ns | 120 B |
| DeltaMapper_Runtime | 26.06 ns | 0.520 ns | 0.461 ns | 120 B |
| AutoMapper | 37.39 ns | 0.712 ns | 0.631 ns | 120 B |

---

### Collection (10 items)

[Run 49537383081](https://github.com/OrodruinLabs/DeltaMapper/actions/runs/49537383081) on a GitHub-hosted runner.

```
BenchmarkDotNet v0.15.8, Linux Ubuntu 26.04.1 LTS (Resolute Raccoon)
Intel Xeon 6975P-C 2.70GHz, 1 CPU, 4 logical and 2 physical cores
.NET SDK 11.0.101
  [Host]     : .NET 10.0.16 (10.0.16, 10.0.1626.57010), X64 RyuJIT x86-64-v4
  DefaultJob : .NET 10.0.16 (10.0.16, 10.0.1626.57010), X64 RyuJIT x86-64-v4
```

| Method | Mean | Error | StdDev | Allocated |
|--------|-----:|------:|-------:|----------:|
| HandWritten | 96.09 ns | 0.967 ns | 0.905 ns | 520 B |
| DeltaMapper_SourceGen | 106.66 ns | 2.103 ns | 1.967 ns | 520 B |
| Mapperly | 107.70 ns | 1.204 ns | 1.126 ns | 520 B |
| DeltaMapper_DirectCall | 111.04 ns | 1.173 ns | 1.040 ns | 520 B |
| DeltaMapper_Runtime | 197.74 ns | 2.573 ns | 2.281 ns | 568 B |
| AutoMapper | 219.36 ns | 4.365 ns | 6.119 ns | 712 B |

The HandWritten row copies lists with a presized loop.

---

### Constructor destination (4 constructor parameters)

[Run 49537396786](https://github.com/OrodruinLabs/DeltaMapper/actions/runs/49537396786) on a GitHub-hosted runner.

```
BenchmarkDotNet v0.15.8, Linux Ubuntu 26.04.1 LTS (Resolute Raccoon)
AMD EPYC 7763 3.21GHz, 1 CPU, 4 logical and 2 physical cores
.NET SDK 11.0.101
  [Host]     : .NET 10.0.16 (10.0.16, 10.0.1626.57010), X64 RyuJIT x86-64-v3
  DefaultJob : .NET 10.0.16 (10.0.16, 10.0.1626.57010), X64 RyuJIT x86-64-v3
```

| Method | Mean | Error | StdDev | Allocated |
|--------|-----:|------:|-------:|----------:|
| Mapperly | 10.88 ns | 0.168 ns | 0.157 ns | 40 B |
| HandWritten | 11.08 ns | 0.111 ns | 0.098 ns | 40 B |
| DeltaMapper_Runtime | 24.79 ns | 0.552 ns | 0.590 ns | 40 B |
| AutoMapper | 76.15 ns | 0.335 ns | 0.314 ns | 40 B |

---

### Recursive tree (depth 3, three children per node)

[Run 49537409024](https://github.com/OrodruinLabs/DeltaMapper/actions/runs/49537409024) on a GitHub-hosted runner.

```
BenchmarkDotNet v0.15.8, Linux Ubuntu 26.04.1 LTS (Resolute Raccoon)
AMD EPYC 9V74 2.81GHz, 1 CPU, 4 logical and 2 physical cores
.NET SDK 11.0.101
  [Host]     : .NET 10.0.16 (10.0.16, 10.0.1626.57010), X64 RyuJIT x86-64-v3
  DefaultJob : .NET 10.0.16 (10.0.16, 10.0.1626.57010), X64 RyuJIT x86-64-v3
```

| Method | Mean | Error | StdDev | Allocated |
|--------|-----:|------:|-------:|----------:|
| HandWritten | 1.420 us | 0.0144 us | 0.0135 us | 4.67 KB |
| DeltaMapper_SourceGen | 1.610 us | 0.0316 us | 0.0311 us | 4.67 KB |
| Mapperly | 1.662 us | 0.0122 us | 0.0108 us | 5.18 KB |
| DeltaMapper_Runtime | 3.357 us | 0.0617 us | 0.0577 us | 10.43 KB |
| AutoMapper | 6.295 us | 0.0148 us | 0.0123 us | 10.53 KB |

The HandWritten row copies lists with a presized loop.

---

### Patch (map and compute a `MappingDiff<T>`)

[Run 49537419853](https://github.com/OrodruinLabs/DeltaMapper/actions/runs/49537419853) on a GitHub-hosted runner.

```
BenchmarkDotNet v0.15.8, Linux Ubuntu 26.04.1 LTS (Resolute Raccoon)
AMD EPYC 7763 2.62GHz, 1 CPU, 4 logical and 2 physical cores
.NET SDK 11.0.101
  [Host]     : .NET 10.0.16 (10.0.16, 10.0.1626.57010), X64 RyuJIT x86-64-v3
  DefaultJob : .NET 10.0.16 (10.0.16, 10.0.1626.57010), X64 RyuJIT x86-64-v3
```

| Method | Mean | Error | StdDev | Allocated |
|--------|-----:|------:|-------:|----------:|
| HandWritten_Overwrite | 13.54 ns | 0.334 ns | 0.478 ns | 48 B |
| AutoMapper_Map | 75.95 ns | 0.221 ns | 0.196 ns | 48 B |
| DeltaMapper_Patch_Runtime | 277.38 ns | 4.644 ns | 4.344 ns | 680 B |
| DeltaMapper_Patch_SourceGen | 317.51 ns | 4.034 ns | 3.773 ns | 680 B |

`Patch` maps **and** returns a structured `MappingDiff<T>` with per-property changes. The hand-written and AutoMapper rows are plain overwrites, for reference.

---

### Interface-typed member

[Run 49537436917](https://github.com/OrodruinLabs/DeltaMapper/actions/runs/49537436917) on a GitHub-hosted runner.

```
BenchmarkDotNet v0.15.8, Linux Ubuntu 26.04.1 LTS (Resolute Raccoon)
AMD EPYC 9V74 2.86GHz, 1 CPU, 4 logical and 2 physical cores
.NET SDK 11.0.101
  [Host]     : .NET 10.0.16 (10.0.16, 10.0.1626.57010), X64 RyuJIT x86-64-v3
  DefaultJob : .NET 10.0.16 (10.0.16, 10.0.1626.57010), X64 RyuJIT x86-64-v3
```

| Method | Mean | Error | StdDev | Allocated |
|--------|-----:|------:|-------:|----------:|
| DeltaMapper_Runtime | 114.8 ns | 1.02 ns | 0.90 ns | 344 B |

---

## Choosing a call path

| Path | Call | Flat mean | When |
|------|------|----------:|------|
| Direct call | `FlatGenProfile.MapFlatSourceToFlatDest(src)` | 10.052 ns | Hot paths; no middleware, hooks or DI |
| Generated, through `IMapper` | `mapper.Map<Src, Dest>(src)` with `[GenerateMap]` | 15.556 ns | DI, `Patch`, one API for everything |
| Runtime profile | `mapper.Map<Src, Dest>(src)` with a `Profile` | 18.318 ns | Full feature set (`ForMember`, hooks, `IncludeMembers`, `ProjectTo`), no code generation |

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
