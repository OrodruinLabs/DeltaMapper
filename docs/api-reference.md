# API Reference

## `MapperConfiguration`

```csharp
MapperConfiguration config = MapperConfiguration.Create(cfg =>
{
    cfg.AddProfile<UserProfile>();          // add by generic type
    cfg.AddProfile(new OrderProfile());     // add existing instance
    cfg.AddProfilesFromAssembly(assembly);  // scan assembly for profiles
    cfg.AddProfilesFromAssemblyContaining<UserProfile>(); // scan assembly of T
    cfg.CreateTypeConverter<string, DateTime>(s => DateTime.Parse(s)); // global converter
    cfg.Use<MyLoggingMiddleware>();         // add pipeline middleware
    cfg.FillExistingDestinationsInPlace();  // opt in (1.4.0): see below
    cfg.UseGeneratedMaps();                 // 1.5.0: build with no profile, maps from [GenerateMap] pairs
    cfg.SkipNullSourceMembers();            // 1.6.0: a null source value leaves the destination member as it is
});

IMapper mapper = config.CreateMapper();

// Runtime validation — throws DeltaMapperException if any destination member is unmapped
config.AssertConfigurationIsValid();
```

`Create()` resolves every map once into a member plan and compiles the `Map` delegates from it; the registry is a `FrozenDictionary`, so lookups after construction take no locks. Projections for `ProjectTo` are built from the same plans on first use and cached.

### `AssertConfigurationIsValid()`

```csharp
void AssertConfigurationIsValid()
```

