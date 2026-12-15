# Source Generator

## Overview

`DeltaMapper.SourceGen` is a Roslyn `IIncrementalGenerator` that emits direct property assignment code at build time. No reflection at runtime.

## Install

```bash
dotnet add package DeltaMapper.SourceGen
```

## Usage

Add `[GenerateMap]` to a `partial` class:

```csharp
[GenerateMap(typeof(User), typeof(UserDto))]
public partial class UserProfile { }
```

The generator emits:
- A private `Map_User_To_UserDto(src, dst)` method with direct assignments
- A private `Create_User_To_UserDto(src)` factory that creates the destination and fills its `init`-only members in an object initializer
- A public `MapUserToUserDto(src)` method you can call directly, skipping `IMapper` dispatch; it calls the factory
- A `[ModuleInitializer]` that registers delegates in `GeneratedMapRegistry`

When one source maps to two destinations with the same simple name in one profile (`Order` to `NsA.Dto` and to
`NsB.Dto`), those pairs map through `IMapper` and get no `Map{S}To{D}` method; moving one pair to its own profile class
gives it one.

## Two Performance Tiers

| Call Pattern | Mean (flat) | Use When |
|---|---:|---|
| `UserProfile.MapUserToUserDto(src)` | **10.1 ns** | Hot path, no middleware needed |
| `mapper.Map<User, UserDto>(src)` | **15.6 ns** | DI and one `IMapper` API |

5-property object, .NET 10, Intel Xeon 6975P-C on a GitHub-hosted runner; hand-written code took 9.2 ns in the same run. See [BENCHMARKS.md](../BENCHMARKS.md).

The IMapper path automatically detects and uses source-gen delegates when available, unless an explicit runtime profile is registered for the same type pair (compiled maps take precedence).

## `init`-only members

The generated factory fills `init`-only destination members when the destination is a value type or a non-abstract class with a constructor the profile class can call without arguments. `MapUserToUserDto(src)` and every `IMapper.Map` overload that builds the destination, with or without middleware, reach the factory for a pair that only generated code serves.

