# DeltaMapper

Diff-aware object mapping for .NET: map an update onto an object and get back what changed. MIT licensed.

- **Familiar API.** `Profile`, `CreateMap`, `ForMember`, `ReverseMap`, assembly scanning and an injected `IMapper`.
- **Know what changed.** `Patch` maps onto an existing object and returns a list of what changed.
- **Source generator.** `[GenerateMap]` writes plain C# at build time; analyzers flag unmapped members.
- **EF Core projections.** `ProjectTo` reuses your profiles as EF Core query projections, records included.
- **Fits your app.** DI registration, middleware, startup validation and OpenTelemetry spans.

## Install

```bash
dotnet add package DeltaMapper
dotnet add package DeltaMapper.SourceGen
dotnet add package DeltaMapper.EFCore
dotnet add package DeltaMapper.OpenTelemetry
```

Requires .NET 8 or later: ships net8.0, net9.0 and net10.0 assets; tested on .NET 11.

## Quick start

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

## Performance

Mean time per map in nanoseconds on .NET 10; lower is better. DeltaMapper rows use the source generator.

| | Flat object | Nested object | 10-item list |
|---|--:|--:|--:|
| **DeltaMapper**, direct call | 10.1 | 17.0 | 111.0 |
| **DeltaMapper**, through `IMapper` | 15.6 | 19.7 | 106.7 |
| Mapperly 4.3.1 | 10.4 | 15.7 | 107.7 |
| AutoMapper 14.0.0 | 40.8 | 37.4 | 219.4 |
| Hand-written | 9.2 | 16.2 | 96.1 |

Each column is one run on a GitHub-hosted runner, so compare down a column. Allocations and the runtime `Profile` path: [BENCHMARKS.md](https://github.com/OrodruinLabs/DeltaMapper/blob/main/BENCHMARKS.md).

## Documentation

- [API reference](https://github.com/OrodruinLabs/DeltaMapper/blob/main/docs/api-reference.md)
- [Change tracking](https://github.com/OrodruinLabs/DeltaMapper/blob/main/docs/change-tracking.md)
- [Source generator](https://github.com/OrodruinLabs/DeltaMapper/blob/main/docs/source-generator.md)
- [EF Core](https://github.com/OrodruinLabs/DeltaMapper/blob/main/docs/efcore-integration.md)
- [OpenTelemetry](https://github.com/OrodruinLabs/DeltaMapper/blob/main/docs/opentelemetry.md)
- [Migrating from AutoMapper](https://github.com/OrodruinLabs/DeltaMapper/blob/main/docs/migration-from-automapper.md)

Ask in [Discussions](https://github.com/OrodruinLabs/DeltaMapper/discussions) or report bugs in [Issues](https://github.com/OrodruinLabs/DeltaMapper/issues). Source: [GitHub](https://github.com/OrodruinLabs/DeltaMapper).
