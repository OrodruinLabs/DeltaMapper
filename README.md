<img src="icon.png" alt="" width="64" height="64" align="right">

# DeltaMapper

Diff-aware object mapping for .NET: map an update onto an object and get back what changed. MIT licensed.

[![NuGet](https://img.shields.io/nuget/v/DeltaMapper?logo=nuget&label=NuGet&color=004880)](https://www.nuget.org/packages/DeltaMapper)
[![Downloads](https://img.shields.io/nuget/dt/DeltaMapper?logo=nuget&label=downloads&color=004880)](https://www.nuget.org/packages/DeltaMapper)
[![.NET 8 | 9 | 10 | 11](https://img.shields.io/badge/.NET-8%20%7C%209%20%7C%2010%20%7C%2011-512BD4?logo=dotnet&logoColor=white)](.github/workflows/ci.yml)
[![License: MIT](https://img.shields.io/badge/license-MIT-blue)](LICENSE)

- **Familiar API.** `Profile`, `CreateMap`, `ForMember`, `ReverseMap`, assembly scanning and an injected `IMapper`.
- **Know what changed.** `Patch` maps onto an existing object and returns a list of what changed.
- **Source generator.** `[GenerateMap]` writes plain C# at build time; analyzers flag unmapped members.
- **EF Core projections.** `ProjectTo` reuses your profiles as EF Core query projections, records included.
- **Fits your app.** DI registration, middleware, startup validation and OpenTelemetry spans.

## Quick start

```bash
dotnet add package DeltaMapper
```

```csharp
public class UserProfile : Profile
{
    public UserProfile()
    {
        CreateMap<User, UserDto>()
            .ForMember(d => d.FullName, o => o.MapFrom(s => $"{s.First} {s.Last}"))
            .ReverseMap();
    }
}

builder.Services.AddDeltaMapper(cfg => cfg.AddProfilesFromAssemblyContaining<UserProfile>());

// In any class that takes IMapper
UserDto dto = mapper.Map<UserDto>(user);

MappingDiff<User> diff = mapper.Patch(dto, user);   // writes dto onto user
foreach (var change in diff.Changes)
    Console.WriteLine($"{change.PropertyName}: {change.From} -> {change.To}");
```

Requires .NET 8 or later: ships net8.0, net9.0 and net10.0 assets; tested on .NET 11.

Coming from AutoMapper? Start with the [migration guide](docs/migration-from-automapper.md).

## Performance

Mean time per map in nanoseconds on .NET 10; lower is better. DeltaMapper rows use the source generator.

| | Flat object | Nested object | 10-item list |
|---|--:|--:|--:|
| **DeltaMapper**, direct call | 10.1 | 17.0 | 111.0 |
| **DeltaMapper**, through `IMapper` | 15.6 | 19.7 | 106.7 |
| Mapperly 4.3.1 | 10.4 | 15.7 | 107.7 |
| AutoMapper 14.0.0 | 40.8 | 37.4 | 219.4 |
| Hand-written | 9.2 | 16.2 | 96.1 |

Each column is one run on a GitHub-hosted runner, so compare down a column. Allocations and the runtime `Profile` path: [BENCHMARKS.md](BENCHMARKS.md).

## Packages

| Package | NuGet | Adds |
|---|---|---|
| `DeltaMapper` | [![NuGet](https://img.shields.io/nuget/v/DeltaMapper?label=&logo=nuget&color=004880)](https://www.nuget.org/packages/DeltaMapper) | Profiles, `IMapper`, `Patch`, `ProjectTo`, DI |
| `DeltaMapper.SourceGen` | [![NuGet](https://img.shields.io/nuget/v/DeltaMapper.SourceGen?label=&logo=nuget&color=004880)](https://www.nuget.org/packages/DeltaMapper.SourceGen) | `[GenerateMap]` source generator and analyzers |
| `DeltaMapper.EFCore` | [![NuGet](https://img.shields.io/nuget/v/DeltaMapper.EFCore?label=&logo=nuget&color=004880)](https://www.nuget.org/packages/DeltaMapper.EFCore) | EF Core proxy detection, `ProjectTo` on `IQueryable` |
| `DeltaMapper.OpenTelemetry` | [![NuGet](https://img.shields.io/nuget/v/DeltaMapper.OpenTelemetry?label=&logo=nuget&color=004880)](https://www.nuget.org/packages/DeltaMapper.OpenTelemetry) | An `Activity` span for each map |

## Documentation

- [API reference](docs/api-reference.md): profiles, conventions, flattening, converters, conditions, DI
- [Change tracking](docs/change-tracking.md): `Patch`, `MappingDiff<T>` and change paths
- [Source generator](docs/source-generator.md): `[GenerateMap]`, attributes and diagnostics
- [EF Core](docs/efcore-integration.md): `ProjectTo` and proxy detection
- [OpenTelemetry](docs/opentelemetry.md): tracing spans
- [Migrating from AutoMapper](docs/migration-from-automapper.md)
- [Benchmarks](BENCHMARKS.md)

## Contributing

Ask in [Discussions](https://github.com/OrodruinLabs/DeltaMapper/discussions), report bugs in [Issues](https://github.com/OrodruinLabs/DeltaMapper/issues), and read [CONTRIBUTING.md](CONTRIBUTING.md) before a pull request.

## License

[MIT](LICENSE)