A null source class member gives null for every member, also one that a constructor or an initializer sets and one that an existing destination holds, as `Map` does, unless [`[SkipNullSourceMembers]`](#skipping-null-source-members) covers the pair. A `[NullSubstitute]` member gets its substitute where the generated map converts the member (see [`[NullSubstitute]`](#nullsubstitute)), and a non-nullable struct member that is neither `init`-only nor `required` keeps its value.

Mapping into an existing instance of a destination with `init`-only members and no public property whose setter other than `init` is public, internal or protected internal builds a new one and returns it, as it does for a runtime map: use the returned object. With `FillExistingDestinationsInPlace()`, a runtime map also fills in place a destination that has `init`-only members and such a settable property, as the generated map does. Any other destination is filled in place and the same instance is returned, its `init`-only members left as they were. The mapper reads the declared accessibility of the setter, wherever the profile is declared.

## Flattening

A generated map fills a destination member from a chain of source members, as `Map` does: `InnerTotal` is read from `Inner.Total`, with no configuration. A null link gives null for a reference or nullable member, and a non-nullable value member is not set.

The chain may pass through `internal` properties, which generated code reads; the runtime mapper reads public ones only. Enable [DM006](#off-by-default-140) to find such members. DM001 does not report a member fed by a chain.

One difference remains: for an `init`-only non-nullable value-type member that has a property initializer, a null link gives `default` in a generated map, because an object initializer cannot leave a member out, where `Map` keeps the initializer's value.

## Enum members

A generated map converts a member between two different enum types by name, as `Map` does, with or without `[NullSubstitute]`. A `[Flags]` value converts by the names of its parts. A source value whose name the destination lacks throws `DeltaMapperException`, as `Map` does. The `[NullSubstitute]` rules are those of [Conversions](api-reference.md#conversions) in the API reference. DM001 does not report an enum member that converts.

## Collection members

A generated map builds a new collection for a `List<T>`, `IList<T>`, `ICollection<T>`, `IEnumerable<T>` or `IReadOnlyList<T>` member, also when the source member has the same type. The destination holds the source's elements in its own collection.

A same-type `IReadOnlyCollection<T>` member is the exception: both paths assign the source's instance.

`Map` with a runtime profile assigns the source's collection instance to a destination member whose type it is assignable to, so both objects hold the same collection.

Do not depend on either behaviour when the destination's collection must be independent of the source's: copy it yourself.

A generated map does not build a set. It assigns a `HashSet<T>`, `ISet<T>` or `IReadOnlySet<T>` member from a source member of the same type, so both objects hold the same set. From any other type, such as a `List<T>`, or a `HashSet<T>` into an `ISet<T>`, it skips the member and DM001 reports it, while `Map` with a runtime profile [fills it](api-reference.md#sets-160).

## Attributes

Attributes let you customize a source-generated map without writing a runtime Profile or calling `ForMember`. Apply them to the same `partial` class as `[GenerateMap]`.

### `[IgnoreMember]`

Exclude a destination member from the generated map entirely.

```csharp
[GenerateMap(typeof(User), typeof(UserDto))]
[IgnoreMember(typeof(User), typeof(UserDto), nameof(UserDto.InternalId))]
public partial class UserMappingProfile { }
```

Signature:

```csharp
[AttributeUsage(AttributeTargets.Class, AllowMultiple = true)]
public sealed class IgnoreMemberAttribute : Attribute
{
    public IgnoreMemberAttribute(Type sourceType, Type destinationType, string memberName) { }
}
```

### `[MapMember]`

Map a source member to a differently named destination member.

```csharp
[GenerateMap(typeof(User), typeof(UserDto))]
[MapMember(typeof(User), typeof(UserDto), nameof(UserDto.FullName), nameof(User.Name))]
public partial class UserMappingProfile { }
```

Signature:

```csharp
[AttributeUsage(AttributeTargets.Class, AllowMultiple = true)]
public sealed class MapMemberAttribute : Attribute
{
    public MapMemberAttribute(
        Type sourceType,
        Type destinationType,
        string destinationMember,
        string sourceMember) { }
}
```

### `[NullSubstitute]`

Use a substitute value when the source member is null.

```csharp
[GenerateMap(typeof(User), typeof(UserDto))]
[NullSubstitute(typeof(User), typeof(UserDto), nameof(UserDto.DisplayName), "Anonymous")]
public partial class UserMappingProfile { }
```

Signature:

```csharp
[AttributeUsage(AttributeTargets.Class, AllowMultiple = true)]
public sealed class NullSubstituteAttribute : Attribute
{
    public NullSubstituteAttribute(
        Type sourceType,
        Type destinationType,
        string memberName,
        object? value) { }
}
```

A null `value` applies no substitute.

### Multi-pair profiles

Because each attribute takes explicit `(Type sourceType, Type destinationType, ...)` parameters, a single `partial` class can carry customizations for multiple `[GenerateMap]` pairs without ambiguity:

```csharp
[GenerateMap(typeof(User), typeof(UserDto))]
[GenerateMap(typeof(Order), typeof(OrderDto))]
[IgnoreMember(typeof(User), typeof(UserDto), nameof(UserDto.InternalId))]
[MapMember(typeof(User), typeof(UserDto), nameof(UserDto.FullName), nameof(User.Name))]
[NullSubstitute(typeof(Order), typeof(OrderDto), nameof(OrderDto.Notes), "N/A")]
public partial class AppMappingProfile { }
```

## Skipping null source members

`[SkipNullSourceMembers]` leaves a destination member as it is when its source member is null, for one pair. It is the generated form of `SkipNullSourceMembers()` in a runtime map; the rules are in the [API reference](api-reference.md#skipping-null-source-members-160). `AllowNull` names the members that still take a null.

```csharp
[GenerateMap(typeof(UserEdit), typeof(User))]
[SkipNullSourceMembers(typeof(UserEdit), typeof(User), AllowNull = new[] { nameof(User.Nickname) })]
public partial class AppMappingProfile { }
```

- The global `cfg.SkipNullSourceMembers()` does not reach generated maps; each pair needs the attribute.
- Onto an existing object the generated map fills it in place and leaves `init`-only members, also when their source is set; a runtime map fills a settable destination in place too, and builds a new object when the destination has `init`-only members or is built through a constructor ([details](api-reference.md#fillexistingdestinationsinplace-140)).
- `init`-only members keep their initializer value for a null source; the generated map may construct a second instance to read it.
- A `required` member takes the null in a new object, or its type's default when it cannot hold null; a runtime map keeps the initializer of a `required` member that has one.
- `[MapMember]` with `[NullSubstitute]` writes the substitute; a runtime `MapFrom` ignores `NullSubstitute`, so a null is skipped.
- DM010 reports the attribute on a destination that only an object initializer fills, since mapping onto an existing one builds a new one and keeps none of its values.

## Analyzer Diagnostics

| Code | Severity | Description |
|---|---|---|
| DM001 | Warning | Unmapped destination property: no matching readable source property, or a setter generated code cannot call (for example `private set` or `private init`). A nested or collection member counts as matched only when its pair is registered in the same profile class |
| DM002 | Error | Type argument could not be resolved |
| DM003 | Warning | Attribute references a property, or an `AllowNull` name, that does not exist on the declared type |
| DM004 | Warning | `[MapMember]` source and destination property types are incompatible |
| DM005 | Error | The destination has no constructor the profile class can call without arguments (one with no parameters or only optional or `params` ones) or has several that compete for that call (a positional record, a private or protected parameterless constructor, two constructors with only optional parameters, or an abstract class), or has a `required` member the generated code leaves unset (a field, or a property that is ignored, has no source member, or has a source member whose type does not convert) and no `[SetsRequiredMembers]` on that constructor; the pair is not generated. Map it with `CreateMap`, which builds it through a constructor |
| DM010 | Error | `[SkipNullSourceMembers]` on a destination that only an object initializer fills (1.6.0); give it a settable property, or remove the attribute |

### Off by default (1.4.0)

DM006 to DM009 are Warnings that are off until you turn them on in `.editorconfig`:

```ini
[*.cs]
dotnet_diagnostic.DM006.severity = warning
```

| Code | Reports |
|---|---|
| DM006 | A non-public property the generated map reads or writes, including one on a [flattened](#flattening) chain; the runtime mapper ignores it, so the same pair maps fewer members without the generator |
| DM007 | `[MapMember]` onto an `init`-only property: the generated map sets it on a new destination and leaves it unchanged on an existing one |
| DM008 | More than one `[MapMember]` for one destination property (only the first applies), or a source name that matches several properties differing only by case where the one read is not the exact-case match |
| DM009 | DM001's check for a property the destination inherits from a base type; DM001 keeps reporting the type's own properties |

Each is reported only for a member the generated map really sets.

## AOT and trimming

An app that maps only with `[GenerateMap]` pairs publishes with NativeAOT and trimming without IL warnings. Register it with `AddDeltaMapper(builder => builder.UseGeneratedMaps())` or `MapperConfiguration.Create(builder => builder.UseGeneratedMaps())`: `UseGeneratedMaps` lets a configuration with no profile build, and without it a configuration with no `CreateMap` still throws at `Build`. `tests/DeltaMapper.AotSmoke` is such an app, published with `PublishAot` and warnings as errors in CI, and it runs every `Map` overload over flat, nested, collection, record and enum pairs.

These members carry `[RequiresUnreferencedCode]`, `[RequiresDynamicCode]` or both, so an app that publishes with NativeAOT or trimming gets a build warning at the call:

- `Profile.CreateMap`, which plans a map by reflection and compiles it from an expression tree
- `AddProfilesFromAssembly` and `AddProfilesFromAssemblyContaining<T>`, which scan an assembly for profiles
- `IMapper.Patch` and `Mapper.Patch`, which read the destination's properties to build the diff

`Map` and `ProjectTo` carry no annotation. `ProjectTo` projects a `CreateMap` plan, so it needs a runtime profile.

Generated maps stay exact-pair. `Include`, `IncludeBase` and the nearest-base fallback of `Map<TDestination>(object)` run on compiled maps only: a pair takes part when it has a `CreateMap`, and a generated pair does not inherit a base map's configuration.

When the configuration has no runtime map, `Map<TDestination>(object)` with a collection source maps each element with the generated map of the collection's own element type, whatever the element's runtime type: a `Car` in a `List<Vehicle>` maps with the `Vehicle` map. That element type, be it a class, an interface or `object`, needs a generated map of its own to the destination element type; without one the call throws `DeltaMapperException`. The array or list is built from the destination types the generated code registered.

## How It Works

1. The generator scans for `[GenerateMap(typeof(Src), typeof(Dst))]` attributes
2. For each pair, it matches readable source properties to writable destination properties (case-insensitive); it reads and writes the members the profile class can access, inherited ones included, and does not assign inaccessible setters; it also matches a destination member to a chain of source members (flattening); it sets the `init`-only members of a value-type or non-abstract destination in the factory's object initializer
3. It applies `[IgnoreMember]`, `[MapMember]`, and `[NullSubstitute]` overrides from sibling attributes on the same class
4. It emits assignment code handling simple types, nested objects, and collections
5. A `[ModuleInitializer]` static method registers all delegates in `GeneratedMapRegistry` before `Main()` runs
6. `Mapper.Map<>()` calls the generated factory directly when no middleware is registered and no runtime `CreateMap` exists for the same pair (a runtime map takes precedence, for example one with `BeforeMap` or `AfterMap`)