Checks every registered map according to its `MemberList` mode (see [`MemberList`](#memberlist-enum)) and throws one `DeltaMapperException` listing every error:

- **Destination side** (`Destination`, the default, and `Both`): each settable property and each constructor parameter must be mapped by convention, covered by `ForMember`, or ignored. Errors read `Unmapped property '...'` or `Unmapped constructor parameter '...'`.
- **Source side** (`Source` and `Both`): each public readable source property must be read by some member. An included member counts by its own properties (`Body.First`, `Body.Last`), and a `MapFrom` consumes exactly the paths it reads (`s => s.Body.PersonId` consumes `Body.PersonId`; `s => s.Body` consumes all of `Body`). Errors read `Unconsumed source property '...'`.

Maps that use [`IncludeMembers`](#includemembers) get two more checks when the configuration is built, not here: an ambiguous member and a member configured by more than one `ForMember` call stop `MapperConfiguration.Create` from returning.

Validation reads the same member plans as `Map` and `ProjectTo`. It does not build projections, so a map used only with `Map` never fails validation because of a projection rule (see [Projections](#projections-projectto-getprojection)).

Call it once at startup, or in a test. Compile-time equivalents DM001, DM002 and DM005 are available for `[GenerateMap]` pairs via the `DeltaMapper.SourceGen` source generator.

### `AssertConfigurationIsValid(ValidationRules)` (1.4.0)

```csharp
void AssertConfigurationIsValid(ValidationRules rules)
```

Runs the checks above plus the rules you pass, and throws one `DeltaMapperException` listing every error. The rules only report: what `Map` and `ProjectTo` return does not change, and `AssertConfigurationIsValid()` with no argument checks what it always did. `ValidationRules` is a `[Flags]` enum, so combine rules with `|`:

```csharp
config.AssertConfigurationIsValid(ValidationRules.DuplicateMaps | ValidationRules.MissingNestedMaps);
config.AssertConfigurationIsValid(ValidationRules.Strict);
```

| Rule | Reports |
|---|---|
| `NullableToNonNullable` | A `Nullable<T>` source member read by name into a non-nullable value member |
| `IncompatibleMemberTypes` | A by-name source of a property, or of a constructor parameter with no default, that has no conversion to its type. Also a source property that matches a part of an unflattened object (`AddressZip` for `Address.Zip`) and does not fill it |
| `IgnoredConstructorParameter` | A constructor parameter with no declared default that is ignored, so it receives `default` |
| `DuplicateMaps` | A source and destination pair registered more than once; only the last counts. An explicit reverse map beside `ReverseMap()` is not reported. A profile type that several `AddDeltaMapper` calls add is not reported; two different profiles with one pair are, also across calls |
| `EnumMembersMissing` | A source enum member with no destination member of its name, so `Map` throws for that value |
| `MissingNestedMaps` | A nested member, collection element or dictionary entry that maps through a pair with no map |
| `DuplicateMemberConfiguration` | A map with more than one `ForMember` call for a member; only the first is used |
| `ProjectionDiffersFromMap` | A member that `ProjectTo` casts, nests or refuses and `Map` converts another way or not at all. A `[Flags]` enum pair that `Map` converts by name and `ProjectTo` by number, when a source name is missing from the destination or has another number there (1.6.0) |
| `NonPublicAccessors` | A name match that reads a getter or writes a setter that is not public |
| `NullSubstituteType` | A `NullSubstitute` value of a type the member cannot hold, so `Map` throws for a null |
| `StructDestinationCallbacks` | `BeforeMap` or `AfterMap` on a struct destination, which the callback receives as a copy |
| `CaseCollidingMembers` | Member names that differ only by case, so a name match has more than one candidate |
| `DerivedMapNotIncluded` (1.5.0) | A map whose source and destination both derive from those of another registered map, with no `Include` or `IncludeBase` linking it to a base; see [Inheritance](#inheritance-include-and-includebase) |

`ValidationRules.Default` (0) adds nothing. `ValidationRules.Strict` is the twelve rules of 1.4.0, listed first in the table; `DerivedMapNotIncluded` is outside it, so pass it yourself: `ValidationRules.Strict | ValidationRules.DerivedMapNotIncluded`. `Strict` is an enum member, so the compiler copies its value into your assembly, and its set is fixed at those twelve rules for all of 1.x: a rule added later does not join `Strict`, so `Strict` checks the same rules after an upgrade. A rule can find more in a later version; the [CHANGELOG](../CHANGELOG.md) says when one does. A later rule has its own name.

## `Profile`

Subclass `Profile` and configure maps in the constructor.

```csharp
public class OrderProfile : Profile
{
    public OrderProfile()
    {
        CreateMap<Order, OrderDto>()
            .ForMember(d => d.Total,    o => o.MapFrom(s => s.Lines.Sum(l => l.Amount)))
            .ForMember(d => d.Secret,   o => o.Ignore())
            .ForMember(d => d.Customer, o => o.NullSubstitute("Anonymous"))
            .BeforeMap((src, dst) => dst.MappedAt = DateTimeOffset.UtcNow)
            .AfterMap((src, dst)  => dst.Validate())
            .ReverseMap();
    }
}
```

| Fluent method | Effect |
|---|---|
| `ForMember(dst => dst.Prop, o => o.MapFrom(src => ...))` | Custom value resolver |
| `ForMember(dst => dst.Prop, o => o.Ignore())` | Skip this destination member |
| `ForMember(dst => dst.Prop, o => o.NullSubstitute(value))` | Use `value` when source is null |
| `ForMember(dst => dst.Prop, o => o.Condition(src => ...))` | Map the member only when the condition is true (see [Conditional mapping](#conditional-mapping)) |
| `ForMember(dst => dst.Prop, o => o.MapFrom<TResolver, TMember>())` | Computes the member with a resolver taken from the service provider (1.5.0; see [Member resolvers](#member-resolvers-150)) |
| `ForMember(dst => dst.Prop, o => o.AllowNull())` | The member still takes a null source value on a map that skips null source members (1.6.0; see [Skipping null source members](#skipping-null-source-members-160)) |

Configure each destination member in one `ForMember` call (`o => { o.Condition(...); o.MapFrom(...); }`). When a member is configured more than once, the first configuration is used and later ones are ignored; on a map that uses [`IncludeMembers`](#includemembers), it is an error when the configuration is built.

`ForMember` takes a direct member of the destination, or a cast of the parameter to a base class or interface. To fill `Home.City`, use `MapFrom` on `Home`, or unflatten `HomeCity`. To ignore or condition a nested member, put the rule on the map that builds `Home`. A nested member throws `ArgumentException` when the map is configured, and so does a static member, a captured variable, a member reached through a method call or an indexer, and a member of the result of a user-defined conversion. A profile creates its maps in its constructor, so through `AddProfile<T>()` that exception is the `InnerException` of a `TargetInvocationException`.

| Fluent method | Effect |
|---|---|
| `BeforeMap((src, dst) => ...)` | Hook runs before property assignment |
| `AfterMap((src, dst) => ...)` | Hook runs after property assignment |
| `SkipNullSourceMembers(bool skip = true)` | A null source value leaves its destination member as it is; `false` opts this map out of the global setting (1.6.0; see [Skipping null source members](#skipping-null-source-members-160)) |
| `ReverseMap()` | Registers convention-matched reverse map (`TDst -> TSrc`); an explicit `CreateMap<TDst, TSrc>()` wins over it |
| `ConstructUsing(src => ...)` | Builds the destination with your factory (see [ConstructUsing](#constructusing)) |
| `Include<TDerivedSrc, TDerivedDst>()` | Links a derived map to this one (see [Inheritance](#inheritance-include-and-includebase)) |
| `IncludeBase<TBaseSrc, TBaseDst>()` | Links this map to a base map (see [Inheritance](#inheritance-include-and-includebase)) |
| `IncludeMembers(src => src.Body, ...)` | Lets an included member's properties fill destination members by name (see [IncludeMembers](#includemembers)) |

### `MemberList` Enum

```csharp
public enum MemberList { Destination, Source, None, Both }
```

Controls which members `AssertConfigurationIsValid()` checks for a given type map:
- `Destination` (default) — all destination members must be mapped
- `Source` — all source members must be consumed
- `None` — skip validation for this map
- `Both` (1.3.0) — the `Destination` and `Source` checks together

### `CreateMap<TSrc, TDst>(MemberList)`

```csharp
CreateMap<Order, OrderDto>(MemberList.None);       // skip validation
CreateMap<Order, OrderDto>(MemberList.Source);      // validate source consumption
CreateMap<Order, OrderDto>(MemberList.Both);        // validate both sides
```

### Nested Type Resolution in MapFrom

When `MapFrom` returns a type that differs from the destination property type and a registered type map exists, DeltaMapper auto-resolves it:

```csharp
CreateMap<CustomerEntity, CustomerDto>();
CreateMap<OrderEntity, OrderDto>()
    .ForMember(d => d.Customer, o => o.MapFrom(s => s.Customer));
    // CustomerEntity → CustomerDto is resolved automatically
```

If `MapFrom` returns the destination type directly (inline construction), no double-mapping occurs.

## ConstructUsing

Specify a custom factory to construct the destination object. Useful for DDD entities with private constructors and static factory methods:

```csharp
CreateMap<OrderSource, Money>()
    .ConstructUsing(src => Money.Create(src.Total, src.Currency));
```

The factory runs first, then convention matching and `ForMember` overrides apply on top. Read-only properties set by the factory are preserved. A map with `ConstructUsing` cannot be used with `ProjectTo`.

## IncludeMembers

`IncludeMembers` lets the properties of a source member fill destination members by name, as if they were the source's own. A typical use is a command built from a request envelope:

```csharp
public record Authenticated<TBody>(TBody Body, Guid RouteId, Actor Actor);
public class CreatePerson { public string First { get; set; } = ""; public string Last { get; set; } = ""; }
public record CreatePersonCommand(string First, string Last, Guid ActorId);

CreateMap<Authenticated<CreatePerson>, CreatePersonCommand>()
    .IncludeMembers(s => s.Body);
// First and Last come from Body; ActorId is flattened from the envelope's own Actor.Id
```

A destination member is filled from the first of these that matches it:

1. `ForMember` on the destination member
2. The source's own property of the same name
3. Flattening from the source's own members
4. Each included member's property of the same name, in the order passed to `IncludeMembers`
5. Flattening through each included member, in the same order
6. Unflattening, which reads the source's own members only

**A member more than one of these could fill does not build.** If an included member and anything else (the source's own property, flattening or unflattening, or another included member) could fill the same destination member, `MapperConfiguration.Create` throws `DeltaMapperException` with `Ambiguous source for member '...'`, listing the candidates, until a `ForMember` (or `Ignore`) states which one is meant. This holds in every `MemberList` mode, so a body can never silently replace an envelope value, even in a host that never validates. Members inherited from a base interface count as the envelope's own when the source type is an interface.

**A member configured twice does not build either.** On a map that uses `IncludeMembers`, two `ForMember` calls for the same destination member throw `... is configured by 2 ForMember calls`. Put every option in one call: `o => { o.Condition(...); o.MapFrom(...); }`.

All such errors in a configuration are reported together, and only the last registration of a source and destination pair is checked.

Rules:

- Each argument must read a member straight off the source (`s => s.Body`). Deeper paths, method calls, and members typed `string`, a primitive, an enum, a collection or another built-in value type such as `DateTime` or `Guid` throw `ArgumentException`.
- Including the same member twice has no effect.
- Convention matching uses public properties, on the envelope and on included members; a property's getter or setter itself may be non-public. Fields are not read. Expose an envelope's identity as a property so that it wins over a body's property of the same name.
- A null included member does not throw. Reference and nullable members it would fill are set to null, also when mapping onto an existing instance; non-nullable value-type properties keep their current value; constructor parameters it would fill directly get their declared default, else `default(T)`.
- A member read from an included member gets every conversion a same-named own member would (enum by name, numeric widening, nested maps, collections, type converters).
- `ReverseMap()` creates the reverse map without included members.
- `ProjectTo` supports included members (plain member access in SQL).

## Inheritance (`Include` and `IncludeBase`)

Link a derived map to a base map, and the derived map takes the base map's member configuration, and a base map given a derived instance runs the derived map. State the link on either side; both make the same link.

```csharp
CreateMap<Animal, AnimalDto>()
    .ForMember(d => d.Name, o => o.MapFrom(s => s.Title))
    .Include<Dog, DogDto>();                    // or, on the derived map: .IncludeBase<Animal, AnimalDto>()
CreateMap<Dog, DogDto>();                       // keeps what it configures, takes the rest from the base

IMapper mapper = config.CreateMapper();
AnimalDto dto = mapper.Map<Animal, AnimalDto>(dog);  // a DogDto, because dog is a Dog
```

**What the derived map takes from the base**

- Each `ForMember` of the base, unless the derived map has a `ForMember` for that member. The derived one replaces the whole inherited member: the base's `MapFrom`, `Condition` and `NullSubstitute` for that member are all dropped.
- `BeforeMap` and `AfterMap`: the base's hook runs first, then the derived map's own.
- A link chain passes configuration on: a pair takes from its nearest base, which has already taken from its own.
- Not taken: `ConstructUsing`, `MemberList`, `IncludeMembers` and `ReverseMap`.
- `GetTypeMaps()` lists an inherited member as `Explicit`, and its `SourceExpression` is the base map's lambda, typed on the base source.

**What `Map` does with the link**

- A derived map runs only when its pair is linked and the instance is of its source type. An instance of the base source type runs the base map, and an unlinked derived type keeps running the base map.
- Several links are tried nearest first. A grandchild reaches its own map through linked maps, and otherwise runs the nearest linked map above it.
- A destination passed to `Map` is filled by the derived map only when it is the derived destination type; a base destination is filled by the base map.
- A `ReverseMap` on both pairs also links the two reverse maps the other way round, so mapping back dispatches too. A reverse link that would give one source two destinations, or a map two bases, is dropped, and so is one whose derived source is the base source. An explicit `CreateMap` for the reverse pair is linked only by an `Include` or `IncludeBase` you write.
- With middleware, dispatching to a derived map is not another pipeline call.
- `Patch` on a linked pair diffs the members of the destination's runtime type.
- `ProjectTo` dispatches the same way; see [Projections](#projections-projectto-getprojection).

**What `Build` refuses**, all reported together: a pair linked to itself, a derived source that is the base source, pair types that do not derive from the base pair's, a pair that lacks its own `CreateMap` (a `ReverseMap` counts as one), a base that sends one derived source to two destinations, and a derived pair with two bases. The result does not depend on the order of profiles or calls. When a later `CreateMap` replaces an earlier one for the same pair, the links the earlier one declared are dropped.

Generated maps stay exact-pair: a pair needs a `CreateMap` to take part, as [Source Generator](source-generator.md#aot-and-trimming) explains. `ValidationRules.DerivedMapNotIncluded` finds derived maps that no link joins to their base.

### `DerivedMapNotIncluded` (1.5.0)

An opt-in rule for `AssertConfigurationIsValid(ValidationRules)`. It reports a map whose source and destination both derive from those of another registered map, when no `Include` or `IncludeBase` links it to a base: it takes none of that map's configuration, and mapping through the base pair does not use it. Not reported are a map linked to any base, a map whose source the nearest base map already links to another destination, and a pair that shares its source or its destination with the other map.

## Member resolvers (1.5.0)

A resolver computes one destination member with services from the container. Implement `IMemberResolver<TSource, TMember>` and name it in `MapFrom`:

```csharp
public sealed class DisplayNameResolver(INameFormatter formatter) : IMemberResolver<User, string>
{
    public string Resolve(User source) => formatter.Format(source.First, source.Last);
}

CreateMap<User, UserDto>()
    .ForMember(d => d.DisplayName, o => o.MapFrom<DisplayNameResolver, string>());

services.AddDeltaMapper(cfg => cfg.AddProfile<UserProfile>());
```

- The resolver is built with `GetRequiredService` from the provider the mapper holds. `AddDeltaMapper` registers each resolver type as transient with `TryAdd`, so a registration you made first stays.
- Each root `Map` call takes one instance of a resolver type, on its first use, and every map of the call shares it.
- With a resolver or a [type converter from DI](#type-converters-from-di-150) in any map, `AddDeltaMapper` registers `IMapper` as scoped, so it can read scoped services such as a `DbContext`. A configuration with neither keeps the singleton `IMapper`.
- Without the container, create the mapper with `config.CreateMapper(serviceProvider)`. `config.CreateMapper()` throws `DeltaMapperException` when a map uses a resolver or a converter from DI. Create the mapper per scope: a mapper made from the root provider takes its resolvers from the root.
- The container disposes a disposable resolver with the scope that built it. Register a disposable resolver yourself, with the lifetime you want, and avoid giving a root-provider mapper a disposable transient: the root keeps it until it is disposed.
- `ProjectTo` and `GetProjection` throw `DeltaMapperException` naming a map that has a resolver member, and its `TypeMapInfo.IsProjectable` is false. Use a `MapFrom` expression for a member a query must compute.
- `GetTypeMaps()` lists the member as `Explicit`, with a null `SourceExpression` and `ReadsWholeSource` true.
- `MapFrom<TResolver, TMember>()` is a default interface member of `IMemberOptions<TSrc>`: another implementation throws `NotSupportedException`.

### Type converters from DI (1.5.0)

A converter that needs services implements `ITypeConverter<TSource, TDestination>` and is named in `CreateTypeConverter<TSource, TDest, TConverter>()`:

```csharp
public sealed class CurrencyConverter(IRateProvider rates) : ITypeConverter<Money, decimal>
{
    public decimal Convert(Money source) => rates.ToBase(source);
}

services.AddDeltaMapper(cfg => cfg.CreateTypeConverter<Money, decimal, CurrencyConverter>());
```

- It applies as a `Func` converter does: to every member whose source and destination types are exactly that pair and whose value cannot be assigned as is. A null value is not converted; the destination gets `default` and the converter is not built.
- Each root `Map` call takes one instance of the converter type, on its first use, and every member of the call shares it.
- The last `CreateTypeConverter` for a pair wins, whichever overload.
- Registration, scope and disposal follow the [member resolver](#member-resolvers-150) rules: `AddDeltaMapper` registers the converter types the maps use as transient with `TryAdd`, and `config.CreateMapper()` throws `DeltaMapperException` when a map uses one.
- `ProjectTo` projects the member as it does for a `Func` converter (see [Type Converters](#type-converters)), and `IsProjectable` stays true.
- The source generator does not support converters from DI.

## `FillExistingDestinationsInPlace()` (1.4.0)

```csharp
MapperConfigurationBuilder FillExistingDestinationsInPlace();
```

By default `Map` and `Patch` onto an existing destination build a new instance for a class that is built through a constructor (see [Constructor selection](#constructor-selection)), and you use the returned object. With this switch on, such a class takes the passed instance instead:

- The constructor runs only when no instance is passed.
- Each settable member (public or internal, not `init`) and each constructor parameter whose same-named property is settable is written to the instance.
- `init`-only members keep the instance's values. A `ForMember` on one does not run when an instance is passed.
- `BeforeMap` and `AfterMap` receive the passed instance, and `Patch` returns it in `Result`.
- A class with no settable member, such as a positional record or an `init`-only type, still returns a new instance, and so do a class built through a non-public parameterless constructor and a struct.
- A nested constructed child is built new.

```csharp
var config = MapperConfiguration.Create(cfg =>
{
    cfg.FillExistingDestinationsInPlace();
    cfg.AddProfile<UserProfile>();
});

var user = repository.Load(id);           // class with an init Id and a settable Name
config.CreateMapper().Map(dto, user);     // user.Name changed, user.Id kept, same instance returned
```

The switch changes nothing else. Source-generated maps already fill a passed instance this way, so it makes the runtime path match them.

## `IMapper`

```csharp
TDestination Map<TDestination>(object source);
TDestination Map<TSource, TDestination>(TSource source);
TDestination Map<TSource, TDestination>(TSource source, TDestination destination);
List<TDestination> Map<TSource, TDestination>(IEnumerable<TSource> source);
object Map(object source, Type sourceType, Type destinationType);
object Map(object source, object destination);
TDestination Map<TDestination>(object source, TDestination destination);
MappingDiff<TDestination> Patch<TSource, TDestination>(TSource source, TDestination destination);

// 1.3.0: query projections (see Projections below)
IQueryable<TDestination> ProjectTo<TSource, TDestination>(IQueryable<TSource> source);
IQueryable<TDestination> ProjectTo<TDestination>(IQueryable source);
IQueryable ProjectTo(IQueryable source, Type destinationType);

// 1.3.0: the projection expression ProjectTo applies
Expression<Func<TSource, TDestination>> GetProjection<TSource, TDestination>();
LambdaExpression GetProjection(Type sourceType, Type destinationType);

// 1.6.0: Map and Patch with per-call values (see Parameters in Map and Patch)
TDestination MapWithParameters<TSource, TDestination>(TSource source, IReadOnlyDictionary<string, object?> parameters);
TDestination MapWithParameters<TDestination>(object source, IReadOnlyDictionary<string, object?> parameters);
TDestination MapWithParameters<TSource, TDestination>(TSource source, TDestination destination, IReadOnlyDictionary<string, object?> parameters);
MappingDiff<TDestination> Patch<TSource, TDestination>(TSource source, TDestination destination, IReadOnlyDictionary<string, object?> parameters);

// 1.4.0: the same five calls with projection parameters (see Projection parameters)
IQueryable<TDestination> ProjectTo<TSource, TDestination>(IQueryable<TSource> source, IReadOnlyDictionary<string, object?> parameters);
IQueryable<TDestination> ProjectTo<TDestination>(IQueryable source, IReadOnlyDictionary<string, object?> parameters);
IQueryable ProjectTo(IQueryable source, Type destinationType, IReadOnlyDictionary<string, object?> parameters);
Expression<Func<TSource, TDestination>> GetProjection<TSource, TDestination>(IReadOnlyDictionary<string, object?> parameters);
LambdaExpression GetProjection(Type sourceType, Type destinationType, IReadOnlyDictionary<string, object?> parameters);
```

The `ProjectTo` and `GetProjection` members are default interface members, so an `IMapper` implementation written against 1.2.0 still compiles; calling them on it throws `NotSupportedException`. The four 1.6.0 members are default interface members too: a class of your own that implements or wraps `IMapper` must forward them, or they throw `NotSupportedException`. `GetProjection` on the mapper returns the same cached expression as `MapperConfiguration.GetProjection`, so code that holds only an `IMapper` (a service from dependency injection, for example) can reach it.

`Map<TDestination>(object source)` resolves the map by the source's runtime type, so a source held as an interface maps by its concrete type. A class with no map of its own to the destination maps with the map of its nearest mapped base class, which also applies to `Map(object, Type, Type)`, the overloads that map onto an existing destination and the elements of a root collection. Only the source side falls back: the destination type must be one a map builds. The fallback uses compiled maps; generated maps do not take part. `Map<TSource, TDestination>` resolves by the declared `TSource`; for an interface `TSource` it uses a `CreateMap` for that interface pair.

The non-generic and semi-generic map-into-existing overloads both infer types at runtime from the concrete types of the provided instances:

- `Map(object source, object destination)` — both source and destination types resolved at runtime; useful in generic or dynamic dispatch scenarios.
- `Map<TDestination>(object source, TDestination destination)` — destination type known at compile time, source type inferred at runtime.

The single-generic overload also supports collections. When `TDestination` is `IEnumerable<X>`, `ICollection<X>`, `IList<X>`, `IReadOnlyCollection<X>`, `IReadOnlyList<X>`, `List<X>`, or `X[]` and the source implements `IEnumerable<Y>` with a registered `Y → X` map, elements are mapped automatically:

```csharp
var dtos = mapper.Map<IEnumerable<StudentDto>>(students);  // works!
var list = mapper.Map<List<StudentDto>>(students);          // works!
var array = mapper.Map<StudentDto[]>(students);             // works!
```

### Diff paths

How `Patch` names each change is in [Change tracking](change-tracking.md#diff-paths).

## Projections (`ProjectTo`, `GetProjection`)

A projection turns a map into an `Expression<Func<TSrc, TDst>>` that a LINQ provider such as EF Core translates to SQL, so only the columns the destination needs are read. It is built from the same member plan as `Map`.

```csharp
// MapperConfiguration (core): the expression, built once per pair and cached
Expression<Func<TSource, TDestination>> GetProjection<TSource, TDestination>();
LambdaExpression GetProjection(Type sourceType, Type destinationType);

// IMapper (core): ProjectTo, and the same two GetProjection forms
IQueryable<TDestination> ProjectTo<TSource, TDestination>(IQueryable<TSource> source);

// DeltaMapper.EFCore extension methods (unchanged since 1.0)
public static IQueryable<TDst> ProjectTo<TSrc, TDst>(this IQueryable<TSrc> source, MapperConfiguration config);
public static IQueryable<TDst> ProjectTo<TDst>(this IQueryable source, MapperConfiguration config);
```

```csharp
var dtos = await mapper.ProjectTo<Order, OrderDto>(dbContext.Orders.Where(o => o.IsActive)).ToListAsync();
```

Supported: convention matching, `ForMember`/`MapFrom`, `Ignore`, `NullSubstitute`, flattening, unflattening, `IncludeMembers`, nested objects (null-checked, struct sources included), collections, arrays and [sets](#sets-160), `Nullable<T>` into `T`, numeric widening, numeric, enum, `bool` and `char` casts for pairs `Map` does not convert, casts for pairs with no registered map (user-defined `explicit` and `implicit` operators, downcasts, interface to class), enum to a different enum by name, positional records, init-only types and constructor-only classes.

Refused when the projection is built (throws `DeltaMapperException` naming the map, the member and the reason): `BeforeMap`, `AfterMap`, `ConstructUsing`, `Condition`, a member mapped by a [resolver](#member-resolvers-150), a collection element type with no registered map, a nested type with no registered map and no cast to the destination type, a member covered by `CreateTypeConverter` whose pair has no other conversion a query can run, a pair with no registered map and no cast (numeric, enum, operator or reference conversion), and a dictionary needing conversion. A failed build is not cached.

### Projecting linked maps (1.5.0)

A map with [`Include` or `IncludeBase`](#inheritance-include-and-includebase) links projects every linked derived map too. The projection tests the most derived source type first and ends in the base map, so the query returns each row as the derived destination that fits it. The links apply to nested members and collection elements as well. A pair with no link projects as before.

- A linked derived map that a projection refuses (a `Condition`, say) makes the base projection throw, and the message names that map.
- A derived source type that no link names is projected by the nearest linked map above it.
- A self-reference a base map leaves out of its projection is left out of every derived arm.

See [EF Core Integration](efcore-integration.md#polymorphic-projections-150) for what composes after such a projection.

### Projection parameters (1.4.0)

A map can read a value that is fixed per query, such as the current time or a tenant id, and take it from the caller of `ProjectTo`. Since 1.6.0 `MapWithParameters` and `Patch` supply the same values (see [Parameters in Map and Patch](#parameters-in-map-and-patch-160)). Declare it in a `MapFrom` expression with `ProjectionParameter.Of<T>(name)`, and supply the values in a dictionary:

```csharp
CreateMap<Order, OrderDto>()
    .ForMember(d => d.IsOverdue, o => o.MapFrom(s => s.DueAt < ProjectionParameter.Of<DateTime>("now")));

var values = new Dictionary<string, object?> { ["now"] = DateTime.UtcNow };
var dtos = await mapper.ProjectTo<Order, OrderDto>(dbContext.Orders, values).ToListAsync();
```

```csharp
public static class ProjectionParameter
{
    public static T Of<T>(string name);
}
```

- The value reaches the query as a member read on a holder object, so a provider such as EF Core sends it as a SQL parameter, not as a literal.
- The name must be a constant string. A name that is not, or one name used with two types, makes `GetProjection` and `GetTypeMaps` throw `DeltaMapperException`.
- A parameter declared by a nested or element map is needed by the outer map's projection.
- A missing parameter, or a value of another type, throws `DeltaMapperException` naming the parameter. A null is valid for a reference or nullable type. A value no map declares is ignored.
- `Map` carries no values, so a map that reads a parameter throws `NotSupportedException` naming it; call `MapWithParameters`, or `Patch` with the values.
- Each call gets its own expression, so concurrent calls share no values. A map with no parameter returns the cached expression, whatever dictionary is passed.
- `GetTypeMaps()` lists what each map needs in `TypeMapInfo.ProjectionParameters`. The `DeltaMapper.EFCore` extensions take the dictionary too; see [EF Core Integration](efcore-integration.md#api).

### Parameters in Map and Patch (1.6.0)

`MapWithParameters` and `Patch` take a dictionary of values that `MapFrom` and `Condition` lambdas read with `ProjectionParameter.Of<T>("name")`, in nested, list and inherited maps too. The same `MapFrom` works in `ProjectTo`. `Condition` is not supported in `ProjectTo`, so a parameter read there works only in `MapWithParameters` and `Patch`.

```csharp
CreateMap<Order, OrderDto>()
    .ForMember(d => d.Gross, o => o.MapFrom(s => s.Amount * ProjectionParameter.Of<decimal>("rate")))
    .ForMember(d => d.Note, o => { o.MapFrom(s => "vip"); o.Condition(s => ProjectionParameter.Of<string>("tenant") == "acme"); });

var values = new Dictionary<string, object?> { ["rate"] = 1.5m, ["tenant"] = "acme" };
var dto = mapper.MapWithParameters<Order, OrderDto>(order, values);
var diff = mapper.Patch(order, existingDto, values);
```

- For a list, use `MapWithParameters<List<TDestination>>(list, parameters)`. `MapWithParameters<List<TSource>, List<TDestination>>` throws, as `Map` does.
- Give `Of<T>` the destination member's own type, or cast in the lambda: `(long)ProjectionParameter.Of<int>("x")`.
- The name must be a constant, written in the lambda itself; a helper method, `AfterMap` or a type converter cannot read a parameter.
- A missing or mistyped value throws `DeltaMapperException` naming the parameter and never its value. It is checked when its member is mapped, so an existing destination can already hold earlier members. A map that reads a parameter in a call without any throws `NotSupportedException`.
- Values no map reads are ignored. A source-generated map reads none, and neither do the children it maps itself; declare the pair, and every generated pair that contains it, with `CreateMap` to use one.
- A lazy sequence returned by `MapFrom` reads its values when it is enumerated; end it with `ToList()` to fix them at the call.

`ProjectTo` and `Map` differ on purpose in null intermediates, undefined stored enum values, recursive navigations (which a projection leaves null), numeric, enum, `bool` and `char` casts, operator and downcast casts, and members covered by a type converter (which a projection projects without the converter). See [EF Core Integration](efcore-integration.md) for those, for which operators compose after a projection, and for how to check that every map projects.

## `GetTypeMaps()`

```csharp
IReadOnlyList<TypeMapInfo> GetTypeMaps()
```

A read-only list of every registered map (one per source and destination pair, reverse maps included) and how each destination member is bound. It is built once, on first call; later calls return the same list. Use it to audit configuration, for example to list every ignored member or every member fed from an included member, without walking expression trees.

```csharp
public sealed class TypeMapInfo
{
    public Type SourceType { get; }
    public Type DestinationType { get; }
    public MemberList MemberValidation { get; }
    public bool UsesConstructor { get; }            // built through a constructor with parameters
    public bool IsProjectable { get; }              // false with BeforeMap, AfterMap, ConstructUsing, a Condition or a resolver;
                                                    // true does not guarantee the projection builds
    public bool RunsCustomCode { get; }             // BeforeMap, AfterMap or ConstructUsing is set
    public IReadOnlyList<string> IncludedMembers { get; }
    public IReadOnlyDictionary<string, Type> ProjectionParameters { get; } // name to type, nested and element maps included; empty when the map cannot be projected
    public IReadOnlyList<MemberMapInfo> Members { get; } // constructor parameters, then properties
}

public sealed class MemberMapInfo
{
    public string DestinationMember { get; }
    public Type DestinationType { get; }
    public bool IsConstructorParameter { get; }
    public MemberMapKind Kind { get; }
    public string? SourcePath { get; }              // "Id", "Customer.Name", "Body.First"
    public IReadOnlyList<string> SourcePaths { get; } // the paths the member and its Condition read; empty when Ignored or nothing matched
    public bool ReadsWholeSource { get; }           // the MapFrom lambda or Condition uses the source object itself
    public LambdaExpression? SourceExpression { get; } // the MapFrom lambda, for Explicit
    public Type? SourceValueType { get; }        // type of the value read; null when Ignored or Unmapped
    public bool HasCondition { get; }
    public bool HasDefaultValue { get; }            // a constructor parameter with a default value, a params array, or a params collection no source feeds
}

public enum MemberMapKind
{
    Explicit,        // ForMember with MapFrom
    NullSubstitute,  // ForMember with NullSubstitute
    Ignored,         // ForMember with Ignore
    SourceMember,    // the source's own property of the same name
    IncludedMember,  // a property of an included member, by name or by flattening through it
    Flattened,       // a path through the source's own members (Customer.Name for CustomerName)
    Unflattened,     // several source properties into a new nested object
    Unmapped         // nothing feeds it
}
```

`SourcePath` is null for `Explicit`, `Ignored`, `Unmapped` and `Unflattened`.

`SourcePaths` lists the source paths the member reads, so it also covers the kinds `SourcePath` leaves null:

| Kind | `SourcePaths` |
|---|---|
| `Explicit` | each path the `MapFrom` lambda reads by member access: `s => s.Code + s.Customer.Name` gives `Code`, `Customer.Name` |
| `Unflattened` | the flat source properties that fill the nested object |
| `SourceMember`, `Flattened`, `IncludedMember`, `NullSubstitute` | the one bound path, the same as `SourcePath` |
| `Ignored`, `Unmapped` with no matching source member | empty |
| `Unmapped` with a matching source member of a type `Map` does not convert | the matched source member: `Map` leaves the member unassigned, and `ProjectTo` casts a pair only a cast converts |

A member's `Condition` is listed too, except for `Unflattened` members, whose `Condition` `Map` does not apply: `ForMember(d => d.Id, o => o.Condition(s => s.Secret != null))` gives `Id` and `Secret`.

Each listed path is the longest chain of member accesses in the lambda, so it can sit above or below the member actually read. `MapFrom(s => Helper(s.Body))` lists `Body` although the helper may read `Body.Secret`, and `MapFrom(s => s.Secret.Length)` lists `Secret.Length` although it reads `Secret`. To ask whether a member reads `X`, match a listed path that equals `X`, starts with `X.`, or is a prefix of `X` followed by a dot (`MemberList.Source` validation applies the same rule).

`ReadsWholeSource` is true when a `MapFrom` lambda or a `Condition` uses the source object itself rather than members reached through it, as in `s => Describe(s)` or `s => s.GetTitle()`. Such code can read any member, so `SourcePaths` holds only the paths read by member access.

`TypeMapInfo.RunsCustomCode` is true when `BeforeMap`, `AfterMap` or `ConstructUsing` is set. That code can write any member from any source member without showing in `SourcePaths`, so a member of such a map may be filled from a source member its entry does not list, whatever its `Kind`.

`HasDefaultValue` is true for a constructor parameter declared with a default (`int x = 5`, or `Guid tag = default`, whose default value is null) or as a `params` array or a `params` collection no source feeds, and false for any other parameter and for properties.

## Source Generator Attributes (DeltaMapper.SourceGen)

Attributes applied to `[GenerateMap]` partial classes that customize compile-time maps without requiring a runtime Profile.

### `[IgnoreMember]`

```csharp
[AttributeUsage(AttributeTargets.Class, AllowMultiple = true)]
public sealed class IgnoreMemberAttribute : Attribute
{
    public IgnoreMemberAttribute(
        Type sourceType,
        Type destinationType,
        string memberName) { }
}
```

Excludes `memberName` from the generated destination assignments. Equivalent to `.ForMember(d => d.Prop, o => o.Ignore())` in a runtime Profile.

```csharp
[GenerateMap(typeof(User), typeof(UserDto))]
[IgnoreMember(typeof(User), typeof(UserDto), nameof(UserDto.InternalId))]
public partial class UserMappingProfile { }
```

### `[MapMember]`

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

Renames the source member used to populate a destination member. Equivalent to `.ForMember(d => d.Dst, o => o.MapFrom(s => s.Src))` in a runtime Profile.

```csharp
[GenerateMap(typeof(User), typeof(UserDto))]
[MapMember(typeof(User), typeof(UserDto), nameof(UserDto.FullName), nameof(User.Name))]
public partial class UserMappingProfile { }
```

### `[NullSubstitute]`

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

Emits a null-coalesce in the generated assignment so that `value` is used when the source member is null. Equivalent to `.ForMember(d => d.Prop, o => o.NullSubstitute(value))` in a runtime Profile. A null `value` applies no substitute.

```csharp
[GenerateMap(typeof(User), typeof(UserDto))]
[NullSubstitute(typeof(User), typeof(UserDto), nameof(UserDto.DisplayName), "Anonymous")]
public partial class UserMappingProfile { }
```

### `[SkipNullSourceMembers]`

```csharp
[AttributeUsage(AttributeTargets.Class, AllowMultiple = true)]
public sealed class SkipNullSourceMembersAttribute : Attribute
{
    public SkipNullSourceMembersAttribute(Type sourceType, Type destinationType) { }
    public string[] AllowNull { get; set; }
}
```

Leaves a destination member as it is when its source member is null, for one pair. `AllowNull` names the destination members that still take a null. It is the generated form of `SkipNullSourceMembers()` and `AllowNull()`; see [Skipping null source members](source-generator.md#skipping-null-source-members) for what the generated map does.

```csharp
[GenerateMap(typeof(UserEdit), typeof(User))]
[SkipNullSourceMembers(typeof(UserEdit), typeof(User), AllowNull = new[] { nameof(User.Nickname) })]
public partial class UserMappingProfile { }
```

### Combining attributes

All four attributes are `AllowMultiple = true` and scope their effect via the explicit `(sourceType, destinationType)` pair, so a single profile class can customize multiple maps:

```csharp
[GenerateMap(typeof(User), typeof(UserDto))]
[GenerateMap(typeof(Order), typeof(OrderDto))]
[IgnoreMember(typeof(User), typeof(UserDto), nameof(UserDto.InternalId))]
[MapMember(typeof(User), typeof(UserDto), nameof(UserDto.FullName), nameof(User.Name))]
[NullSubstitute(typeof(User), typeof(UserDto), nameof(UserDto.DisplayName), "Anonymous")]
[NullSubstitute(typeof(Order), typeof(OrderDto), nameof(OrderDto.Notes), "N/A")]
public partial class AppMappingProfile { }
```

### Analyzer diagnostics for attributes

| Code | Severity | Trigger |
|---|---|---|
| DM003 | Warning | Attribute references a property name, or an `AllowNull` name, that does not exist on the declared source or destination type |
| DM004 | Warning | `[MapMember]` source and destination property types are incompatible |
| DM005 | Error | The destination has no constructor the profile class can call without arguments or has several that compete for that call, or has a `required` member the generated code leaves unset and no `[SetsRequiredMembers]`; the pair is not generated. Map it with `CreateMap` |
| DM010 | Error | `[SkipNullSourceMembers]` on a destination that only an object initializer fills (1.6.0): mapping onto an existing one builds a new one and keeps none of its values. Give it a settable property, or remove the attribute |

DM006 to DM009 (1.4.0) are off by default. See [Source Generator](source-generator.md#analyzer-diagnostics) for what they report and how to turn them on.

## How Destination Members Are Resolved

Each destination member gets its value from the first rule that applies. Names match case-insensitively.

1. `ForMember`: `Ignore`, `MapFrom` or `NullSubstitute`
2. The source's own property of the same name
3. Flattening from the source's own members (`Customer.Name` for `CustomerName`)
4. An [included member](#includemembers)'s property of the same name, in `IncludeMembers` order
5. Flattening through an included member
6. Unflattening from the source's own members (`CustomerName` into `Customer.Name`)
7. Otherwise the member is unmapped and keeps its default

### Conversions

When a source is found, its value is converted by the first of these that applies:

1. Directly assignable
2. Safe numeric widening (`int` to `long`)
3. The same enum with different nullability (null into a non-nullable enum throws)
4. `Nullable<T>` into `T` (null gives `default(T)`)
5. Enum to a different enum, by member name
6. A type converter registered with `CreateTypeConverter` for that exact pair. With `ConvertSimpleTypes()`, also for the nullable forms of the pair
7. Dictionary to dictionary
8. Collection to collection, element by element (`List<T>`, `T[]`, the common collection interfaces and, from 1.6.0, [sets](#sets-160))
9. A nested object, through its registered map

A flattened path maps only when its leaf is directly assignable, the same enum with different nullability, or `Nullable<T>` against `T`. A same-named member with none of these conversions is left unmapped (and reported by validation).

A member with `NullSubstitute` that maps one enum type into another converts a non-null source value the same way in `Map` and `ProjectTo`:

- By number when either member is non-nullable and the underlying types match. A non-nullable source of a different underlying type also keeps its number.
- By name, as the member without `NullSubstitute` does, when both members are nullable and the substitute has the member's type. A name the destination lacks throws `DeltaMapperException` in `Map` and gives `null` in `ProjectTo`.
- A null source gives the substitute.

### Sets (1.6.0)

A `HashSet<T>`, `ISet<T>` or `IReadOnlySet<T>` member of a runtime map builds from a generic collection or an array, such as a `List<T>` or another set.

```csharp
class Order { public List<string> Tags { get; set; } = []; }
class OrderDto { public HashSet<string> Tags { get; set; } = []; }
// mapper.Map<Order, OrderDto>(new Order { Tags = ["a", "b", "a"] }).Tags.Count is 2
```

- Each item maps as a list item does, through its registered map. The set uses the default comparer, so equal items collapse; a class with no `Equals` override keeps every instance.
- A member that is already assignable stays shared: a `HashSet<int>` into an `ISet<int>` gives the same instance.
- A map registered for the pair or for a base class of its source, or a generated map for the pair, is used instead of the items. For a member, so is a type converter for the pair.
- A member declared as an interface, such as `IReadOnlyList<A>`, needs a map from that interface when a class that implements it, such as `List<A>`, has a map to the set.
- `SortedSet<T>`, `ImmutableHashSet<T>` and set subclasses are not built, and a pair with one of them needs a map as before.
- When a map turns the items of a member into a non-nullable struct, a null item throws `DeltaMapperException` naming the member.
- `Patch` compares sets by membership, as [change tracking](change-tracking.md) describes. [`ProjectTo`](#projections-projectto-getprojection) loads the items as a list, then collects them into a `HashSet<T>`.
- At the root, `Map<HashSet<B>>(items)` needs a map from the item type to `B`. Registered converters and `ConvertSimpleTypes()` apply to members, not to the items of a root collection: use `items.Select(...)` for those.
- A [source-generated](source-generator.md#collection-members) map does not build a set: it assigns a set of the same type, and skips any other set member and reports DM001.

### Constructor selection

A destination is built through a constructor when it has an `init`-only property or no parameterless constructor (of any visibility), unless the map uses `ConstructUsing`. The largest public constructor whose parameters all resolve is used: a parameter resolves when it has any `ForMember`, a same-named source property, or another source the rules above can convert. When none qualifies, a constructor whose unresolved parameters each have a declared default value or are a `params` array is used, and it is given the defaults (an empty array for `params`). Among such constructors the one that uses the most source members wins, then the one with the most parameters, then one without a `params` array; a remaining tie fails `Build` as ambiguous. When no constructor qualifies that way, a `params` collection parameter (C# 13: `params List<int>`, any interface a `List<T>` implements such as `params IEnumerable<int>`, or any non-abstract class with a public parameterless constructor) that no source feeds also takes a default: a new empty collection for each `Map` or each `ProjectTo` row. A `params` span, an immutable collection and any other collection that cannot be built empty stay unresolved, and a `params` collection a source or `ForMember` feeds takes that value, null included. This does not apply to an abstract type. A struct takes such a constructor only when a source member feeds one of its parameters; otherwise it is built default-initialised, as `new S()` builds it. When no constructor qualifies either way, `Create()` throws `DeltaMapperException` naming the unresolved parameters. A non-abstract type with no public constructor but a parameterless one is built through it (a struct's implicit one, or a non-public one on a class) and `Map` always returns a new instance for it, even when a destination is passed. Remaining settable and `init` properties are then assigned as usual.

### Nullable Value Type Coercion

When a source property is `Nullable<T>` and the destination is `T`, DeltaMapper assigns `default(T)` when the source is null:

- `Guid?` → `Guid`: assigns `Guid.Empty`
- `int?` → `int`: assigns `0`
- `DateTime?` → `DateTime`: assigns `DateTime.MinValue`

## Flattening

When no direct source property matches a destination property name, DeltaMapper attempts to resolve it by walking the source's object graph. The destination property name is parsed as a concatenation of property names along the path.

```csharp
public class Order
{
    public int Id { get; set; }
    public Customer? Customer { get; set; }
}
public class Customer { public string? Name { get; set; } }

// Destination property CustomerName is resolved from Order.Customer.Name
public class OrderDto
{
    public int Id { get; set; }
    public string? CustomerName { get; set; }
}

// No configuration required
CreateMap<Order, OrderDto>();
```

Multi-level chains are resolved recursively (`Order.Customer.Address.Zip` → `CustomerAddressZip`). If any intermediate object in the chain is null, `Map` does not throw: the destination member is left at its default (null for reference and nullable types). The flattened getter is compiled into a delegate at build time, so mapping does not use reflection. (`ProjectTo` treats null intermediates differently; see [EF Core Integration](efcore-integration.md).)

## Unflattening

When a destination property is a complex type and no direct source property matches its name, DeltaMapper attempts to unflatten by treating the destination property name as a prefix. Source properties whose names start with that prefix (case-insensitive) are assigned to the corresponding sub-properties of a new destination object.

```csharp
// Flat source
public class OrderFlatDto
{
    public int Id { get; set; }
    public string? CustomerName  { get; set; }
    public string? CustomerEmail { get; set; }
}

// Nested destination — Customer is reconstructed from CustomerName and CustomerEmail
public class Order
{
    public int Id { get; set; }
    public Customer? Customer { get; set; }
}
public class Customer
{
    public string? Name  { get; set; }
    public string? Email { get; set; }
}

// No configuration required
CreateMap<OrderFlatDto, Order>();
```

Flattening and unflattening can be combined in the same map when some properties are flat and others are complex.

## Assembly Scanning

Instead of listing profiles one by one, scan an entire assembly:

```csharp
// By Assembly reference
cfg.AddProfilesFromAssembly(typeof(UserProfile).Assembly);

// By marker type (resolves assembly from typeof(T))
cfg.AddProfilesFromAssemblyContaining<UserProfile>();
```

The scanner discovers all concrete, non-generic `Profile` subclasses that have a public parameterless constructor. Abstract profiles and profiles requiring constructor arguments are silently skipped. Scanning and explicit `AddProfile<T>()` calls can be combined.

To also scan assemblies referenced by the given assembly, pass `includeReferencedAssemblies: true`:

```csharp
cfg.AddProfilesFromAssembly(typeof(Startup).Assembly, includeReferencedAssemblies: true);
cfg.AddProfilesFromAssemblyContaining<Startup>(includeReferencedAssemblies: true);
```

## Type Converters

Register a global type converter once and it applies, across all maps, to every member (property, `init` member or constructor parameter) whose source and destination types are exactly that pair and whose value cannot be assigned as is. Flattened members do not use type converters, unless `ConvertSimpleTypes()` is on.

```csharp
MapperConfiguration.Create(cfg =>
{
    cfg.CreateTypeConverter<string, DateTime>(s => DateTime.Parse(s));
    cfg.CreateTypeConverter<int, string>(i => i.ToString("D6"));
    cfg.AddProfile<OrderProfile>();
});
```

The signature is:

```csharp
MapperConfigurationBuilder CreateTypeConverter<TSource, TDest>(Func<TSource, TDest> converter);
```

A converter is only invoked when the source and destination property types differ. Same-type properties continue to use the direct convention assignment path. When the source value is null the converter is not called; the destination receives null or default.

## Simple conversions (1.6.0)

Without the option, a same-named member whose types have none of the [conversions above](#conversions) stays unset. `ConvertSimpleTypes()` adds the conversions below for runtime maps.

```csharp
MapperConfiguration.Create(cfg =>
{
    cfg.ConvertSimpleTypes();
    cfg.AddProfile<OrderProfile>();
});
```

A value that does not fit throws `DeltaMapperException` (`The text is not a valid 'Int32'.`), naming the member, with no inner exception and without the value.

| From | To | Rule |
|---|---|---|
| enum | `string` | The member name; a `[Flags]` value as `A, B`; a value with no name throws |
| `string` | enum | The name, matched by exact case first, then ignoring case; comma lists only for `[Flags]`; digits throw |
| enum | integral, and back | By number, range-checked |
| integral | another integral | Range-checked |
| any number | `float`, `double` | The nearest value; overflow throws |
| `float`, `double` | `decimal` | See below |
| number, `bool`, `char`, `Guid`, `DateTime`, `DateTimeOffset`, `DateOnly`, `TimeOnly`, `TimeSpan` | `string` | Invariant culture; dates and times as `"O"`, `TimeSpan` as `"c"`, `Guid` as `"D"` |
| `string` | the same types | Invariant `TryParse`; `"1,5"` throws; dates in ISO 8601 |

- `float` or `double` into `decimal`: a whole number keeps its exact value; a fraction gives the shortest decimal that reads back as the same number, rounded to 28 decimal places, so a value too close to zero for 28 places becomes 0. NaN, infinity and a magnitude of 2^96 or more throw.
- Any number into `float` or `double` gives the nearest value. `Map` gives the same result on every supported .NET version.
- Dates and times are read as ISO 8601. Text without an offset is UTC, and a `DateTime` read from text is always UTC. Hour 24 is not valid.
- Text into `TimeSpan` needs a colon: `"00:05:00"`, not `"5"`.
- When two enum names differ only by case and neither matches exactly, the first one .NET lists is used.

The order is: the [conversions](#conversions) above, a registered [type converter](#type-converters), then this table. A converter registered with `CreateTypeConverter` also serves the nullable forms of its pair, and a null it returns gives `default` in a non-nullable member. A list item or a dictionary value goes through a registered map, then a converter, then the table. Dictionary keys are not converted.

- A null source gives null for a nullable or `string` member and `default` for a value type. Null text into a non-nullable enum throws. An empty string is not null, and does not parse.
- Flattened members and `MapFrom` results convert as an own member does: an enum into another enum goes by name, in `Map` and in `ProjectTo`. `ProjectTo` casts a `[Flags]` pair whose members differ by number, as [EF Core integration](efcore-integration.md#enums-that-differ) describes.
- A null flattened source assigns nothing to a value-type member.
- The parts of an unflattened object convert as properties do. `ProjectTo` refuses a part that a registered converter serves, and names it. A part has no `ForMember` of its own: to set one yourself, set the whole member with `MapFrom`. A `Condition` on the member is not applied, so it does not stop the parts from being written.
- `ProjectTo` converts an enum to text, gives null for a value with no name (`Map` throws), and refuses a `[Flags]` enum. A numeric pair is cast by the query provider, without the range check. `ValidationRules.Strict` reports each simple conversion that `ProjectTo` casts without a check or refuses.
- The option covers runtime maps. For a `[GenerateMap]` pair, the analyzer reports the member (DM001).

Some pairs need a decision from your app, so they stay unconverted; register the conversion you want:

```csharp
cfg.CreateTypeConverter<double, int>(d => (int)Math.Round(d));                    // fraction into integral
cfg.CreateTypeConverter<DateTime, DateTimeOffset>(d => new DateTimeOffset(DateTime.SpecifyKind(d, DateTimeKind.Utc)));
cfg.CreateTypeConverter<DateTime, DateOnly>(DateOnly.FromDateTime);
cfg.CreateTypeConverter<bool, int>(b => b ? 1 : 0);
cfg.CreateTypeConverter<char, int>(c => c);
cfg.CreateTypeConverter<Money, string>(m => m.ToString());                        // object.ToString() for your type
```

## Conditional mapping

Skip a property mapping when a condition is not met. The destination property keeps its default or existing value.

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

Conditions work alongside `MapFrom` and `NullSubstitute`. The condition is evaluated first, and if false the member option is skipped entirely. `Ignore` and `Condition` cannot be combined on the same member; use `Condition` alone to conditionally skip mapping.

A `Condition` lambda can read a [per-call value](#parameters-in-map-and-patch-160), and `SkipNullSourceMembers` covers the common null test for [every member of a map](#skipping-null-source-members-160).

## Skipping null source members (1.6.0)

By default a null source value is written to the destination. With `SkipNullSourceMembers`, a destination member whose source value reads null is left as it is, so `Patch` with a partial DTO no longer erases data.

```csharp
MapperConfiguration.Create(cfg =>
{
    cfg.SkipNullSourceMembers();                    // every runtime map
    cfg.AddProfile<UserProfile>();
});

public class UserProfile : Profile
{
    public UserProfile()
    {
        CreateMap<UserPatch, User>();               // skips nulls (global)
        CreateMap<UserEdit, User>()
            .ForMember(d => d.Name, o => { o.AllowNull(); o.Condition(s => s.NameWasSent); }); // clears Name only when sent
        CreateMap<Raw, User>().SkipNullSourceMembers(false); // opts this map out
    }
}
```

`CreateMap<S, D>().SkipNullSourceMembers()` turns it on for one map. An inheritance link takes its own setting, else the nearest base map's, else the global one. A convention `ReverseMap` takes only the global setting. The global call does not reach [source-generated maps](source-generator.md#skipping-null-source-members); they use `[SkipNullSourceMembers]`.

| Case | Result |
|---|---|
| Order | `Ignore`, then `Condition`, then the read, then `NullSubstitute`, then the null test, then the conversion |
| Null test | On the value as read, before any conversion: `int?` into `int` keeps the destination's value instead of writing 0, and a null enum is skipped instead of throwing |
| `NullSubstitute` member with no `MapFrom` | Never skipped; the substitute is written |
| `AllowNull()` member | Never skipped; the null is written |
| `MapFrom` or a resolver returns null | Skipped |
| Null collection, empty collection | Skipped, written: an empty list clears |
| Flattened path, null at any link | Skipped |
| Unflattened member | Skipped when every part is null. A partly null one gives a new object that keeps the old values of the null parts; nested members no source feeds are not kept |
| Nested object, present | Mapped to a new object that replaces the old one whole |
| New destination | A member keeps its initializer value, a `required` member with an initializer included; a `required` member with none takes the null. A generated map writes the null to every `required` member |
| Constructor parameter, no destination passed | Unchanged: a parameter needs a value |
| Constructor-built destination, one passed | The new instance takes the passed object's same-named value, for parameters, `init` and settable members, whenever a member is skipped, also for a false `Condition` |
| `ProjectTo` | Ignores the setting |

- A child map follows the global setting, or its own.
- A member that is ignored or that no source feeds is not copied to the new object.
- If the parameter cannot hold the passed object's value, it gets what it gets without the setting.
- `ValidationRules.NullableToNonNullable` does not report a property of a map that skips nulls.
- A member with `MapFrom` and `NullSubstitute` is skipped when the `MapFrom` returns null: the substitute applies to a member with no `MapFrom`.

## Records and Init-Only Properties

Records, `init`-only types and classes whose properties are set only by a constructor map without configuration. See [Constructor selection](#constructor-selection) for how the constructor is chosen. Constructor parameters and `init` properties get the same conversions as settable properties: flattening, nested maps, collections, numeric widening and type converters. Types built through a constructor (records, `init`-only types and classes without a parameterless constructor) are constructed new, including when mapping onto an existing instance: use the returned object. `Patch` compares the instance passed in with the new one and returns the new one in `Result`. [`FillExistingDestinationsInPlace()`](#fillexistingdestinationsinplace-140) changes that for a class with a settable member. A cycle that reaches the same source object while its constructor arguments are being mapped throws `DeltaMapperException`; ignore the member that closes the cycle.

```csharp
public record UserDto(int Id, string Email, string FullName);

// No special configuration required — constructor injection is automatic
var dto = mapper.Map<User, UserDto>(user);
```

## Middleware Pipeline

Implement `IMappingMiddleware` to intercept every mapping call.

```csharp
public sealed class LoggingMiddleware : IMappingMiddleware
{
    public object Map(object source, Type destType, MapperContext ctx, Func<object> next)
    {
        Console.WriteLine($"Mapping {source.GetType().Name} -> {destType.Name}");
        var result = next();
        Console.WriteLine("Done");
        return result;
    }
}

cfg.Use<LoggingMiddleware>();
```

When no middleware is registered, the core delegate is invoked directly, without the pipeline. Registering any middleware routes every `Map` call through the pipeline, which allocates a small closure per call and turns off the direct path to source-generated maps.

## DI Integration (ASP.NET Core / Generic Host)

```csharp
builder.Services.AddDeltaMapper(cfg =>
{
    cfg.AddProfilesFromAssemblyContaining<UserProfile>();
});

public class UserService(IMapper mapper)
{
    public UserDto GetUser(User user) => mapper.Map<User, UserDto>(user);
}
```

`AddDeltaMapper` registers `MapperConfiguration` as a singleton. It registers `IMapper` as a singleton too, unless a map uses a [member resolver](#member-resolvers-150) or a [type converter from DI](#type-converters-from-di-150): then `IMapper` is scoped, and each resolver and converter type the maps use is registered as transient when you have not registered it.

### Several calls (1.6.0)

Each module of an application can call `AddDeltaMapper`. The calls merge into one configuration: maps, converters, middleware and switches of every call apply to all maps, and the last registration of a pair wins.

```csharp
services.AddDeltaMapper(cfg => cfg.AddProfile<UsersProfile>());                         // module A
services.AddDeltaMapper(cfg => { cfg.AddProfile<BillingProfile>(); cfg.SkipNullSourceMembers(); }); // module B
// the switch of B applies to the maps of A
```

- A middleware type an earlier call added is not added again, so two modules can both call `AddMapperTracing()`. Two `Use<T>()` of one type inside one call both run.
- `IMapper` is scoped when a map of any call uses a resolver or a converter from DI.
- Your own `IMapper` or `MapperConfiguration` registration stays in the collection; the container resolves whichever was registered last.
- `AddProfile` always adds. An assembly scan skips a profile type already added, by its own call or an earlier one, so it does not undo an override.
- `Strict`'s `DuplicateMaps` does not report a profile type that several calls add; it reports two different profiles that register one pair, also across calls, so a host that overrides a map on purpose sees it.
- Each call compiles the merged configuration. To compile once, add the profiles of all modules in one call.

## Error Handling

When no mapping is registered `DeltaMapperException` is thrown with a clear, actionable message:

```text
No mapping registered from 'User' to 'UserDto'.
Register a mapping in a Profile using CreateMap<User, UserDto>().
```
