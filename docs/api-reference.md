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
| `IncompatibleMemberTypes` | A by-name source of a property, or of a constructor parameter with no default, that has no conversion to its type |
| `IgnoredConstructorParameter` | A constructor parameter with no declared default that is ignored, so it receives `default` |
| `DuplicateMaps` | A source and destination pair registered more than once; only the last counts. An explicit reverse map beside `ReverseMap()` is not reported |
| `EnumMembersMissing` | A source enum member with no destination member of its name, so `Map` throws for that value |
| `MissingNestedMaps` | A nested member, collection element or dictionary entry that maps through a pair with no map |
| `DuplicateMemberConfiguration` | A map with more than one `ForMember` call for a member; only the first is used |
| `ProjectionDiffersFromMap` | A member that `ProjectTo` casts, nests or refuses and `Map` converts another way or not at all |
| `NonPublicAccessors` | A name match that reads a getter or writes a setter that is not public |
| `NullSubstituteType` | A `NullSubstitute` value of a type the member cannot hold, so `Map` throws for a null |
| `StructDestinationCallbacks` | `BeforeMap` or `AfterMap` on a struct destination, which the callback receives as a copy |
| `CaseCollidingMembers` | Member names that differ only by case, so a name match has more than one candidate |
| `DerivedMapNotIncluded` (1.5.0) | A map whose source and destination both derive from those of another registered map, with no `Include` or `IncludeBase` linking it to a base; see [Inheritance](#inheritance-include-and-includebase) |

`ValidationRules.Default` (0) adds nothing. `ValidationRules.Strict` is the twelve rules of 1.4.0, listed first in the table; `DerivedMapNotIncluded` is outside it, so pass it yourself: `ValidationRules.Strict | ValidationRules.DerivedMapNotIncluded`. `Strict` is an enum member, so the compiler copies its value into your assembly, and its set is fixed at those twelve rules for all of 1.x: a rule added later does not join `Strict`, so `Strict` checks the same rules after an upgrade. A later rule has its own name.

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

Configure each destination member in one `ForMember` call (`o => { o.Condition(...); o.MapFrom(...); }`). When a member is configured more than once, the first configuration is used and later ones are ignored; on a map that uses [`IncludeMembers`](#includemembers), it is an error when the configuration is built.

| Fluent method | Effect |
|---|---|
| `BeforeMap((src, dst) => ...)` | Hook runs before property assignment |
| `AfterMap((src, dst) => ...)` | Hook runs after property assignment |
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

// 1.4.0: the same five calls with projection parameters (see Projection parameters)
IQueryable<TDestination> ProjectTo<TSource, TDestination>(IQueryable<TSource> source, IReadOnlyDictionary<string, object?> parameters);
IQueryable<TDestination> ProjectTo<TDestination>(IQueryable source, IReadOnlyDictionary<string, object?> parameters);
IQueryable ProjectTo(IQueryable source, Type destinationType, IReadOnlyDictionary<string, object?> parameters);
Expression<Func<TSource, TDestination>> GetProjection<TSource, TDestination>(IReadOnlyDictionary<string, object?> parameters);
LambdaExpression GetProjection(Type sourceType, Type destinationType, IReadOnlyDictionary<string, object?> parameters);
```

The `ProjectTo` and `GetProjection` members are default interface members, so an `IMapper` implementation written against 1.2.0 still compiles; calling them on it throws `NotSupportedException`. `GetProjection` on the mapper returns the same cached expression as `MapperConfiguration.GetProjection`, so code that holds only an `IMapper` (a service from dependency injection, for example) can reach it.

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

Supported: convention matching, `ForMember`/`MapFrom`, `Ignore`, `NullSubstitute`, flattening, unflattening, `IncludeMembers`, nested objects (null-checked, struct sources included), collections and arrays, `Nullable<T>` into `T`, numeric widening, numeric, enum, `bool` and `char` casts for pairs `Map` does not convert, casts for pairs with no registered map (user-defined `explicit` and `implicit` operators, downcasts, interface to class), enum to a different enum by name, positional records, init-only types and constructor-only classes.

Refused when the projection is built (throws `DeltaMapperException` naming the map, the member and the reason): `BeforeMap`, `AfterMap`, `ConstructUsing`, `Condition`, a member mapped by a [resolver](#member-resolvers-150), a collection element type with no registered map, a nested type with no registered map and no cast to the destination type, a member covered by `CreateTypeConverter` whose pair has no other conversion a query can run, a pair with no registered map and no cast (numeric, enum, operator or reference conversion), and a dictionary needing conversion. A failed build is not cached.

### Projecting linked maps (1.5.0)

A map with [`Include` or `IncludeBase`](#inheritance-include-and-includebase) links projects every linked derived map too. The projection tests the most derived source type first and ends in the base map, so the query returns each row as the derived destination that fits it. The links apply to nested members and collection elements as well. A pair with no link projects as before.

- A linked derived map that a projection refuses (a `Condition`, say) makes the base projection throw, and the message names that map.
- A derived source type that no link names is projected by the nearest linked map above it.
- A self-reference a base map leaves out of its projection is left out of every derived arm.

See [EF Core Integration](efcore-integration.md#polymorphic-projections-150) for what composes after such a projection.

### Projection parameters (1.4.0)

A map can read a value that is fixed per query, such as the current time or a tenant id, and take it from the caller of `ProjectTo`. Declare it in a `MapFrom` expression with `ProjectionParameter.Of<T>(name)`, and supply the values in a dictionary:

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
- `Map` cannot evaluate a parameter: it throws `NotSupportedException` naming it.
- Each call gets its own expression, so concurrent calls share no values. A map with no parameter returns the cached expression, whatever dictionary is passed.
- `GetTypeMaps()` lists what each map needs in `TypeMapInfo.ProjectionParameters`. The `DeltaMapper.EFCore` extensions take the dictionary too; see [EF Core Integration](efcore-integration.md#api).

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

### Combining attributes

All three attributes are `AllowMultiple = true` and scope their effect via the explicit `(sourceType, destinationType)` pair, so a single profile class can customize multiple maps:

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
| DM003 | Warning | Attribute references a property name that does not exist on the declared source or destination type |
| DM004 | Warning | `[MapMember]` source and destination property types are incompatible |
| DM005 | Error | The destination has no constructor the profile class can call without arguments or has several that compete for that call, or has a `required` member the generated code leaves unset and no `[SetsRequiredMembers]`; the pair is not generated. Map it with `CreateMap` |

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
6. A type converter registered with `CreateTypeConverter` for that exact pair
7. Dictionary to dictionary
8. Collection to collection, element by element (`List<T>`, `T[]` and the common collection interfaces)
9. A nested object, through its registered map

A flattened path maps only when its leaf is directly assignable, the same enum with different nullability, or `Nullable<T>` against `T`. A same-named member with none of these conversions is left unmapped (and reported by validation).

A member with `NullSubstitute` that maps one enum type into another converts a non-null source value the same way in `Map` and `ProjectTo`:

- By number when either member is non-nullable and the underlying types match. A non-nullable source of a different underlying type also keeps its number.
- By name, as the member without `NullSubstitute` does, when both members are nullable and the substitute has the member's type. A name the destination lacks throws `DeltaMapperException` in `Map` and gives `null` in `ProjectTo`.
- A null source gives the substitute.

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

Register a global type converter once and it applies, across all maps, to every member (property, `init` member or constructor parameter) whose source and destination types are exactly that pair and whose value cannot be assigned as is. Flattened members do not use type converters.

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

## Error Handling

When no mapping is registered `DeltaMapperException` is thrown with a clear, actionable message:

```text
No mapping registered from 'User' to 'UserDto'.
Register a mapping in a Profile using CreateMap<User, UserDto>().
```
