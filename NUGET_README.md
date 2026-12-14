# DeltaMapper

Diff-aware .NET object mapper with an optional source generator. MIT licensed. Minimal dependencies.

## Why DeltaMapper?

- **Close to hand-written with the source generator** — a direct call to a generated map takes 5.9 ns, and hand-written code 5.9 ns in the same run, on a 5-property object
- **`MappingDiff<T>`** — map and get a structured change set in one call
- **Source generator** — `[GenerateMap]` emits assignment code at build time, zero reflection; `[IgnoreMember]`, `[MapMember]`, and `[NullSubstitute]` attributes customize maps without runtime Profiles
- **Full IMapper pipeline** — DI, middleware, hooks, EF Core proxy detection, OpenTelemetry tracing
- **`ProjectTo`** — translate profile maps into EF Core SQL projections, records and constructor types included
- **`IncludeMembers` and two-way validation** — build commands from envelopes, with ambiguous members rejected when the configuration is built; `AssertConfigurationIsValid()` with `MemberList.Both`

## Install

```bash
dotnet add package DeltaMapper                    # core runtime
dotnet add package DeltaMapper.SourceGen          # optional: compile-time codegen
dotnet add package DeltaMapper.EFCore             # optional: EF Core proxy awareness + ProjectTo extensions
dotnet add package DeltaMapper.OpenTelemetry      # optional: Activity spans
```

Requires .NET 8+ (binaries for net8.0, net9.0, and net10.0).

## Quick Start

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

var mapper = MapperConfiguration.Create(cfg => cfg.AddProfile<UserProfile>())
    .CreateMapper();

var dto = mapper.Map<User, UserDto>(user);
```

## Built-in Change Tracking

```csharp
var diff = mapper.Patch(updateDto, existingUser);

if (diff.HasChanges)
    await auditLog.RecordAsync(userId, diff.Changes);
```

## EF Core ProjectTo

Project directly from an `IQueryable` to a DTO, records included — EF Core translates the projection to SQL. `BeforeMap`, `AfterMap`, `ConstructUsing`, `Condition` and a member the projection cannot translate make it throw a `DeltaMapperException` that names the map, and the member where there is one. A self-referential navigation is left out of the projection.

```csharp
var dtos = await mapper.ProjectTo<Order, OrderDto>(dbContext.Orders.Where(o => o.IsActive))
    .ToListAsync();
```

## IncludeMembers

```csharp
// Command from an envelope's Body; a member both could fill must be stated with ForMember,
// or the configuration does not build
CreateMap<Authenticated<CreatePerson>, CreatePersonCommand>()
    .IncludeMembers(s => s.Body);
```

## Flattening and Unflattening

Nested objects are flattened to flat DTOs and back automatically — no configuration required.

```csharp
// Order.Customer.Name → CustomerName (flattening)
CreateMap<Order, OrderFlatDto>();

// CustomerName → Customer.Name (unflattening)
CreateMap<OrderFlatDto, Order>();
```

## Assembly Scanning

```csharp
// Register all profiles in an assembly in one call
cfg.AddProfilesFromAssemblyContaining<UserProfile>();
```

## Type Converters

```csharp
// Apply a conversion across every map that has a matching type pair
cfg.CreateTypeConverter<string, DateTime>(s => DateTime.Parse(s));
```

## Conditional Mapping

```csharp
// Skip mapping a property when a condition is not met
CreateMap<Order, OrderDto>()
    .ForMember(d => d.Discount, o => o.Condition(s => s.IsPremiumCustomer));
```

## Source Generator Attributes

Customize compile-time maps with attributes on the `partial` profile class — no runtime Profile required.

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
| `[MapMember(src, dst, dstMember, srcMember)]` | Map a source member to a differently named destination member |
| `[NullSubstitute(src, dst, member, value)]` | Use `value` when the source member is null |

Requires `DeltaMapper.SourceGen`.

## Performance

Source-generated maps run close to hand-written code. For hot paths, add `[GenerateMap]`; runtime profiles give you the full feature set.

| Scenario | DeltaMapper (source-generated) | Mapperly | AutoMapper | Hand-written |
|----------|-------------------------------:|---------:|-----------:|-------------:|
| **Flat object** (5 props) | 5.9 ns direct · 9.3 ns via `IMapper` / 48 B | 5.8 ns / 48 B | 29.2 ns / 48 B | 5.9 ns / 48 B |
| **Nested object** (2 levels) | 31.33 ns / 120 B | 27.36 ns / 120 B | 56.37 ns / 120 B | 26.15 ns / 120 B |
| **Collection** (10 items) | 163.4 ns / 592 B | 138.9 ns / 520 B | 292.8 ns / 712 B | 173.6 ns / 592 B |

Per single mapping operation, .NET 10, each row one run on a GitHub-hosted runner, so compare columns within a row. Full results, including the runtime `Profile` path: [BENCHMARKS.md](https://github.com/OrodruinLabs/DeltaMapper/blob/main/BENCHMARKS.md).

## Getting Help

- [GitHub Issues](https://github.com/OrodruinLabs/DeltaMapper/issues) — bug reports and feature requests
- [GitHub Discussions](https://github.com/OrodruinLabs/DeltaMapper/discussions) — questions

## Links

- [GitHub](https://github.com/OrodruinLabs/DeltaMapper)
- [API Reference](https://github.com/OrodruinLabs/DeltaMapper/blob/main/docs/api-reference.md)
- [EF Core Integration](https://github.com/OrodruinLabs/DeltaMapper/blob/main/docs/efcore-integration.md)
- [Source Generator Guide](https://github.com/OrodruinLabs/DeltaMapper/blob/main/docs/source-generator.md)
- [Migration from AutoMapper](https://github.com/OrodruinLabs/DeltaMapper/blob/main/docs/migration-from-automapper.md)
- [Benchmarks](https://github.com/OrodruinLabs/DeltaMapper/blob/main/BENCHMARKS.md)
