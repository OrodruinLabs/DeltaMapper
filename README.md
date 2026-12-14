<p align="center">
  <img src="https://raw.githubusercontent.com/OrodruinLabs/DeltaMapper/main/assets/banner.png" alt="DeltaMapper — map only what changed; diff-aware .NET object mapping" width="100%" />
</p>

<h1 align="center">DeltaMapper</h1>

<p align="center"><em>Diff-aware .NET object mapper with an optional source generator. MIT licensed. Minimal dependencies.</em></p>

<p align="center">
  <a href="https://www.nuget.org/packages/DeltaMapper"><img src="https://img.shields.io/nuget/v/DeltaMapper.svg" alt="NuGet" /></a>
  <a href="https://www.nuget.org/packages/DeltaMapper"><img src="https://img.shields.io/nuget/dt/DeltaMapper.svg" alt="Downloads" /></a>
  <a href="https://github.com/OrodruinLabs/DeltaMapper/actions/workflows/ci.yml"><img src="https://github.com/OrodruinLabs/DeltaMapper/actions/workflows/ci.yml/badge.svg" alt="Build" /></a>
  <a href="LICENSE"><img src="https://img.shields.io/badge/License-MIT-blue.svg" alt="License: MIT" /></a>
  <img src="https://img.shields.io/badge/.NET-8.0%20%7C%209.0%20%7C%2010.0%20%7C%2011.0-512BD4" alt=".NET 8 | 9 | 10 | 11" />
</p>

---

## Benchmarks at a Glance

| Scenario | DeltaMapper (source-generated) | Mapperly | AutoMapper | Hand-written |
|----------|-------------------------------:|---------:|-----------:|-------------:|
| **Flat object** (5 props) | 9.8 ns direct · 17.1 ns via `IMapper` / 48 B | 8.8 ns / 48 B | 42.0 ns / 48 B | 8.5 ns / 48 B |
| **Nested object** (2 levels) | 20.11 ns / 120 B | 16.94 ns / 120 B | 40.84 ns / 120 B | 16.95 ns / 120 B |
| **Collection** (10 items) | 130.0 ns / 520 B | 133.2 ns / 520 B | 282.1 ns / 712 B | 131.5 ns / 520 B |

> `[GenerateMap]` maps; nested and collection rows go through `IMapper`. Each row one run on a GitHub-hosted runner, so compare columns within a row. Full results, including the runtime `Profile` path, are in [BENCHMARKS.md](BENCHMARKS.md).

---

## Why DeltaMapper?

- **Close to hand-written with the source generator** — a direct call to a generated map takes 9.8 ns, and hand-written code 8.5 ns in the same run, on a 5-property object
- **`MappingDiff<T>`** — map _and_ get a structured change set in one call
- **Source generator** — `[GenerateMap]` emits assignment code at build time, zero reflection; `[IgnoreMember]`, `[MapMember]`, and `[NullSubstitute]` attributes customize maps without runtime Profiles
- **Full IMapper pipeline** — DI, middleware, hooks, EF Core proxy detection, OpenTelemetry tracing
- **`ProjectTo`** — translate profile maps into EF Core SQL projections, records and constructor types included
- **`IncludeMembers` and two-way validation** — build commands from envelopes, with ambiguous members rejected when the configuration is built; `AssertConfigurationIsValid()` with `MemberList.Both`

## Get Started

```bash
dotnet add package DeltaMapper
```

```csharp
// 1. Define a profile
public class UserProfile : Profile
{
    public UserProfile()
    {
        CreateMap<User, UserDto>()
            .ForMember(d => d.FullName, o => o.MapFrom(s => $"{s.First} {s.Last}"))
            .ReverseMap();
    }
}

// 2. Build & map
var mapper = MapperConfiguration.Create(cfg => cfg.AddProfile<UserProfile>())
    .CreateMapper();

var dto = mapper.Map<User, UserDto>(user);
```

<details>
<summary>Optional packages</summary>

```bash
dotnet add package DeltaMapper.SourceGen          # compile-time codegen
dotnet add package DeltaMapper.EFCore             # EF Core proxy awareness + ProjectTo extensions
dotnet add package DeltaMapper.OpenTelemetry      # Activity spans
```

</details>

Requires .NET 8+ (ships net8.0, net9.0, and net10.0 assets; tested on .NET 11).

## Built-in Change Tracking

```csharp
var diff = mapper.Patch(updateDto, existingUser);

if (diff.HasChanges)
    await auditLog.RecordAsync(userId, diff.Changes);
```

