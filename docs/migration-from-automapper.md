# Migrating from AutoMapper to DeltaMapper

This guide covers the mechanical steps for replacing AutoMapper with DeltaMapper in an existing project. DeltaMapper mirrors many common AutoMapper patterns (profiles, `CreateMap`, `ForMember`, `ReverseMap`, `IMapper`), so many maps move over with small edits. The two libraries are not identical: read the differences below and run `AssertConfigurationIsValid()` and your tests after migrating.

---

## Package swap

```
dotnet remove package AutoMapper
dotnet remove package AutoMapper.Extensions.Microsoft.DependencyInjection   # only if referenced; AutoMapper 13+ includes DI in the main package
dotnet add package DeltaMapper
```

---

## Concept mapping

| AutoMapper | DeltaMapper | Notes |
|---|---|---|
| `Profile` | `Profile` | Same base class name — no rename needed |
| `CreateMap<Src, Dst>()` | `CreateMap<Src, Dst>()` | Same signature |
| `ForMember(d => d.P, o => o.MapFrom(...))` | `ForMember(d => d.P, o => o.MapFrom(...))` | Same signature |
| `ForMember(d => d.P, o => o.Ignore())` | `ForMember(d => d.P, o => o.Ignore())` | Same signature |
| `ForMember(d => d.P, o => o.NullSubstitute(v))` | `ForMember(d => d.P, o => o.NullSubstitute(v))` | Same signature |
| `BeforeMap((src, dst) => ...)` | `BeforeMap((src, dst) => ...)` | Same signature |
| `AfterMap((src, dst) => ...)` | `AfterMap((src, dst) => ...)` | Same signature |
| `ReverseMap()` | `ReverseMap()` | Same signature |
| `MapperConfiguration` (ctor) | `MapperConfiguration.Create(cfg => ...)` | Static factory replaces `new MapperConfiguration(cfg => ...)` |
| `cfg.AddProfile<P>()` | `cfg.AddProfile<P>()` | Same signature |
| `cfg.AddMaps(assembly)` | `cfg.AddProfilesFromAssembly(assembly)` | See [Assembly Scanning](#assembly-scanning) below |
| `config.AssertConfigurationIsValid()` | `config.AssertConfigurationIsValid()` — runtime validation at startup | Throws `DeltaMapperException` with details if any destination property or constructor parameter (including record positional parameters) is unmapped. DM001/DM002 compile-time diagnostics are also available via source generator. |
| `mapper.Map<T>(src)` | `mapper.Map<T>(src)` | Same signature |
| `mapper.Map<Src, Dst>(src)` | `mapper.Map<Src, Dst>(src)` | Same signature |
| `mapper.Map(src, dst)` | `mapper.Map(src, dst)` | Source and destination types inferred at runtime. Semi-generic `mapper.Map<TDest>(src, dst)` also available when source type inference is desired. A class built through a constructor returns a new instance unless the configuration calls `FillExistingDestinationsInPlace()` (1.4.0); see the [API reference](api-reference.md#fillexistingdestinationsinplace-140). |
| `mapper.Map(src, srcType, dstType)` | `mapper.Map(src, srcType, dstType)` | Same signature |
| `CreateMap<S,D>(MemberList.None)` | `CreateMap<S,D>(MemberList.None)` | `Destination` (default), `Source` and `None` as in AutoMapper, plus `Both` (checks both sides) |
| `IncludeMembers(s => s.Inner)` | `IncludeMembers(s => s.Inner)` | AutoMapper takes the first match; DeltaMapper refuses to build a map where the source and an included member could both fill a member, until `ForMember` states which; see the [API reference](api-reference.md#includemembers) |
| `mapper.ProjectTo<T>(query)` | `mapper.ProjectTo<T>(query)` (1.3.0) | Parameters go in a dictionary (1.4.0), with no member expansion arguments; see [EF Core ProjectTo](#ef-core-projectto) below |

---

## DI registration

**AutoMapper 14.x and earlier:**

```csharp
// Program.cs
builder.Services.AddAutoMapper(typeof(UserProfile).Assembly);
```

**AutoMapper 15.x to 17.x:** every `AddAutoMapper` overload takes the configuration action first, and the action sets `cfg.LicenseKey`:

```csharp
// Program.cs
builder.Services.AddAutoMapper(cfg => cfg.LicenseKey = "<key>", typeof(UserProfile).Assembly);
```

**DeltaMapper:**

```csharp
// Program.cs
using DeltaMapper;

builder.Services.AddDeltaMapper(cfg =>
{
    cfg.AddProfilesFromAssemblyContaining<UserProfile>();
});
```

`AddDeltaMapper` takes no license key. Remove the `cfg.LicenseKey` line.

`AddDeltaMapper` registers `IMapper` as a singleton. When a map uses a member resolver (the counterpart of `IValueResolver`) or a type converter from DI (the counterpart of an `ITypeConverter` class), it registers `IMapper` as scoped instead, so inject it where a scoped service can be injected; see [Member resolvers](api-reference.md#member-resolvers-150) and [Type converters from DI](api-reference.md#type-converters-from-di-150).

Several `AddDeltaMapper` calls merge, as several `AddAutoMapper` calls do: see [Several calls](api-reference.md#several-calls-160).

Code that builds the configuration by hand changes the same way. From 15.0 the `MapperConfiguration` constructor takes an `ILoggerFactory` as a second argument (`new MapperConfiguration(cfg => ..., loggerFactory)`). `MapperConfiguration.Create` takes only the configuration action, so drop the logger factory argument.

---

## Assembly Scanning

AutoMapper discovers profiles via `cfg.AddMaps(assembly)`. DeltaMapper offers two equivalent methods:

```csharp
// By Assembly reference
cfg.AddProfilesFromAssembly(typeof(UserProfile).Assembly);

// By marker type (resolves assembly from typeof(T))
cfg.AddProfilesFromAssemblyContaining<UserProfile>();
```

Both methods skip abstract profiles and profiles without a parameterless constructor. They can be combined with explicit `AddProfile<T>()` calls in the same configuration.

---

## Flattening and Unflattening

AutoMapper flattens by convention, and unflattens only on a map created with `ReverseMap()`. DeltaMapper flattens and unflattens by convention on any map.

```csharp
// AutoMapper
CreateMap<Order, OrderFlatDto>().ReverseMap();   // Order.Customer.Name → CustomerName, and back through ReverseMap

// DeltaMapper — both directions work by convention, with or without ReverseMap
CreateMap<Order, OrderFlatDto>();   // Order.Customer.Name → CustomerName
CreateMap<OrderFlatDto, Order>();   // CustomerName → Customer.Name
```

---

## Constructor selection

For a destination with no `init`-only member, a non-public parameterless constructor and a public constructor with parameters, runtime `Map` and `ProjectTo` create it through the parameterless constructor and assign its members. AutoMapper (14.0.0 and 17.0.0) picks the largest constructor it can resolve. `ConstructUsing` chooses the public one:

```csharp
CreateMap<OrderDto, Order>()
    .ConstructUsing(s => new Order(s.Id, s.Name));
```

A `[GenerateMap]` map needs a constructor that the profile class can call without arguments for the destination (one with no parameters or only optional or `params` ones, and not several that compete for that call). The generated object initializer sets each `required` property that has a source member; a required field, or a required property with no source member or with one whose type does not convert, needs `[SetsRequiredMembers]` on that constructor. The generator reports DM005 for the pair otherwise. Use the runtime map for such a destination.

---

## Type Converters

AutoMapper converts between two types with `ConvertUsing`, given a lambda or an `ITypeConverter<TSource, TDestination>` class. DeltaMapper registers a lambda with `CreateTypeConverter`, and a converter class with `CreateTypeConverter<TSource, TDest, TConverter>()`:

**AutoMapper:**

```csharp
cfg.CreateMap<string, DateTime>().ConvertUsing(s => DateTime.Parse(s));
// or
public class StringToDateTimeConverter : ITypeConverter<string, DateTime>
{
    public DateTime Convert(string source, DateTime destination, ResolutionContext context) => DateTime.Parse(source);
}
cfg.CreateMap<string, DateTime>().ConvertUsing<StringToDateTimeConverter>();
```

**DeltaMapper:**

```csharp
cfg.CreateTypeConverter<string, DateTime>(s => DateTime.Parse(s));
// or, for a class built from the service provider (Convert takes only the source)
cfg.CreateTypeConverter<string, DateTime, StringToDateTimeConverter>();
```

The converter is registered globally and applies to every map that has a member pair of exactly those types. A null source value is not passed to it; the destination gets `default`. Type converters run in `Map` only: `ProjectTo` projects such a member as the pair would be without the converter (nested map, collection, numeric or enum cast), and throws `DeltaMapperException` when the pair has no such conversion.

---

## Inheritance maps

`Include` and `IncludeBase` link a derived map to a base map, as in AutoMapper:

```csharp
CreateMap<Animal, AnimalDto>().Include<Dog, DogDto>();
CreateMap<Dog, DogDto>();
```

The differences:

- A base map runs a derived map only for a linked pair. A derived type with no link keeps running the base map. There is no `IncludeAllDerived`.
- A `ForMember` on the derived map replaces the whole inherited member. AutoMapper merges per option, so a base `Condition` or `NullSubstitute` survives a derived `MapFrom` there and not here.
- Both maps need their own `CreateMap`. `Build` throws for a pair that is linked to itself, to two bases, or whose source is the base source.
- `Map<TDestination>(object)` and `Map(object, Type, Type)` map a class with no map of its own with the map of its nearest mapped base class. Only the source side falls back, and only to compiled maps.
- `ProjectTo` builds the derived DTOs from the links too, so a query returns each row as its derived DTO; see [Polymorphic projections](efcore-integration.md#polymorphic-projections-150).
- `ValidationRules.DerivedMapNotIncluded` finds a derived map that no link joins to its base.

The rest, with the dispatch rules, is in the [API reference](api-reference.md#inheritance-include-and-includebase).

---

## EF Core ProjectTo

Since 1.3.0, `IMapper` has `ProjectTo`, so the AutoMapper call shape works:

**AutoMapper:**

```csharp
var dtos = await mapper.ProjectTo<OrderDto>(dbContext.Orders).ToListAsync();
```

**DeltaMapper:**

```csharp
var dtos = await mapper.ProjectTo<OrderDto>(dbContext.Orders).ToListAsync();
// or, with the source type stated
var same = await mapper.ProjectTo<Order, OrderDto>(dbContext.Orders).ToListAsync();
```

The `DeltaMapper.EFCore` extension methods that take a `MapperConfiguration` (`query.ProjectTo<Order, OrderDto>(config)`) still work. DeltaMapper's `ProjectTo` takes no member-expansion arguments. Since 1.4.0 it takes parameters as a dictionary, not an anonymous object: declare `ProjectionParameter.Of<T>("now")` in a `MapFrom` and pass `new Dictionary<string, object?> { ["now"] = DateTime.UtcNow }`. See [Projection parameters](api-reference.md#projection-parameters-140).

Supported: convention matching, `ForMember`/`MapFrom`, `Ignore`, `NullSubstitute`, flattening, unflattening, `IncludeMembers`, nested objects, collections, records and constructor-only types, enums mapped by name, and projection parameters (`ProjectionParameter.Of<T>` with an `IReadOnlyDictionary<string, object?>`). `BeforeMap`, `AfterMap`, `ConstructUsing` and `Condition` throw `DeltaMapperException` when the projection is built, as does a type converter on a pair with no other conversion a query can run. See [EF Core Integration](efcore-integration.md) for the full list.

---

## What you meet first

| AutoMapper | DeltaMapper |
|---|---|
| `ForAllMembers(o => o.Condition((s, d, m) => m != null))` | `SkipNullSourceMembers()` on the configuration or on one map (1.6.0), with `o.AllowNull()` on a member that still takes a null; for other conditions put `Condition` on each member. `ForAllMembers` is not provided. See [Skipping null source members](api-reference.md#skipping-null-source-members-160). |
| `ForPath` | Not provided. `ForMember` names a direct member of the destination; a nested member throws `ArgumentException` (1.6.0). Fill a nested member by unflattening (`HomeCity` into `Home.City`) or with `MapFrom(f => new Addr { City = f.City })` on `Home`. Both give `Home` a new object. |
| `ForCtorParam` | Use `ForMember` on the property with the parameter's name: `ForMember(d => d.Age, o => o.MapFrom(...))` on a record sets `Age`. For a parameter with no such property, use `ConstructUsing` (`Map` only; `ProjectTo` does not support it). |
| `context.Items`, `opt.Items["k"]` | Pass a dictionary to `MapWithParameters` or `Patch` (1.6.0) and read it with `ProjectionParameter.Of<T>("name")` in `MapFrom` or `Condition`. Lambdas only, not resolvers or converters. A map with `Condition` is refused by `ProjectTo`, and a missing or mistyped value throws and names the parameter. `ProjectTo` takes the same values as [projection parameters](api-reference.md#projection-parameters-140). For services, use a [member resolver](api-reference.md#member-resolvers-150). See [Parameters in Map and Patch](api-reference.md#parameters-in-map-and-patch-160). |
| A `string` property from an enum, `Guid` or number (and the reverse) | `cfg.ConvertSimpleTypes()` (1.6.0) converts them; see [Simple conversions](api-reference.md#simple-conversions-160). Text into `TimeSpan`: `"5"` is five days in AutoMapper and throws in DeltaMapper. An enum value with no matching name throws instead of keeping its number, and `[EnumMember]` names are not used. Without the option there is no conversion: `Map` leaves the property unset, and `AssertConfigurationIsValid()` reports it. For a constructor parameter of the same name, as on a positional record, `Map` throws for a non-null value, and `ValidationRules.Strict` reports the pair. Use `MapFrom(s => s.Color.ToString())` or a [type converter](#type-converters). |
| A null source collection member gives an empty list (17.0.0) | It stays null, or with `SkipNullSourceMembers()` (1.6.0) the destination keeps its list. Use `MapFrom(s => s.Tags ?? new List<int>())` for an empty list. |
| A list of the same type is copied (17.0.0) | The destination gets the source's instance, for arrays, dictionaries and other collections too, even when the element type has a map. For a copy of the list (not of its elements), use `MapFrom(s => s.Names == null ? null : s.Names.ToList())`. |

Run `config.AssertConfigurationIsValid(ValidationRules.Strict)` after you migrate. It reports members the default check lets through, such as an `int?` read into an `int` (a null gives 0) and a constructor parameter whose same-named source has no conversion to its type. See [Strict validation](api-reference.md#assertconfigurationisvalidvalidationrules-140).

---

## Rename script

Because DeltaMapper uses the same `Profile` base class name as AutoMapper, the first mechanical changes are the `using` directives and the `MapperConfiguration` construction pattern. The following shell commands handle those two; anything else your maps use needs checking against the tables in this guide.

> **Note:** The `sed -i` syntax differs between macOS (BSD) and Linux (GNU). The commands below show both variants. Use the one matching your platform, or use `dotnet format` / your IDE's find-and-replace for a portable alternative.

Update `using` directives (AutoMapper's namespace is `AutoMapper`; all DeltaMapper consumer types live in `DeltaMapper`):

```bash
# macOS (BSD sed)
find . -name "*.cs" -not -path "*/obj/*" \
  -exec sed -i '' 's/using AutoMapper;/using DeltaMapper;/g' {} +

# Linux (GNU sed)
find . -name "*.cs" -not -path "*/obj/*" \
  -exec sed -i 's/using AutoMapper;/using DeltaMapper;/g' {} +
```

Update the configuration construction pattern:

```bash
# macOS (BSD sed)
find . -name "*.cs" -not -path "*/obj/*" \
  -exec sed -i '' 's/new MapperConfiguration(\(cfg\)/MapperConfiguration.Create(\1/g' {} +

# Linux (GNU sed)
find . -name "*.cs" -not -path "*/obj/*" \
  -exec sed -i 's/new MapperConfiguration(\(cfg\)/MapperConfiguration.Create(\1/g' {} +
```

If you are on AutoMapper 15.x to 17.x, the second command leaves two lines that do not compile. Delete them by hand:

- The `ILoggerFactory` argument after the configuration lambda: `MapperConfiguration.Create(cfg => ..., loggerFactory)` becomes `MapperConfiguration.Create(cfg => ...)`.
- The `cfg.LicenseKey = ...;` line inside the lambda. `grep -rn "LicenseKey" --include="*.cs" .` lists them.

The command matches a lambda whose parameter name starts with `cfg`; a map built with another name needs the same edit by hand.

Review the diff after running these scripts — edge cases (inline `Profile` subclasses, `IMapper` injected as `AutoMapper.IMapper`, etc.) may need manual attention.

---

## Feature status

| AutoMapper feature | DeltaMapper status |
|---|---|
| `AssertConfigurationIsValid()` | `config.AssertConfigurationIsValid()` — runtime validation at startup; `AssertConfigurationIsValid(ValidationRules.Strict)` adds opt-in rules (1.4.0); DM001/DM002 compile-time diagnostics also available via the source generator |
| `MemberList.Destination` / `Source` / `None` | Same, plus `MemberList.Both` |
| `IncludeMembers` | Supported (single level); a member more than one source could fill must be stated with `ForMember` |
| `ProjectTo<T>()` for EF Core | `mapper.ProjectTo<T>(query)`, or `query.ProjectTo<TSrc, T>(config)` via `DeltaMapper.EFCore` — see [EF Core ProjectTo](#ef-core-projectto) |
| Records and constructor mapping | Supported in `Map` and `ProjectTo` |
| Flattening (`Order.Customer.Name` → `CustomerName`) | Supported — automatic by convention |
| Unflattening (`CustomerName` → `Customer.Name`) | Supported — automatic by convention on any map |
| Assembly scanning (`cfg.AddMaps(assembly)`) | `cfg.AddProfilesFromAssembly(assembly)` / `cfg.AddProfilesFromAssemblyContaining<T>()` |
| `ConvertUsing` with a lambda | `cfg.CreateTypeConverter<Src, Dst>(converter)` inline lambda (`Map` runs it; `ProjectTo` projects the member without it) |
| `ITypeConverter<TSource, TDestination>` | `ITypeConverter<TSource, TDestination>` with `CreateTypeConverter<TSource, TDest, TConverter>()` (1.5.0): `Convert` takes only the source, and the converter is built from the service provider; see [Type converters from DI](api-reference.md#type-converters-from-di-150) |
| `ConstructUsing(src => ...)` | `ConstructUsing(src => ...)` — same signature |
| `IMappingAction<Src, Dst>` | Use `BeforeMap` / `AfterMap` hooks |
| `IValueConverter<TSrcMember, TDstMember>` | Not implemented — use a `MapFrom` resolver |
| `IValueResolver<Src, Dst, TMember>` | `IMemberResolver<TSource, TMember>` with `MapFrom<TResolver, TMember>()` (1.5.0): the resolver takes only the source and is built from the service provider; see [Member resolvers](api-reference.md#member-resolvers-150) |
| `Include<TDerivedSrc, TDerivedDst>()` / `IncludeBase<TBaseSrc, TBaseDst>()` (inheritance maps) | Supported (1.5.0); see [Inheritance maps](#inheritance-maps) |
| `IncludeAllDerived()` | Not provided. Call `Include` on the base map for each derived pair, or `IncludeBase` on each derived map |
| Map by the runtime type of a source that has no map of its own | `Map<TDestination>(object)` and `Map(object, Type, Type)` use the map of the nearest mapped base class (1.5.0); see [Inheritance maps](#inheritance-maps) |
| `ProjectTo` parameters | `ProjectionParameter.Of<T>(name)` in `MapFrom`, values passed as a dictionary (1.4.0); no anonymous-object form |
| `ProjectTo` explicit expansion | Not implemented |
| `ForAllMembers`, `ForPath`, `ForCtorParam` | Not provided; `SkipNullSourceMembers()` covers the null test (1.6.0); see [What you meet first](#what-you-meet-first) |
| `ForAllMaps` / `ForAllPropertyMaps` | Not provided |
| `context.Items` | `MapWithParameters` and `Patch` take a dictionary, read with `ProjectionParameter.Of<T>(name)` (1.6.0); see [What you meet first](#what-you-meet-first) |
| Open generics mapping | Not supported |

Other DeltaMapper features:

| Feature | Where |
|---|---|
| `Patch()` — map and return a structured `MappingDiff<T>` of what changed | core |
| `[GenerateMap]` compile-time generated maps | `DeltaMapper.SourceGen` |
| `GetTypeMaps()` — read-only list of maps and member bindings | core |
| EF Core lazy-loading proxy awareness | `AddEFCoreSupport()` via `DeltaMapper.EFCore` |
| OpenTelemetry spans | `AddMapperTracing()` via `DeltaMapper.OpenTelemetry` |