`diff.Changes` is `IReadOnlyList<PropertyChange>` — each entry has `PropertyName`, `From`, `To`, `ChangeKind`. Nested paths use dot-notation (`"Address.City"`), with `[i]` for a list element and `[key]` for a dictionary entry (`"Items[0].Name"`, `"Scores[math]"`); a multi-dimensional array member reads `"Grid[0,1]"`, and a member whose dimensions change is one `Modified` entry. An element added to or removed from a set is reported on the set member (`"Tags"`).

## EF Core ProjectTo

Project directly from an `IQueryable` to a DTO using your existing profile — no separate projection configuration needed. The projection is built from the same member bindings as `Map`, and EF Core translates it to SQL.

```csharp
var dtos = await mapper.ProjectTo<Order, OrderDto>(dbContext.Orders.Where(o => o.IsActive))
    .ToListAsync();

// Positional records and constructor-only DTOs project too (1.3.0)
public record OrderSummary(int Id, string? CustomerName, OrderStatusDto Status);
```

`ProjectTo` supports convention matching, `ForMember`/`MapFrom`, `Ignore`, `NullSubstitute`, flattening, unflattening, `IncludeMembers`, nested objects, collections and arrays, records and constructor-only types, and enum-to-enum by name. `BeforeMap`, `AfterMap`, `ConstructUsing`, `Condition` and a member it cannot translate make it throw a `DeltaMapperException` that names the map, and the member where there is one. A self-referential navigation is left out of the projection. The `DeltaMapper.EFCore` package keeps its `query.ProjectTo<Order, OrderDto>(config)` extension methods. See the [EF Core guide](docs/efcore-integration.md) for details.

## Envelopes with IncludeMembers

Build a command from a request envelope's body. A member that both the envelope and the body could fill has to be stated, so a body can never silently replace an envelope value:

```csharp
CreateMap<Authenticated<CreatePerson>, CreatePersonCommand>()
    .IncludeMembers(s => s.Body);   // First, Last from Body; ActorId from the envelope's Actor.Id
```

If the envelope and the body could both fill a member, or a member is configured by two `ForMember` calls, the configuration does not build until one `ForMember` says which source is meant. `AssertConfigurationIsValid()` with `MemberList.Both` also checks that every destination member is filled and every source member is read.

## Flattening and Unflattening

DeltaMapper automatically flattens nested objects to flat DTOs and unflattens flat DTOs back to nested objects — no configuration needed.

```csharp
// Source model
public class Order
{
    public int Id { get; set; }
    public Customer? Customer { get; set; }
}
public class Customer { public string? Name { get; set; } }

// Flat DTO — convention maps Order.Customer.Name → CustomerName
public class OrderFlatDto
{
    public int Id { get; set; }
    public string? CustomerName { get; set; }
}

// Flattening: nested → flat
var flat = mapper.Map<Order, OrderFlatDto>(order);
// flat.CustomerName == order.Customer.Name

// Unflattening: flat → nested (reverse map or separate CreateMap)
var restored = mapper.Map<OrderFlatDto, Order>(flat);
// restored.Customer.Name == flat.CustomerName
```

A null intermediate object in the flattened chain does not throw: reference and nullable destination members receive null, and non-nullable value-type members keep their value. Multi-level chains (`Customer.Address.Zip` → `CustomerAddressZip`) are also resolved automatically.

## Assembly Scanning

Register all profiles in an assembly in one call instead of listing them individually.

```csharp
// Scan by assembly reference
var mapper = MapperConfiguration.Create(cfg =>
    cfg.AddProfilesFromAssembly(typeof(UserProfile).Assembly))
    .CreateMapper();

// Or scan by any type in the target assembly
var mapper = MapperConfiguration.Create(cfg =>
    cfg.AddProfilesFromAssemblyContaining<UserProfile>())
    .CreateMapper();
```

Abstract profiles and profiles without a parameterless constructor are silently skipped. Assembly scanning and explicit `AddProfile<T>()` calls can be combined in the same configuration.

## Type Converters

Register a global converter for a type pair once and it applies automatically across all maps.

```csharp
var mapper = MapperConfiguration.Create(cfg =>
{
    cfg.CreateTypeConverter<string, DateTime>(s => DateTime.Parse(s));
    cfg.CreateTypeConverter<int, string>(i => i.ToString("D6"));
    cfg.AddProfilesFromAssemblyContaining<UserProfile>();
})
.CreateMapper();

// Any map with a string → DateTime property pair now uses the converter
var dto = mapper.Map<OrderRequest, OrderDto>(request);
```

## Conditional Mapping

Skip a property mapping when a condition is not met — the destination property keeps its default or existing value.

```csharp
public class OrderProfile : Profile
{
    public OrderProfile()
    {
        CreateMap<Order, OrderDto>()
            .ForMember(d => d.Discount, o => o.Condition(s => s.IsPremiumCustomer))
            .ForMember(d => d.Notes, o => o.Condition(s => s.Notes != null));
    }
}
```

Conditions work alongside `MapFrom` and `NullSubstitute` — the condition is evaluated first, and if false the member option is skipped entirely. `Ignore` and `Condition` cannot be combined on the same member; use `Condition` alone to conditionally skip mapping.

## Source Generator Attributes

`DeltaMapper.SourceGen` attributes let you customize compile-time maps directly on the profile class — no runtime Profile or `ForMember` calls required.

```bash
dotnet add package DeltaMapper.SourceGen
```

```csharp
[GenerateMap(typeof(User), typeof(UserDto))]
[IgnoreMember(typeof(User), typeof(UserDto), nameof(UserDto.InternalId))]
[MapMember(typeof(User), typeof(UserDto), nameof(UserDto.FullName), nameof(User.Name))]
[NullSubstitute(typeof(User), typeof(UserDto), nameof(UserDto.DisplayName), "Anonymous")]
public partial class UserMappingProfile { }
```

| Attribute | Effect |
|---|---|
| `[IgnoreMember(src, dst, member)]` | Exclude a destination member from the generated map |
| `[MapMember(src, dst, dstMember, srcMember)]` | Rename: map a source member to a differently named destination member |
| `[NullSubstitute(src, dst, member, value)]` | Use `value` when the source member is null |

Each attribute takes explicit `(Type sourceType, Type destinationType, ...)` so a single profile class can carry attributes for multiple type pairs without ambiguity.

New diagnostics added alongside these attributes:

| Code | Severity | Description |
|---|---|---|
| DM003 | Warning | Attribute references a property that does not exist on the type |
| DM004 | Warning | `[MapMember]` source and destination property types are incompatible |
| DM005 | Error | The destination has no constructor the profile class can call without arguments or has several that compete for that call, or has a `required` member the generated code leaves unset and no `[SetsRequiredMembers]`; the pair is not generated. Map it with `CreateMap` |

## Performance

DeltaMapper gives you three ways to call a map:

- **Direct call to generated code** (`MyProfile.MapUserToUserDto(src)`) — closest to hand-written code, for hot paths.
- **Generated code through `IMapper`** — the generated map behind the injectable `IMapper` API; see the [source generator guide](docs/source-generator.md) for when it applies.
- **Runtime `Profile`** — the full feature set (`ForMember`, `IncludeMembers`, `ProjectTo`, hooks), compiled once at startup. For hot paths, add `[GenerateMap]`.

| Scenario | DeltaMapper (source-generated) | Mapperly | AutoMapper | Hand-written |
|----------|-------------------------------:|---------:|-----------:|-------------:|
| **Flat object** (5 props) | 9.8 ns direct · 17.1 ns via `IMapper` / 48 B | 8.8 ns / 48 B | 42.0 ns / 48 B | 8.5 ns / 48 B |
| **Nested object** (2 levels) | 20.11 ns / 120 B | 16.94 ns / 120 B | 40.84 ns / 120 B | 16.95 ns / 120 B |
| **Collection** (10 items) | 130.0 ns / 520 B | 133.2 ns / 520 B | 282.1 ns / 712 B | 131.5 ns / 520 B |

Per single mapping operation, .NET 10, each row one run on a GitHub-hosted runner, so compare columns within a row.

[Full benchmark results, including the runtime `Profile` path, and methodology](BENCHMARKS.md)

## Documentation

| Guide | Description |
|---|---|
| [API Reference](docs/api-reference.md) | MapperConfiguration, Profile, IMapper, conventions, flattening, assembly scanning, type converters, middleware, DI |
| [Source Generator](docs/source-generator.md) | `[GenerateMap]`, source gen attributes, direct calls, analyzer diagnostics |
| [EF Core Integration](docs/efcore-integration.md) | Proxy detection, lazy loading safety, `ProjectTo` |
| [OpenTelemetry Tracing](docs/opentelemetry.md) | Activity spans and performance notes |
| [Migration from AutoMapper](docs/migration-from-automapper.md) | Concept mapping table, rename scripts |

## Getting Help

- [GitHub Issues](https://github.com/OrodruinLabs/DeltaMapper/issues) — bug reports and feature requests
- [GitHub Discussions](https://github.com/OrodruinLabs/DeltaMapper/discussions) — questions and community support

## Contributing

Contributions are welcome. Please open an issue first to discuss what you'd like to change.

1. Fork the repo
2. Create a branch (`git checkout -b my-feature`)
3. Make your changes and add tests
4. Run `dotnet test` to verify all tests pass
5. Open a pull request

## License

MIT. See [LICENSE](LICENSE).
