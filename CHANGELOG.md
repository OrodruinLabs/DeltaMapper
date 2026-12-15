# Changelog

All notable changes to DeltaMapper are documented in this file.

The format follows [Keep a Changelog](https://keepachangelog.com/en/1.1.0/).
DeltaMapper uses [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

---

## [Unreleased]

## [1.6.0] — 2026-12-15

### Added

- `MapperConfigurationBuilder.SkipNullSourceMembers()` and `IMappingExpression.SkipNullSourceMembers(bool skip = true)` leave a destination member as it is when its source value reads null, so `Patch` with a partial DTO no longer erases data. The test is on the value as read, so `int?` into `int` keeps the destination's value. A map takes its own setting, else the nearest base map's, else the global one, and `ProjectTo` ignores the setting. See [Skipping null source members](docs/api-reference.md#skipping-null-source-members-160) for every rule.
- `IMemberOptions.AllowNull()` lets one member still take a null, as in `o.AllowNull(); o.Condition(s => s.NameWasSent);`. `IMappingExpression.SkipNullSourceMembers` and `AllowNull` are default interface members.
- `[SkipNullSourceMembers(typeof(Source), typeof(Destination), AllowNull = ...)]` gives a `[GenerateMap]` pair the same behaviour; the global call does not reach generated maps. Source generator diagnostic DM010 (an error, on by default) reports the attribute on a destination that only an object initializer fills, where an existing object cannot keep its values.
- `IMapper.MapWithParameters` (three overloads) and `IMapper.Patch(source, destination, parameters)` take an `IReadOnlyDictionary<string, object?>` of per-call values that `MapFrom` and `Condition` lambdas read with `ProjectionParameter.Of<T>("name")`, in nested, list and inherited maps too. A missing or mistyped value throws `DeltaMapperException` naming the parameter, and `Map` throws `NotSupportedException` for a map that reads one. The new members are default interface members: a class of your own that implements or wraps `IMapper` must forward them. See [Parameters in Map and Patch](docs/api-reference.md#parameters-in-map-and-patch-160).
- `MapperConfigurationBuilder.ConvertSimpleTypes()` makes `Map` convert between enums, numbers, text, dates, `Guid`s and `TimeSpan`s, which 1.5.0 left unset or refused. A value that does not fit throws `DeltaMapperException`, and a registered `CreateTypeConverter` converter ranks above it. Runtime maps only; the pairs it leaves out and the rules are in [Simple conversions](docs/api-reference.md#simple-conversions-160).
- The parts of an unflattened object convert too under `ConvertSimpleTypes()`. A member whose parts all need converting is now built; a part that now converts can make an `IncludeMembers` member ambiguous, which stops the build and names both sources; and `ProjectTo` refuses a part it cannot convert, or that a registered converter serves, naming it (`Address.Zip`).
- In a runtime map, a member of type `HashSet<T>`, `ISet<T>` or `IReadOnlySet<T>` builds from a generic collection or an array in `Map`, `Patch` and `ProjectTo`, and so does a root `Map<HashSet<T>>(items)` when a map covers the items. 1.5.0 threw "No mapping registered" for such a pair. Equal items collapse under the default comparer, and a member that is already assignable stays shared. A registered map for the pair is used instead of the items. Other set types and subclasses are not built. See [Sets](docs/api-reference.md#sets-160) for the rules.

### Changed

- A list item or dictionary value that a registered type converter covers maps through it, where 1.5.0 threw "No mapping registered".
- `Patch` looks up the destination's property layout once per call when it reads both sides as the same type, and `Map` and `Patch` onto an existing destination find a generated map with one registry lookup instead of two; results, exceptions and allocations are unchanged.
- DM003 also reports an `AllowNull` name that is not a member of the destination.
- Several `AddDeltaMapper` calls on one service collection merge into one configuration: maps, converters, middleware and switches of every call apply to all maps, and the last registration of a pair wins. In 1.5.0 the container resolved the last call's configuration only. `Strict` now also reports a pair that two different profiles register in different calls. See [Several calls](docs/api-reference.md#several-calls-160).
- `Strict` reports a `[Flags]` enum pair that `Map` converts by name and `ProjectTo` by number, when a name of the source enum is missing from the destination enum or has another number there. A strict check that passed can now fail; give both enums the same names and numbers, or use `MapFrom`.
- The `ProjectTo` error for a parameter of the wrong type reads "... needs the parameter 'rate' (Int32), but the value is a String." where 1.5.0 wrote "...: the parameter 'rate' is a Int32, but the value is a String."
- `ValidationRules.IncompatibleMemberTypes`, and so `Strict`, reports a source property that matches a part of an unflattened object and does not fill it, such as a text `AddressZip` for a numeric `Address.Zip`. `Map` leaves such a part unset, as before. A strict check that passed can now fail; set the member with `MapFrom`. `ConvertSimpleTypes()` makes `Map` fill a part it covers.
- `AddProfile<T>()`, `AddProfilesFromAssembly`, `AddProfilesFromAssemblyContaining<T>()` and so `AddDeltaMapper` throw the exception a profile's constructor throws, with its own stack trace, where 1.5.0 wrapped it in a `TargetInvocationException`. Code that catches `TargetInvocationException` around the setup no longer catches it. `AddProfile(profile)` is unchanged.

### Fixed

- `ForMember` throws `ArgumentException` when the map is configured if the expression is not a direct member of the destination. A nested member such as `d => d.Home.City` names the member to use `MapFrom` on; 1.5.0 ignored the rule or wrote the destination's own `City`. A static member, a captured variable, a member reached through a method call or an indexer, and a member of the result of a user-defined conversion throw `Expression must be a member access expression`. An application with such a rule starts on 1.5.0 and fails at startup on 1.6.0 until the rule is corrected. (#138)
- The `DeltaMapperException` that `Map`, `Patch`, `ProjectTo` or `GetProjection` throws when the requested pair has no map names generic and nullable types in full, in the message and in its `CreateMap` hint: `Page<Order>`, `Outer<Int32>.Inner<String>` and `Pt?`, where 1.5.0 wrote ``Page`1``, ``Inner`1`` and ``Nullable`1``. Built-in types keep their .NET names, such as `Int32`. The errors for a map that `ProjectTo` refuses name types the same way.
- `ProjectTo` fills a list or an array from an `ImmutableArray<T>`, where 1.5.0 threw `ArgumentException`.
- `ProjectTo` gives a flattened `NullSubstitute` member the value `Map` gives, where 1.5.0 gave the substitute on every row. EF Core's InMemory provider cannot read a complex type, so there a member read through one throws `KeyNotFoundException`.
- `Map` and `Patch` run the registered map of a struct member, where 1.5.0 left a property unset and threw for a constructor parameter. A `MapFrom` that returns such a struct runs the map too, in `Map`, `Patch` and `ProjectTo`, where 1.5.0 threw. A nullable struct member (`Money?`) is unchanged.
- In `ProjectTo`, a null struct on a flattened path gives null to a nullable member and the declared default to a record parameter, as `Map` does, where 1.5.0 gave 0. A non-nullable member still gets 0.
- The error for a null dictionary value names a generic struct in full (`MoneyDto<Int32>`), where 1.5.0 wrote ``MoneyDto`1``.

## [1.5.0] — 2026-12-15

### Added

- `Include<TDerivedSrc, TDerivedDst>()` and `IncludeBase<TBaseSrc, TBaseDst>()` link a derived map to a base map. The derived map takes the base map's `ForMember` configuration and its `BeforeMap` and `AfterMap` hooks (base first); its own `ForMember` for a member replaces the whole inherited member, and `ConstructUsing`, `MemberList`, `IncludeMembers` and `ReverseMap` stay with each map. `Map` and `Patch` through a base pair run the linked derived map that fits the instance, and a `ReverseMap` on both pairs links the reverse maps too. `Build` throws `DeltaMapperException`, listing every error, for a link whose pairs do not derive from each other, whose derived source is the base source, that names a pair with no `CreateMap`, that sends one source to two destinations, or that gives a map two bases. `GetTypeMaps()` lists an inherited member as `Explicit`, with the base map's lambda as its `SourceExpression`. `Include`, `IncludeBase` and `MapFrom<TResolver, TMember>()` are default interface members: another `IMappingExpression` or `IMemberOptions` implementation throws `NotSupportedException`. Generated maps stay exact-pair. `IncludeAllDerived` is not provided.
- `ProjectTo` and `GetProjection` follow `Include` and `IncludeBase` links: a projection tests the most derived source type first and builds the linked derived DTO for each row, for the root map, nested members and collection elements. EF Core translates it for table-per-hierarchy and table-per-type mappings on SQLite and for table-per-hierarchy on SQL Server. A DTO member behind such a projection cannot take a later `Where`; filter or sort the entity before `ProjectTo`. A linked derived map that a projection refuses makes the base projection throw, naming that map.
- `IMemberResolver<TSource, TMember>` and `MapFrom<TResolver, TMember>()` compute a destination member with a resolver that the mapper takes from a service provider, once per root call. `MapperConfiguration.CreateMapper(IServiceProvider)` makes a mapper that builds resolvers and type converters from the provider you pass; `CreateMapper()` throws `DeltaMapperException` for a configuration whose maps use a member resolver or a type converter from DI. `AddDeltaMapper` registers each resolver and converter type the maps use as transient unless you registered it, and registers `IMapper` as scoped when a map uses either. A map with a resolver member is not projectable: `TypeMapInfo.IsProjectable` is false and `ProjectTo` throws, naming the member.
- `ITypeConverter<in TSource, out TDestination>` and `CreateTypeConverter<TSource, TDest, TConverter>()` register a type converter that the mapper takes from a service provider, one instance per root call. A null value gives `default` without building the converter, as the `Func` overload does. The last `CreateTypeConverter` for a pair wins, whichever overload. `ProjectTo` treats it as it treats a `Func` converter: the member projects with the conversion the pair has without converters, and only a member with no other conversion is refused, naming the converter; `IsProjectable` stays true. The source generator does not support converters from DI.
- `ValidationRules.DerivedMapNotIncluded` reports a map whose source and destination derive from those of another registered map that no `Include` or `IncludeBase` links to it. It is opt-in and outside `ValidationRules.Strict`, which stays the twelve rules of 1.4.0.
- `MapperConfigurationBuilder.UseGeneratedMaps()` lets a configuration with no profile build, so an app that maps only with `[GenerateMap]` pairs registers with `AddDeltaMapper(cfg => cfg.UseGeneratedMaps())`. Such an app publishes with NativeAOT and trimming without IL warnings, which a CI job checks on a smoke app; the guarantee covers the generated path only.

### Changed

- `Map` maps a class that has no map of its own with the map of its nearest mapped base class, through every overload, in nested members and in collection elements, where 1.4.0 threw `DeltaMapperException`. Only the source type falls back, and only to compiled maps. `ValidationRules.MissingNestedMaps` honours the fallback, so a configuration it rejected in 1.4.0 for such a member now passes.
- `Patch` on a pair whose map has `Include` links diffs the members of the destination's runtime type.
- `Profile.CreateMap` carries `[RequiresUnreferencedCode]` and `[RequiresDynamicCode]`, `AddProfilesFromAssembly` and `AddProfilesFromAssemblyContaining<T>` carry `[RequiresUnreferencedCode]`, and `IMapper.Patch` and `Mapper.Patch` carry both, so a trimmed or NativeAOT publish warns at those calls. A class that implements `IMapper` gets IL2046 and IL3051 for `Patch`; add the same two attributes to its implementation. Behaviour at run time is unchanged.
- The `DeltaMapperException` that `Build` throws for a configuration with no map now names `UseGeneratedMaps()` beside `CreateMap`.
- `MapperContext` is no longer sealed. It has no public constructor, so it still cannot be derived from.
- Runtime `Map` compiles a child map reached through a property or a list or array element into its parent's delegate when the child runs no user code (`BeforeMap`, `AfterMap`, `ConstructUsing`, `MapFrom`, `Condition` or a type converter) and maps no further registered child, so mapping those members is faster. Reference identity tracking is unchanged, and with middleware registered every child map still runs separately.

### Fixed

- `ProjectTo` and `GetProjection` build a constructor-built destination when a property that matches a constructor parameter is declared on a base type of the destination, where 1.4.0 threw.

## [1.4.0] — 2026-12-15

### Added

- `MapperConfigurationBuilder.FillExistingDestinationsInPlace()` makes `Map` and `Patch` onto an existing destination write into the passed instance for a class built through a constructor that has a settable member: the constructor runs only when no instance is passed, a constructor parameter is written to its same-named settable property, and `init`-only members keep the instance's values. A class with no settable member, a class built through a non-public parameterless constructor, a struct and a nested child still come back as new instances. Maps behave as before unless you call it; source-generated maps already fill in place.
- `MapperConfiguration.AssertConfigurationIsValid(ValidationRules)` runs the plain checks plus the rules you pass, and reports every error in one `DeltaMapperException`. The rules only report: what `Map` and `ProjectTo` return does not change.
- `ValidationRules`, a `[Flags]` enum with `Default` and twelve rules: `NullableToNonNullable`, `IncompatibleMemberTypes`, `IgnoredConstructorParameter`, `DuplicateMaps`, `EnumMembersMissing`, `MissingNestedMaps`, `DuplicateMemberConfiguration`, `ProjectionDiffersFromMap`, `NonPublicAccessors`, `NullSubstituteType`, `StructDestinationCallbacks` and `CaseCollidingMembers`.
- `ValidationRules.Strict` combines the twelve rules. It is an enum member, so the compiler copies its value into your assembly, and its set stays fixed in 1.x: a rule added later does not join it.
- `ProjectionParameter.Of<T>(name)` declares a value fixed per query inside a `MapFrom` expression. `ProjectTo` and `GetProjection` take the values as an `IReadOnlyDictionary<string, object?>`: `MapperConfiguration.GetProjection` and `IMapper.GetProjection` each gain two overloads, `IMapper.ProjectTo` gains three, and `DeltaMapper.EFCore` gains two `ProjectTo` extension methods. EF Core sends the value as a SQL parameter, not as a literal. A missing or mistyped parameter throws a `DeltaMapperException` that names it; `Map` throws `NotSupportedException`. The new `IMapper` members are default interface members.
- `TypeMapInfo.ProjectionParameters` lists the parameters a map's projection needs, by name and type, including those of nested and element maps.
- Source generator diagnostics DM006 to DM009, off until you enable them in `.editorconfig` (`dotnet_diagnostic.DM006.severity = warning`). DM006 reports a non-public property that generated code maps and the runtime mapper ignores. DM007 reports `[MapMember]` onto an `init`-only property. DM008 reports several `[MapMember]` attributes for one member, or source members whose names differ only by case. DM009 reports an unmapped property the destination inherits from a base type.
- The packages ship symbol packages (`.snupkg`) with Source Link.

### Changed

- A source-generated map converts a member between two different enum types by name, as `Map` does, with or without `[NullSubstitute]`; a `[Flags]` value converts by the names of its parts, and a value whose name the destination lacks throws the same `DeltaMapperException`. In 1.3.x such a member stayed unset and DM001 reported it.
- A source-generated map fills a destination member from a flattened chain of source members (`InnerTotal` from `Inner.Total`), as `Map` does, through `internal` links too; a null link gives null, and a non-nullable value member is not set. In 1.3.x such a member stayed unset and DM001 reported it. DM001 no longer reports a member fed by a chain. One difference remains: an `init`-only non-nullable value-type member with a property initializer gets `default` in a generated map when a link is null, where `Map` keeps the initializer's value.
- `MapperConfiguration` has a second `AssertConfigurationIsValid` overload. Code that assigns the method group to `var`, as in `var f = config.AssertConfigurationIsValid;`, no longer compiles (CS8917); declare the delegate type, as in `Action f = config.AssertConfigurationIsValid;`.
- The test suite runs on .NET 11; the packages are unchanged.

## [1.3.4] — 2026-12-14

### Fixed

- `IMapper.Map` lengthens a mapper's route table only when a type pair's slot lies past its end; 1.3.3 doubled the table on every new type pair, so a mapper that maps many pairs could throw an `ArgumentException` or an `OutOfMemoryException`.

## [1.3.3] — 2026-12-14

### Security

- `Map`, `Patch` and generated maps throw a catchable `DeltaMapperException` that names the types involved when a deeply nested object graph would exhaust the thread's stack, instead of terminating the process with a `StackOverflowException`. Update both `DeltaMapper` and `DeltaMapper.SourceGen` and rebuild. See [GHSA-vjmx-h684-v84r](https://github.com/OrodruinLabs/DeltaMapper/security/advisories/GHSA-vjmx-h684-v84r).

### Changed

- `Map` on a runtime profile allocates only the destination objects for a map that never uses its context: a flat map allocates 48 B, a constructor map 40 B and a nested map 120 B, the same as Mapperly in the same runs. A write to the shared read-only context throws a `DeltaMapperException` that names the pair.
- A list or array member whose element type is reached only through that member finds a repeated source element by comparing it with the earlier elements, for lists of up to 16 elements, instead of registering each element for the call; a longer list registers each element as before. The collection benchmark's runtime path allocates 568 B against AutoMapper's 712 B in the same run.
- A self-referencing `List<T>` or `T[]` member, such as a tree of nodes, maps through the same compiled typed loop as other collections. The recursive benchmark's runtime path allocates 10.43 KB against AutoMapper's 10.53 KB in the same run.
- `IMapper.Map<TSource, TDestination>` on a pair served by generated code resolves the pair through a per-pair static slot instead of a dictionary lookup; a dropped mapper and its configuration stay collectable.
- `Patch` allocates less: it reads each destination property through a getter compiled once per type and keeps the values in an array; its entries and the exceptions its getters throw are unchanged.
- `IMapper.Map<TSource, TDestination>` on a pair mapped by a runtime profile finds its compiled map through a per-mapper array indexed by a per-pair number instead of a dictionary lookup; a dropped mapper stays collectable.
- A member declared as an interface remembers the map it chose for each instance type, for as long as the registered generated maps are unchanged; registering or clearing a generated map takes effect on the next call, and middleware still sees the map.
- `Map` and `Patch` onto an existing destination run a map that keeps no state on the shared read-only context, so they allocate less; a map that keeps state, and any call with middleware, run as before. The patch benchmark's runtime path allocates 680 B.
- A generated map copies a `List<T>` or `T[]` member into a `List<T>` or `T[]` through a presized loop; the result for a source list that changes during the copy is the same as in 1.3.2. The collection benchmark's source-generated path allocates 520 B, the same as Mapperly in the same run.
- `Map` and `Patch` of a pair served only by generated code onto an existing destination allocate no mapping context. The patch benchmark's source-generated path allocates 680 B, the same as its runtime path in the same run.
- `Patch` allocates less and runs faster: it keeps the root pair in fields and decides from a member's declared type whether it is a simple value; its entries, their order and their paths are unchanged.
- The hand-written baseline in the benchmark suite copies its lists with a presized loop; the collection and recursive tables in `BENCHMARKS.md` are re-measured.
- A graph that previously fitted only in the last part of the stack (roughly the deepest eighth of what fitted) throws that `DeltaMapperException`; `Patch` may already have written the destination when it throws.
- `Patch` keeps member paths as linked segments, so its memory grows in proportion to a graph's depth; its entries, their order and their paths are unchanged.

## [1.3.2] — 2026-12-14

### Changed

- `IMemberOptions<TSrc>.NullSubstitute` and the generated `[NullSubstitute]` attribute take `object?`, so passing `null` compiles without a nullable warning (CS8625); a null value applies no substitute. A type that implements `IMemberOptions<TSrc>` declares `NullSubstitute(object? value)`.
- DM001 also reports an `init`-only destination member that generated code cannot set: one whose setter it cannot call (`private init`).
- DM001 also reports a destination member that the generated map leaves unmapped when the first source member of that name, in any case, has an incompatible type, or when the first of several `[MapMember]` attributes for it names a missing source member.
- `Patch` compares a set member (`ISet<T>` or `IReadOnlySet<T>`) by membership: an element only in the source is an `Added` entry and one only in the destination a `Removed` entry, both at the set member's path and matched by `Equals`, instead of a `Member.Count` entry when the count changes. A set of a class without an `Equals` override reports each element as `Removed` and `Added`. Set entries share the member's `PropertyName`, so group changes with `GroupBy`, not `ToDictionary`.
- `Patch` compares a queue, stack, linked list, dictionary key or value collection or other `ICollection<T>` member by position at `Member[i]`, as it compares a list, instead of by its properties (`Member.Count`); a collection's own properties are not compared.
- `Patch` compares each element of a list or array as it compares a member, so an array element reports `Member[0][1]` instead of `Member[0].SyncRoot[1]`, and a grown one `Member[0][2]` instead of `Member[0].Length`, `Member[0].LongLength` and `Member[0].SyncRoot[2]`.
- `Patch` reports one `Modified` entry for a member whose value changes to a different kind of collection (a set to a list, or a list to a dictionary or an object); it no longer throws.
- The source generator reuses the mapping sources it generated before when an edit leaves a profile's generated code unchanged.
- `Patch` reads each type's snapshot properties once and reuses them on later calls and at nested levels; its entries are unchanged.
- `Map` builds a constructor or record destination in one compiled delegate and checks constructor recursion only for a destination type that can reach itself.
- `Patch` reports a changed `TimeSpan`, `DateOnly` or `TimeOnly` member, or its nullable form, as one `Modified` entry at the member, as for `DateTime`, instead of one entry for each of its properties (`Duration.Hours`, `Duration.Ticks`).

### Fixed

- `Patch` reports a `Modified` entry when an `Int128`, `UInt128` or `Half` member, or its nullable form, changes; it reported no change before.
- `Patch` and the diff snapshot no longer throw `TargetParameterCountException` on a destination type that declares an indexer; the indexer is not a diff entry.
- A `Dictionary<K, V>` member maps into a `List<TDto>` member element by element when a map from `KeyValuePair<K, V>` to `TDto` is registered, and into a `List<KeyValuePair<K, V>>` member without one, where 1.3.1 threw `No mapping registered from 'Dictionary`2' to 'List`1'` for the member.
- A collection whose destination element is a nullable struct (`List<Pt>` into `PtDto?[]` or `List<PtDto?>`) maps each element through the registered `Pt` to `PtDto` map in `Map`, `ProjectTo` and source-generated maps, and `Map` does the same for the values of a `Dictionary<string, PtDto?>`. A null element of a `Pt?` source gives null.
- A generated map of a collection member whose destination element type has a nullable type argument (`WrapperDto<string?>` for the registered `WrapperDto<string>`) compiles without a nullability warning (CS8619) when the member is itself nullable.
- The source generator maps a member whose `[NullSubstitute]` constant it cannot convert to the member's type (an integer on a `string` member, a string on an enum member, a number outside an enum's range, an array, a `typeof`) as it maps one without the attribute, instead of emitting code that does not compile or throwing.
- A generated map gives null for a destination member whose nested source member is null, as `Map` does, also when a constructor or an initializer sets the member and when mapping onto an existing destination. A non-nullable struct member that is neither `init`-only nor `required` keeps its value.
- `Map<TDestination>(object)`, `Map(object, Type, Type)`, the list overloads and any `Map` call with middleware build the destination of a pair that only generated code serves through its generated factory, as `Map<TSource, TDestination>(source)` does: the `init`-only members are filled, and a struct destination keeps its values.
- `Map` and `Patch` into an existing destination of a pair that only generated code serves build a destination with `init`-only members and no public property whose setter other than `init` is public, internal or protected internal through the generated factory and return the new instance, as they do for a runtime map. Any other destination is filled in place and returned, its `init`-only members left as they were.
- `Map` maps a member declared as an interface (`IAddress Address`), or a `MapFrom` that returns one, through the registered map for the interface, else through the map for the held instance's type or its nearest mapped base class, where it left the destination member unset; an instance with no such map leaves the member unset, and a null value sets the member to null, as for a class-typed member. `AssertConfigurationIsValid` counts such a member as mapped. `ProjectTo` and source-generated maps are unchanged.
- `Map` maps a collection element declared as an interface (`List<IAddress>` into `List<AddressDto>`) by the same rule as an interface member: through the registered map for the interface, else through the map for the held instance's type or its nearest mapped base class, where it threw `No mapping registered`. This applies to list, array and `IEnumerable<T>` members, dictionary values, the root list overloads and `Map<TSource, TDestination>(IEnumerable<TSource>)`. An element whose type has no such map still throws `No mapping registered`. A struct that implements the interface counts as an instance with a map: an interface member that stayed unset now maps, and an element that threw now maps.
- The source generator keeps generated file names and method names unique when type names look alike, such as `Box<int>` and `Box_int_`, `A` and `a`, or profile classes `P` and `p`; a name that several pairs share gets a numeric suffix, and every other name stays as it is.
- The source generator reports DM005 for a destination with no constructor the profile class can call without arguments (one with no parameters, or only optional or `params` ones) or with several that compete for that call, such as a positional record, an abstract class or a class whose parameterless constructor is private, instead of emitting a factory that does not compile.
- The source generator also reports DM005 for a destination whose parameterless constructor is `protected`, and for one with a `required` member that the generated code leaves unset, such as a required field or a required property that is ignored, has no matching source member or has one whose type does not convert, unless that constructor is marked `[SetsRequiredMembers]`; the diagnostic names the members. A destination whose required properties all have a convertible source member still generates, and unless the constructor is marked `[SetsRequiredMembers]` the generated factory sets them in its object initializer; a pair whose required member depends on a pair that gets DM005 gets DM005 too.
- An explicit `CreateMap<B, A>()` takes precedence over the reverse map that `CreateMap<A, B>().ReverseMap()` registers, whatever the profile or call order, so its `ForMember`, `ConstructUsing`, hooks and `MemberList` apply to `Map`, `ProjectTo` and validation. An explicit `IncludeMembers` map that was replaced by a reverse map is now also checked at `Build`.
- `ReverseMap()` registers a reverse map only when its registration is the last one for the pair: a later `CreateMap<A, B>()` that replaces it no longer leaves a `B` to `A` map behind.
- `ProjectTo` applies a `NullSubstitute` whose type is or widens to the destination member, as `Map` does.
- `Map` gives a flattened member with a `NullSubstitute` its source value when the value is present, and the substitute when it is null or when the flattened leaf cannot become the member.
- Generated collection maps compile without nullable warnings (CS8601) with `<Nullable>enable</Nullable>`, and a null source collection still gives a null destination, as `Map` does.
- Generated maps compile without nullable warnings (CS8601, CS8619) with `<Nullable>enable</Nullable>` for a `string?` member into a `string` member, for a collection whose elements differ in nullability (`List<string?>` into `List<string>`), and for a member whose type arguments differ in nullability (`Dictionary<string, string?>` into `Dictionary<string, string>`, `KeyValuePair<string, string?>` into `KeyValuePair<string, string>`); a null value still flows through as `Map` passes it.
- Generated maps compile without a nullable warning (CS8619) for a collection of mapped elements whose destination element type is nullable (`List<NodeDto?>?`), and a null element still stays null, as `Map` does.
- `Map`, `ProjectTo` and `Patch` treat a pair as a collection when both types are an array or implement `IEnumerable<T>` (a `string` is not) and the destination is a single-dimension array or a type a `List<T>` is assignable to. A `List<T>` subclass member (`PersonList : List<Person>`, `PersonBag<TTag> : List<Person>`) maps into a `List<TDto>` member element by element, as the top-level `Map` already does. A type that implements several `IEnumerable<T>` has its one type argument as the element type when it enumerates that argument, and no element type otherwise.
- A member whose destination type is a one-type-argument generic that cannot hold a `List<T>` (`HashSet<T>`, `Collection<T>`, a generic `List<T>` subclass such as `Bag<T> : List<T>`) is no longer a collection pair when the source member is an array or a one-type-argument generic over its element type (`List<T>`, `IReadOnlyList<T>`, `ImmutableArray<T>`): `Map` and `Patch` report that no mapping is registered for the pair instead of an `InvalidCastException`, and `ProjectTo` refuses the member as an unmapped nested pair instead of an unbuildable collection type. A registered map for the pair is used.
- A generated map builds an `IReadOnlyCollection<T>` member element by element from a `List<T>` or array source whose element type has a registered map (for example `List<Person>` into `IReadOnlyCollection<PersonDto>`), as `Map` does.
- A generated map maps a source that implements `IEnumerable<T>` for its own type argument and for another type by its own type argument, as `Map` does.
- `Build` resolves only the last registration of a source and destination pair, so an earlier registration that has no usable constructor no longer makes `Build` throw.
- `Patch` skips a pair of objects already being compared the same way (by properties, by position, by key or by membership) higher up the same path.
- `Patch` reports a changed, added or removed dictionary entry at `Member[key]`, matching keys by `Equals`. An entry value is compared as a member is: an object by its properties (`Member[key].Name`), a list by position (`Member[key][0]`), a dictionary by key (`Member[key][k]`).
- `Patch` compares a multi-dimensional array member element by element at `Member[i,j]`; a member whose dimensions change is one `Modified` entry; one in a list element reads `Member[0][i,j]`.
- `Patch` compares a list of lists or of dictionaries element by element (`Member[0][1]`, `Member[0][key]`).
- A generated map gives the `[NullSubstitute]` value for a null source member whose type differs from its destination's only by nullability (`int?` into `int`, `bool?` into `bool`, a nullable enum into its enum), as `Map` does.
- A generated map builds the destination of a collection member with `ToList()` or `ToArray()`, so `PersonList` into `List<Person>` gives a new list rather than the source instance.
- A generated map reports DM001 for a multi-dimension array copied into or from a different collection type (`int[,]` into `List<int>` or `int[]`, `List<int>` into `int[,]`); `int[,]` into `int[,]` is assigned as is.
- `IncludeMembers` of a nullable struct member (`Body` of type `Name?`) matches the destination against the struct's properties, and the members they flatten to, as for an included class, in `Map`, `ProjectTo` and `AssertConfigurationIsValid`; a destination member named `HasValue` or `Value` no longer binds to the wrapper. `Map` of a null value gives what a null included class gives: a constructor parameter or non-nullable value member keeps its default and any other member is null.
- The generated factory (`Map<Source>To<Destination>`, and `Mapper.Map<TSource, TDestination>` without middleware) fills the `init`-only members of a destination that has an accessible parameterless constructor, through an object initializer (`new Dto { Id = src.Id }`). Nested destinations and collection elements are built by their factories, so their `init`-only members are filled too.
- `Map` with a `NullSubstitute` on a nullable numeric member that widens to its destination (`int?` into `long` or `long?`) gives the source value widened for a non-null source and the substitute widened to the destination type for a null one, for a substitute whose type is or widens to the member's; it no longer throws `InvalidCastException`.
- `Map` and `ProjectTo` give `default` for a non-nullable value member whose `NullSubstitute` value is null, when its source member is null or it has no source member.
- The source generator maps a pair that one profile class declares more than once, and a profile class whose `[GenerateMap]` attributes are spread over several partial declarations.
- The source generator maps one source type to several destination types that share a simple name within one profile class, through `IMapper`.
- A generated map gives the `[NullSubstitute]` value for a null source member that widens to its destination's type (`int?` into `long`), as `Map` does.
- A generated map gives the `[NullSubstitute]` value, as `Map` does, for a string or char constant that holds a control character or a line separator, and for a `float` or `double` constant that is `NaN` or an infinity.
- A generated map writes an integer `[NullSubstitute]` constant with an ASCII minus sign under any culture, including one whose minus sign is another character.
- The source generator reads the element type of a collection member this way: a single-dimension array gives its element type, a one-type-argument generic that enumerates its argument gives that argument, and any other type that implements exactly one `IEnumerable<T>` gives `T`. `ImmutableArray<int>`, `PersonList : List<Person>`, `PersonBag<TTag> : List<Person>` and `Dictionary<K, V>` (element `KeyValuePair<K, V>`) are collections: they map into a `List<T>` or an array member element by element. A `string`, a `Lazy<int>`, a custom `Box<T>` and a type with no single `IEnumerable<T>` have no element type, and such a member mapped into a collection member is reported as unmapped (DM001).
- A generated map gives the `[NullSubstitute]` value for a null source member that widens to its destination's type (`int?` into `long`), for a value whose type is or widens to the destination's; the value is cast to the destination's type.
- `Map` and `ProjectTo` build a non-abstract type that has `init` members and no public constructor (a struct without a declared constructor, or a class whose constructors are all non-public) through its parameterless constructor. `Map` with an existing destination returns a new instance for such a type, as for any constructor-built type.
- A generated map compiles for a `[NullSubstitute]` on a collection member declared as an interface (`IReadOnlyCollection<T>`, `ISet<T>`) or as a custom collection type, and maps the member as it does without a substitute, where it emitted `src.Items ?? value` that does not compile (CS0019).
- A generated map compiles for a `[NullSubstitute]` on a numeric member whose value has a type the member cannot take (`int?` into `int` with `7L`) and maps the member as it does without a substitute, where it emitted code that does not compile (CS0266).
- A `MapFrom` that returns a collection (`IReadOnlyList<Person>`) into a member of another collection type that cannot hold a `List<T>` (`HashSet<PersonDto>`) is a nested pair, as for a member of that type: `Map` reports that no mapping is registered, and `ProjectTo` refuses it when it builds the projection. Both threw `InvalidCastException` before, `ProjectTo` only when the query ran. A return type the member accepts as it is (`HashSet<string>` into `HashSet<string>` or `ISet<string>`) is assigned unchanged.
- `Map` and `ProjectTo` build a non-abstract class whose constructors all have parameters no source member matches, when each of those has a default or is a `params` array (`Dst(int seed = 7)`, `Dst(params int[] values)`), giving the declared default or an empty array; they threw at `Build`. A constructor whose parameters all match still wins, and a parameter without a default that no source member matches still fails `Build`.
- Among constructors that take defaults, the one that uses the most source members wins, then the one with the most parameters, then one without a `params` array; a remaining tie fails `Build` as ambiguous. `MemberMapInfo.HasDefaultValue` is true for a `params` array parameter.
- An optional constructor parameter whose only source is a flattened or included member of an incompatible type takes its default.
- A struct whose constructor takes a parameter from a source member is built through that constructor, and its other parameters take their declared defaults (`readonly record struct P(int Id, string Name = "x")` from a source with `Id` gives `Id` and `Name` "x"). A struct with `init` members whose constructors take no parameter from the source is built default-initialised, as `new S()` builds it.
- `Map` and `ProjectTo` build a type whose constructor has a `params` collection parameter (`params List<int>`, `params IEnumerable<int>`) that no source member feeds, giving a new empty collection for each destination; they threw at `Build`. Such a constructor is used only when no other constructor qualifies, a `params` collection a source member or `ForMember` feeds keeps its value, and a `params` span stays unresolved. `MemberMapInfo.HasDefaultValue` is true for the parameter no source feeds.
- A destination member named for a path through a nullable struct member (`CoreLevel` for a `Core` member of type `Core?` and its `Level`) binds to that path in `Map` and `ProjectTo`, also under an included nullable struct, when it is the only source that feeds the member; it stayed unbound. A null nullable struct on the path, other than the included member itself, gives the member a default: `Map` keeps a destination initializer and `ProjectTo` gives the type's default.
- `Map` gives a `NullSubstitute` member a non-null nested, collection, dictionary, enum or converted value (a registered type converter) mapped to the member's type, where 1.3.1 threw `InvalidCastException`; a value that is already an instance of the member's type is assigned as before, and a null source still gives the substitute.
- `ProjectTo` projects a non-null nested, list, interface-declared list or array source into a `NullSubstitute` member, where 1.3.1 threw `ArgumentException` when the projection was built or `InvalidCastException` when the query ran; a null source gives the substitute, and a source the member's type can hold keeps its instance.
- `Map` and `ProjectTo` convert a non-null source value of a `NullSubstitute` enum member into another enum type by name only for a nullable source enum with a substitute of the member's type, and only when the member is not a non-nullable enum of the source's underlying type; otherwise the value keeps its number, including a non-nullable source of another underlying type. Where 1.3.1 threw `InvalidCastException` in `Map` or `ArgumentException` in `ProjectTo`, they now convert, and every value 1.3.1 gave stays the same. A name the destination enum lacks still throws `DeltaMapperException` in `Map`, and `ProjectTo` gives the member the value it gives without a `NullSubstitute`.
- `Map` maps a settable `Span<T>` property of a constructor-built destination, where 1.3.1 threw `InvalidProgramException`.

---

## [1.3.1] — 2026-12-13

### Added

- The DeltaMapper, DeltaMapper.EFCore and DeltaMapper.OpenTelemetry packages include XML documentation for IntelliSense.

### Changed

- `Map` of a null `int?` into a `long` member gives `default` instead of throwing `NullReferenceException`.
- `ProjectTo` of a null nullable value cast into a non-nullable value type (numeric, enum, `bool`, `char`, `nint`, `nuint`, user operator) gives `default` (a null check in SQL) instead of failing on the null row, as `Map` does for `int?` into `long`.
- `Map` of a null class member into a struct property of a `new()`-built type keeps the member's value instead of throwing `NullReferenceException`.
- The generated map copies a same-type class member that has no declared pair by reference, as `Map` does, and leaves a settable destination member as it is when the source value is null.
- DM001 also reports a destination member, other than an `init`-only one, that the generated map cannot assign (for example `private set`) or whose source getter it cannot call; both failed to compile before. A nested or collection member counts as matched only when its pair is registered in the same profile class.

### Fixed

- `Map` and `Patch` fill a struct destination (a top-level struct, a struct member, `Map(source, existing)`, a positional `record struct`) instead of leaving it at `default`.
- Generated maps assign same-type `Nullable<T>` members and copy `Guid`, `DateTimeOffset`, `TimeSpan` and other struct members.
- Generated maps convert nullable and widening value pairs that have no `[NullSubstitute]` as `Map` does; a null gives `default`.
- A nested struct destination and struct collection elements are filled; generated code for a struct source and a struct list element compiles.
- The generator reads inherited source properties and writes inherited destination properties.
- A write-only derived interface member hides the base getter.
- The source generator's attribute types (`GenerateMapAttribute`, `IgnoreMemberAttribute`, `MapMemberAttribute`, `NullSubstituteAttribute`) carry XML documentation, so a consumer that requires docs on public types no longer gets CS1591 from generated code.
- DM001 and DM004 agree with the generator about members mapped through a pair registered in the same profile class; a nested, collection or array member the generator maps no longer reports a false DM001, and `[MapMember]` onto such a member no longer reports DM004.
- Generated map methods for a generic pair document their types with a valid `cref`, so `DocumentationMode.Diagnose` no longer raises CS1570.
- The source generator names its generated files by the full identity of the profile class and its types, so two pairs in one profile whose source types share a simple name (`NsA.Order` and `NsB.Order`, `Outer<A>.In` and `Outer<B>.In`), and profile classes of one name in different namespaces, generate without a duplicate hint name error. Generated file names change.

## [1.3.0] — 2026-12-13

One resolution of every destination member, done once when the configuration is built, now drives `Map`, `ProjectTo`, `AssertConfigurationIsValid()` and the new `GetTypeMaps()`.

`ProjectTo` keeps 1.2.0's numeric, enum, `bool` and `char` casts for pairs `Map` does not convert, keeps its casts for pairs with no registered map (user-defined operators, downcasts, interface to class), and projects a member covered by `CreateTypeConverter` without the converter (see the EF Core guide).

### Added

- **Records and constructor-only types in `ProjectTo`.** Positional records, records with extra `init` properties, init-only classes and classes with get-only properties set by a constructor all project. Types with a public parameterless constructor project as `new Dto { ... }`, as in 1.2.0; the others carry member information, so EF Core can compose `Where` and `OrderBy` after them (see the EF Core guide for the limits).
- **`MapperConfiguration.GetProjection<TSource, TDestination>()`** and **`GetProjection(Type, Type)`** — the projection expression for a map, built once per pair and cached. Use it with `Queryable.Select`, or compile it.
- **`IMapper.ProjectTo`** — `ProjectTo<TSource, TDestination>(IQueryable<TSource>)`, `ProjectTo<TDestination>(IQueryable)` and `ProjectTo(IQueryable, Type)`. They are default interface members, so an `IMapper` implementation written against 1.2.0 still compiles; calling them on it throws `NotSupportedException`.
- **`IMappingExpression.IncludeMembers(s => s.Body, ...)`** — an included member's properties fill destination members by name, for example a command built from an envelope's `Body`. A member that more than one source could fill (the source's own property, flattening or unflattening, or another included member) stops the configuration from building until `ForMember` states which one is meant, in every `MemberList` mode, so a body can never silently replace an envelope value. A member configured by more than one `ForMember` call on such a map stops the build too. A null included member does not throw: reference and nullable members it would fill become null, and non-nullable value-type properties keep their value.
- **`MemberList.Both`** — checks the destination side and the source side of a map together.
- **Build-time errors for `IncludeMembers` maps.** `Ambiguous source for member ...` and `... is configured by N ForMember calls` are thrown by `MapperConfiguration.Create` (all errors in one `DeltaMapperException`), so a host that never calls `AssertConfigurationIsValid()` still cannot run such a map. Only the last registration of a pair is checked. A configuration held in a static field surfaces the error as a `TypeInitializationException`; the message is in `InnerException`.
- **`MapperConfiguration.GetTypeMaps()`** — a read-only list of every map (`TypeMapInfo`) and how each destination member is bound (`MemberMapInfo`: kind, source path, `MapFrom` lambda, types, whether it has a condition). The kinds are the new public enum `MemberMapKind`.
- **`MemberMapInfo.SourcePaths` and `ReadsWholeSource`** — the source paths a member reads: the bound path, the paths of a `MapFrom` lambda, the flat properties behind an unflattened member and the paths its `Condition` reads, except for an unflattened member, whose `Condition` is not applied. An `Unmapped` member that has a matched source member lists it, because `ProjectTo` reads it (`SourcePath` is unchanged). Each path is the longest chain of member accesses in the lambda, so it can sit above or below the member actually read; the API reference gives the matching rule. `ReadsWholeSource` is true when a `MapFrom` lambda or a `Condition` uses the source object itself, as in `s => Describe(s)`, so a partial `SourcePaths` is not read as "reads only these".
- **`TypeMapInfo.RunsCustomCode`** — true when `BeforeMap`, `AfterMap` or `ConstructUsing` is set. That code can write any member from any source member without showing in `SourcePaths`.
- **`MemberMapInfo.HasDefaultValue`** — true for a constructor parameter declared with a default value, including `= default`.
- **`IMapper.GetProjection<TSource, TDestination>()`** and **`GetProjection(Type, Type)`** — the projection expression, reachable from an `IMapper`. Default interface members, so an `IMapper` implementation written against 1.2.0 still compiles; calling them on it throws `NotSupportedException`.
- **Arrays in projections** — array destination members project with `.Select(...).ToArray()`.

### Changed

| Change | Before (1.2.0) | After (1.3.0) |
|---|---|---|
| `ProjectTo`, enum to a different enum type | numeric conversion (wrong when the two enums number their members differently) | maps by name, as `Map` does. A row holding a source name the destination enum lacks gives null (nullable destination) or a value that is not a member of the destination enum, for that row only. A `[Flags]` pair whose members differ keeps the numeric conversion |
| `ProjectTo`, a nested member or collection element whose types have no registered map | elements left out (null); nested members failed with a raw `InvalidOperationException` | the projection build throws `DeltaMapperException` naming the map, the member and the reason. A nested member whose types have a cast between them (an operator, a downcast) projects with the cast, as in 1.2.0 |
| `ProjectTo`, a dictionary member that needs conversion | left out silently | the projection build throws `DeltaMapperException` naming the member |
| `ProjectTo`, a member covered by `CreateTypeConverter` | the converter was not used; a pair with no other conversion failed with a raw "No coercion operator" error | the converter is still not used: the member projects as the pair would without it (nested map, collection, or any cast the types allow). A pair with none of these throws `DeltaMapperException` naming the converter. `Map` runs the converter |
| `ProjectTo`, a nested class DTO whose source navigation is null | `new Dto(...)` over a null navigation | null-checked: a null navigation gives a null DTO, as `Map` does |
| `ProjectTo`, `Nullable<T>` into `T` | conversion that fails on null | `value ?? default(T)`, as `Map` does (SQL `COALESCE`) |
| `ProjectTo`, unflattened members (`CustomerName` into `Customer.Name`) | silently left out | projected |
| `ProjectTo`, a stored enum value that is not a member of the source enum | numeric conversion | null for a nullable destination enum; otherwise a value that is not a member of the destination enum (-1 when signed and unused, else the highest unused value), so `Enum.IsDefined` and exhaustive `switch`es catch it |
| Constructor choice for `Map` | a constructor was usable only when every parameter had a same-named source property or a `ForMember` | the largest public constructor whose parameters all resolve, counting flattening, nested maps and conversions; a larger constructor may now be chosen |
| Type converter ranking | on settable properties, a converter for a collection or class pair was unreachable | an exact-pair `CreateTypeConverter` now ranks above dictionary, collection and nested-map handling for every destination style, as constructor parameters already did |
| `Condition` on a flattened member | silently ignored | honoured, as it already was for name-matched members |
| A `CreateTypeConverter` for a pair that can be assigned as is (`T` onto `T`) or widened numerically (`int` onto `long`), on a constructor parameter | the converter ran | the value is assigned or widened, as on settable properties: such a pair never uses a converter |
| An `init` member of a class type with no registered map | validation reported it unmapped and `Map` left it null | treated like a settable member: validation does not report it, and `Map` now throws `No mapping registered` |
| Source types that are interfaces | properties inherited from a base interface were not seen, so the members they match were unmapped | they are the source's own members, for matching, flattening, `IncludeMembers` precedence and validation. `AssertConfigurationIsValid()` with `MemberList.Source` or `Both` can newly report them, and `Map` can throw `No mapping registered` for a class-typed member they now match. The source generator and its DM001, DM003 and DM004 analyzer read base-interface properties the same way |
| `MemberList.Source` tracking of `MapFrom` | the root of each member chain, from simple expression shapes only | the longest chain of member accesses in the expression, through any expression shape: `s => s.Body.PersonId` consumes `Body.PersonId`, and a source member counts as consumed when a path equals it, starts with it, or is a prefix of it |
| `MemberList.Source`, a property read only by a `Condition` | reported as unconsumed | counted as consumed |
| `MemberList.Source`, unflattening into a nested member of an incompatible type (`CustomerAge` as `string` into `Customer.Age` as `int`) | counted as consumed | reported as an unconsumed source property |
| Mapping errors for a dictionary entry or an enum value that cannot be mapped | the message included the dictionary key or the enum value | the message names the member and the types and leaves the data out (`Cannot map a value of member 'Status'. No matching name found from 'A' to 'B'.`) |
| `IMapper.ProjectTo` and `IMapper.GetProjection` | not members of `IMapper` | instance members. An extension method on `IMapper` with the same signature is no longer called after you recompile, because the instance member takes precedence |
| Telemetry on a failed map (`DeltaMapper.OpenTelemetry`) | the span status description and the `exception.message` of the exception event carried the message of any exception | the status description is the exception's type name, and `exception.message` is exported only for a `DeltaMapperException`, because the message of another exception can carry the value being mapped |
| `DeltaMapper.EFCore` | carried its own projection builder | `ProjectTo` keeps its signatures and forwards to the core projection |
| `DeltaMapper.SourceGen` compiler requirement | built against Roslyn 4.14 | built against Roslyn 4.8, so it needs Roslyn 4.8 or later (.NET SDK 8.0.100, Visual Studio 2022 17.8) |
| Package dependency minimums (net8.0 / net9.0 / net10.0) | `Microsoft.Extensions.DependencyInjection.Abstractions` 8.0.2 / 9.0.14 / 10.0.5; `Microsoft.EntityFrameworkCore` (DeltaMapper.EFCore) 8.0.25 / 9.0.14 / 10.0.5 | 8.0.0 / 9.0.0 / 10.0.0; 8.0.10 / 9.0.0 / 10.0.0 |

### Fixed

- **`Map` into constructor types.** Constructor parameters and `init`-only properties now get flattening, nested maps, dictionaries, numeric widening and type converters, as settable properties do. Classes with get-only properties set by a constructor now map; 1.2.0 threw.
- **Benchmarks.** The benchmark suite runs again, and the source-generated nested and collection scenarios now map every member. Numbers in `BENCHMARKS.md` are re-measured.
- `PackageReleaseNotes` in the package metadata still described v1.0.0.
- **`Patch` on records and other types built through a constructor.** 1.2.0 reported no changes and returned the destination unchanged. `Patch` now compares the destination passed in with the new instance and returns the new instance in `Result`.
- **A cycle into types built through a constructor** (records that reference each other) threw an `ArgumentException` about a type conversion; it now throws `DeltaMapperException` explaining the cycle and how to break it.
- **Documentation.** The OpenTelemetry guide has performance notes, and the migration guide's AutoMapper API references are updated.

---

## [1.2.0] — 2026-04-06

### Added

- **`[IgnoreMember]` attribute** (`DeltaMapper.SourceGen`) — exclude a destination member from a source-generated map without a runtime Profile. Applied directly to the `partial` profile class alongside `[GenerateMap]`. (FEAT-017)
- **`[MapMember]` attribute** (`DeltaMapper.SourceGen`) — rename mapping: declare that a source member maps to a differently named destination member at compile time. (FEAT-017)
- **`[NullSubstitute]` attribute** (`DeltaMapper.SourceGen`) — specify a substitute value to use when the source member is null, expressed at the attribute level for source-gen maps. (FEAT-017)
- **DM003 diagnostic** (Warning) — emitted when an attribute references a property name that does not exist on the declared source or destination type. (FEAT-017)
- **DM004 diagnostic** (Warning) — emitted when `[MapMember]` source and destination property types are incompatible. (FEAT-017)

### Notes

All three attributes accept explicit `(Type sourceType, Type destinationType, ...)` parameters, enabling a single `partial` class to carry attribute-based customizations for multiple type pairs without ambiguity.

```csharp
[GenerateMap(typeof(User), typeof(UserDto))]
[IgnoreMember(typeof(User), typeof(UserDto), nameof(UserDto.InternalId))]
[MapMember(typeof(User), typeof(UserDto), nameof(UserDto.FullName), nameof(User.Name))]
[NullSubstitute(typeof(User), typeof(UserDto), nameof(UserDto.DisplayName), "Anonymous")]
public partial class UserMappingProfile { }
```

---

## [1.1.0] — 2026-04-06

### Added

- **`ProjectTo<TDst>()` IQueryable projection** (`DeltaMapper.EFCore`) — translates profile mapping configurations into `Expression<Func<TSrc, TDst>>` trees that EF Core converts to SQL. Supports convention matching, `ForMember`/`MapFrom`, `Ignore`, `NullSubstitute` (null-coalesce), flattening, nested objects, and collection navigations (`.Select().ToList()`). (FEAT-016)
- `QueryableExtensions.ProjectTo<TSrc, TDst>(IQueryable<TSrc>, MapperConfiguration)` — strongly-typed overload
- `QueryableExtensions.ProjectTo<TDst>(IQueryable, MapperConfiguration)` — non-generic source overload for untyped `IQueryable`

### Notes

`BeforeMap`, `AfterMap`, `ConstructUsing`, and `Condition` are not supported in projection context and throw `DeltaMapperException` when encountered during expression tree building.

---

## [1.0.0] — 2026-04-02

First stable release of DeltaMapper — a fast, diff-aware .NET object mapper.

### Highlights

- **Expression-compiled mapping** — delegates compiled at startup, zero reflection at map time
- **MappingDiff\<T\> and Patch** — map AND return structured change sets in one call
- **Source generator** — `[GenerateMap]` emits compile-time mapping code at ~7 ns per call
- **Fluent profile API** — `CreateMap`, `ForMember`, `Ignore`, `NullSubstitute`, `BeforeMap`, `AfterMap`, `ReverseMap`, `ConstructUsing`, `Condition`
- **Convention matching** — case-insensitive names, numeric widening, collections, recursive types
- **Flattening / unflattening** — automatic nested-to-flat and flat-to-nested by convention
- **Records and init-only properties** — automatic constructor injection
- **Assembly scanning** — bulk profile registration from assemblies
- **Type converters** — global reusable type pair conversions
- **Non-generic `Map(object, object)` overloads** — runtime type resolution
- **`AssertConfigurationIsValid()`** — fail-fast configuration validation
- **`MemberList` validation modes** — Destination, Source, or None per type map
- **Multi-target** — .NET 8, .NET 9, and .NET 10
- **EF Core integration** — proxy detection, lazy-loading safety (`DeltaMapper.EFCore`)
- **OpenTelemetry tracing** — Activity spans with zero-overhead fast path (`DeltaMapper.OpenTelemetry`)
- **DI support** — `AddDeltaMapper()` for ASP.NET Core / Generic Host

### Packages

| Package | Description |
|---------|-------------|
| `DeltaMapper` | Core runtime — profiles, configuration, mapping engine |
| `DeltaMapper.SourceGen` | Roslyn incremental source generator with DM001/DM002 diagnostics |
| `DeltaMapper.EFCore` | EF Core proxy-aware middleware |
| `DeltaMapper.OpenTelemetry` | OpenTelemetry Activity span tracing |

See individual RC entries below for detailed per-release changes (rc.1 through rc.8).

---

## [1.0.0-rc.8] — 2026-03-23

### Fixed
- **Collection mapping in ForMember/MapFrom and init-only convention paths** — `List<TSrc>` → `IReadOnlyList<TDto>` (and other collection interface destinations) now correctly maps each element through the registered type map instead of throwing `DeltaMapperException`. Affects records with `{ get; init; }` properties and any explicit `.ForMember(d => d.Items, o => o.MapFrom(s => s.Items))` where source and destination element types differ.
- Extracted shared `MapCollection` helper — eliminates duplicated collection iteration logic across 5 code paths (`CompileTypeMap` convention, `CompileTypeMap` ForMember, `CompileConstructorMap` ctor params, `CompileConstructorMap` init-only ForMember, and init-only convention).

### Improved
- Pre-sized intermediate collection in `MapCollection` when source implements `ICollection` — avoids list resizing for known-count collections.

---

## [1.0.0-rc.7] — 2026-03-21

### Added
- `MemberList` enum (`Destination`, `Source`, `None`) for per-map validation control
- `CreateMap<TSrc, TDst>(MemberList)` overload on `Profile`
- Source member consumption tracking for `MemberList.Source` validation

---

## [1.0.0-rc.6] — 2026-03-21

### Added
- `IMapper.Map(object source, object destination)` — non-generic map-into-existing overload
- `IMapper.Map<TDest>(object source, TDest destination)` — semi-generic map-into-existing overload
- `MapperConfiguration.AssertConfigurationIsValid()` — runtime configuration validation

---

## [1.0.0-rc.5] — 2026-03-20

### Changed
- **BREAKING:** Consolidated consumer-facing types into root `DeltaMapper` namespace
  - `IMapper`, `Profile`, `MapperConfiguration` — previously in `DeltaMapper.Abstractions` / `DeltaMapper.Configuration`
  - `MappingDiff<T>`, `PropertyChange`, `ChangeKind` — previously in `DeltaMapper.Diff`
  - `DeltaMapperException` — previously in `DeltaMapper.Exceptions`
  - `AddDeltaMapper()` — previously in `DeltaMapper.Extensions`
- Migration: replace all old `using` statements with single `using DeltaMapper;`

---

## [1.0.0-rc.4] — 2026-03-20

### Added
- Multi-target support for .NET 8, .NET 9, and .NET 10 across all packages
- `Directory.Build.props` for centralized build configuration
- CI test matrix running full test suite on all three TFMs

### Changed
- Minimum supported framework lowered from .NET 10 to .NET 8 LTS
- Conditional Microsoft.Extensions and EntityFrameworkCore package versions per TFM
- GitHub Actions workflows install .NET 8, 9, and 10 SDKs

---

## [1.0.0-rc.3] - 2026-03-20

### Fixed

- **Nested MapFrom resolution in `CompileConstructorMap`** — DTOs with `{ get; init; }` properties route through `CompileConstructorMap` which was missing the recursive type map check. `ForMember(d => d.Brand, o => o.MapFrom(s => s.InstrumentBrand))` now correctly applies the registered `InstrumentBrand → BasicEntityDto` map instead of throwing `ArgumentException`.
- Extracted `NeedsRecursiveMapping()` shared helper — eliminates 3 inline copies of the same check across `CompileTypeMap` and `CompileConstructorMap`.

---

## [1.0.0-rc.2] - 2026-03-20

Migration friction release. Closes the top friction points discovered during a real-world migration to DeltaMapper.

### Breaking Changes

- **`MappingProfile` renamed to `Profile`** — shorter base class name eliminates "class has same name as base class" static analysis warning. Update: `: MappingProfile` → `: Profile`
- **`MapList` removed** — superseded by `Map<S,D>(IEnumerable<S>)` collection overload. Update: `mapper.MapList<S,D>(list)` → `mapper.Map<S,D>(list)`

### Added

- **`Map<S,D>(IEnumerable<S>)`** — collection mapping overload returning `List<D>`
- **`ConstructUsing(Func<TSrc, TDst>)`** — custom factory construction for DDD entities with private constructors and static factory methods
- **Nested type resolution in `MapFrom`** — `ForMember(d => d.Nav, o => o.MapFrom(s => s.Nav))` now auto-resolves registered type maps instead of assigning raw source type
- **`Nullable<T>` → `T` auto-coercion** — assigns `default(T)` instead of skipping (e.g., `Guid?` → `Guid.Empty`)
- **Smart single-generic collection mapping** — `mapper.Map<IEnumerable<Dest>>(list)` auto-detects collection intent and routes to element-wise mapping
- **`AddProfilesFromAssembly(assembly, includeReferencedAssemblies: true)`** — opt-in scanning of referenced assemblies for Profile subclasses

### Fixed

- Circular reference cache now keys on `(source, destType)` instead of just source — fixes incorrect cache hits when same source maps to different destination types
- `ConstructUsing` preserves convention mapping — factory creates the object, then convention + ForMember mappings run on top
- Null factory guard scoped to `ConstructUsing` path only
- `IsAssignableFrom` check on nested `MapFrom` resolution prevents unnecessary recursive mapping for derived types

---

## [1.0.0-rc.1] - 2026-03-19

First release candidate. Consolidates all features from 0.1.0-alpha and 0.2.0-alpha.

### Core

- `MapperConfiguration.Create()` — static factory; compiles all maps at startup into a `FrozenDictionary`
- `IMapper` with `Map<T>()`, `Map<TSrc, TDst>()`, `Map<>(IEnumerable)`, and non-generic overloads
- Fluent profile API — `CreateMap`, `ForMember`, `Ignore`, `NullSubstitute`, `BeforeMap`, `AfterMap`, `ReverseMap`
- Convention matching — case-insensitive property name matching, numeric widening, collection mapping, recursive complex types
- Records and init-only properties — automatic constructor injection
- Circular reference detection via `ReferenceEqualityComparer`
- Middleware pipeline with zero overhead when no middleware is registered
- `AddDeltaMapper()` DI extension for ASP.NET Core / Generic Host
- `DeltaMapperException` with actionable error messages

### Flattening and Unflattening

- Automatic flattening of nested properties by convention (`Order.Customer.Name` → `CustomerName`)
- Automatic unflattening to rebuild nested objects from flat sources
- Multi-level chains, null-safe access, round-trip support
- Compiled expression delegates — no reflection overhead at map time

### Assembly Scanning

- `AddProfilesFromAssembly(Assembly)` and `AddProfilesFromAssemblyContaining<T>()` for bulk profile registration
- Abstract profiles, generic definitions, and missing parameterless constructors are silently skipped

### Type Converters

- `CreateTypeConverter<TSource, TDest>(Func<TSource, TDest>)` — global type pair conversion across all maps
- Null-safe: converter is not invoked for null source values

### Conditional Mapping

- `.Condition(Expression<Func<TSrc, bool>>)` — skip a property mapping when the predicate returns false
- Works with `MapFrom` and `NullSubstitute`. Combining with `Ignore` throws `InvalidOperationException` at configuration time

### MappingDiff and Patch

- `MappingDiff<T>` — structured change set with `Result`, `HasChanges`, and `Changes`
- `Patch<TSrc, TDst>()` — map onto existing instance and return per-property changes
- `PropertyChange` record with dot-notation paths for nested changes

### Source Generator (`DeltaMapper.SourceGen`)

- `[GenerateMap]` attribute for compile-time mapping code generation
- Zero-reflection direct-call methods at ~7 ns
- `GeneratedMapRegistry` with `[ModuleInitializer]` auto-registration
- `DM001` and `DM002` analyzer diagnostics

### EF Core (`DeltaMapper.EFCore`)

- `EFCoreProxyMiddleware` — detects Castle.Core dynamic proxies and skips unloaded navigation properties
- `AddEFCoreSupport()` extension method

### OpenTelemetry (`DeltaMapper.OpenTelemetry`)

- `TracingMiddleware` — `Activity` spans with source/destination type tags
- `AddMapperTracing()` extension method with `HasListeners()` fast path

### Performance

- Compiled expression delegates replace `PropertyInfo.GetValue/SetValue` reflection
- Compiled `Expression.New()` factory replaces `Activator.CreateInstance`
- Lazy `MapperContext` — no `Dictionary` allocation for flat mappings
- Pipeline closure skipped when no middleware registered
- Object initializer pattern in source-gen factory methods
- Cached fast-path routing per type pair

### Fixed

- Assembly scanning now skips open generic profile types, preventing a false-positive `MissingMethodException` on registration
- Flattening: skip properties with incompatible leaf types instead of runtime `InvalidCastException`
- Flattening: allow `Nullable<T>` ↔ `T` assignments for value types
- EF Core proxy middleware: implemented actual collection navigation skipping (was a no-op stub)
- Build() validation: throws `DeltaMapperException` when no type maps are registered (fail-fast)

### Infrastructure

- GitHub Actions CI (build + test on PRs and pushes to main)
- On-demand benchmark workflow via `workflow_dispatch`
- BenchmarkDotNet suite comparing against Mapperly, AutoMapper, and hand-written code

---

## [0.2.0-alpha] - 2026-03-19

### Added

#### Flattening

- Automatic flattening of nested properties by convention — `Order.Customer.Name` maps to destination property `CustomerName` with no configuration required
- Multi-level chains are supported: `Order.Customer.Address.Zip` → `CustomerAddressZip`
- Null-safe access throughout the flattened chain — a null intermediate object returns null rather than throwing
- Flattened path getters are compiled into expression delegates at build time; no reflection overhead at map time

#### Unflattening

- Automatic reverse of flattening — flat source properties (`CustomerName`, `CustomerEmail`) are grouped into a nested destination object (`Customer.Name`, `Customer.Email`) by convention, using the destination property name as the prefix to match
- Triggered automatically when the destination exposes a complex-type property and the source has flat properties whose names start with that property name
- Works alongside regular convention mapping on the same type map
- Round-trip support: flatten a nested object to a flat DTO and unflatten back to recover the original structure

#### Assembly Scanning

- `cfg.AddProfilesFromAssembly(Assembly assembly)` — scans an assembly for all concrete `MappingProfile` subclasses that have parameterless constructors and registers them automatically
- `cfg.AddProfilesFromAssemblyContaining<T>()` — convenience overload that resolves the assembly from `typeof(T).Assembly`
- Abstract profiles, generic profile definitions, and profiles without a parameterless constructor are silently skipped during scanning
- Compatible with explicit `AddProfile<T>()` — both can be used together in the same configuration block

#### Type Converters

- `cfg.CreateTypeConverter<TSource, TDest>(Func<TSource, TDest> converter)` — registers a global type converter that is applied across all maps whenever a source property of type `TSource` maps to a destination property of type `TDest`
- Multiple converters for different type pairs can be registered in one configuration; all apply independently
- Convention direct-assign path is unchanged for same-type properties — converters only activate when the source and destination types differ
- Null source values are handled safely: the converter delegate is not invoked and the destination receives null/default

### Fixed

- Assembly scanning now skips open generic profile types, preventing a false-positive `MissingMethodException` on registration
- Flattening: skip properties with incompatible leaf types instead of runtime `InvalidCastException`
- Flattening: allow `Nullable<T>` ↔ `T` assignments for value types
- EF Core proxy middleware: implemented actual collection navigation skipping (was a no-op stub)
- Build() validation: throws `DeltaMapperException` when no type maps are registered (fail-fast)

---

## [0.1.0-alpha] - 2026-03-18

Initial release.

### Core

- `MapperConfiguration.Create()` — static factory; compiles all maps at startup into a `FrozenDictionary`
- `IMapper` with `Map<T>()`, `Map<TSrc, TDst>()`, `Map<>(IEnumerable)`, and non-generic overloads
- Fluent profile API — `CreateMap`, `ForMember`, `Ignore`, `NullSubstitute`, `BeforeMap`, `AfterMap`, `ReverseMap`
- Convention matching — case-insensitive property name matching, numeric widening, collection mapping, recursive complex types
- Records and init-only properties — automatic constructor injection
- Circular reference detection via `ReferenceEqualityComparer`
- Middleware pipeline with zero overhead when no middleware is registered
- `AddDeltaMapper()` DI extension for ASP.NET Core / Generic Host
- `DeltaMapperException` with actionable error messages

### MappingDiff

- `MappingDiff<T>` — structured change set with `Result`, `HasChanges`, and `Changes`
- `Patch<TSrc, TDst>()` — map onto existing instance and return per-property changes
- `PropertyChange` record with `PropertyName`, `From`, `To`, `ChangeKind`
- Dot-notation paths for nested changes, index-based collection tracking

### Source Generator (`DeltaMapper.SourceGen`)

- `[GenerateMap]` attribute for compile-time mapping code generation
- Zero-reflection direct-call methods (`Profile.MapXToY()`) at ~7 ns
- `GeneratedMapRegistry` with `[ModuleInitializer]` auto-registration
- Fast-path bypass in `IMapper.Map<>()` when no middleware/profile override
- `DM001` (unmapped destination property) and `DM002` (unresolvable type) diagnostics

### EF Core (`DeltaMapper.EFCore`)

- `EFCoreProxyMiddleware` — detects Castle.Core dynamic proxies
- `AddEFCoreSupport()` extension method

### OpenTelemetry (`DeltaMapper.OpenTelemetry`)

- `TracingMiddleware` — `Activity` spans with `mapper.source_type` and `mapper.dest_type` tags
- `AddMapperTracing()` extension method
- `HasListeners()` fast path — zero allocation when no listener attached

### Performance

- Compiled expression delegates replace `PropertyInfo.GetValue/SetValue` reflection
- Compiled `Expression.New()` factory replaces `Activator.CreateInstance`
- Lazy `MapperContext` — no `Dictionary` allocation for flat mappings
- Pipeline closure skipped when no middleware registered
- Object initializer pattern in source-gen factory methods
- Cached fast-path routing per type pair

### Infrastructure

- GitHub Actions CI (build + test on PRs and pushes to main)
- On-demand benchmark workflow via `workflow_dispatch`
- BenchmarkDotNet suite comparing against Mapperly, AutoMapper, and hand-written code

[Unreleased]: https://github.com/OrodruinLabs/DeltaMapper/compare/v1.6.0...HEAD
[1.6.0]: https://github.com/OrodruinLabs/DeltaMapper/compare/v1.5.0...v1.6.0
[1.5.0]: https://github.com/OrodruinLabs/DeltaMapper/compare/v1.4.0...v1.5.0
[1.4.0]: https://github.com/OrodruinLabs/DeltaMapper/compare/v1.3.4...v1.4.0
[1.3.4]: https://github.com/OrodruinLabs/DeltaMapper/compare/v1.3.3...v1.3.4
[1.3.3]: https://github.com/OrodruinLabs/DeltaMapper/compare/v1.3.2...v1.3.3
[1.3.2]: https://github.com/OrodruinLabs/DeltaMapper/compare/v1.3.1...v1.3.2
[1.3.1]: https://github.com/OrodruinLabs/DeltaMapper/compare/v1.3.0...v1.3.1
[1.3.0]: https://github.com/OrodruinLabs/DeltaMapper/compare/v1.2.0...v1.3.0
[1.2.0]: https://github.com/OrodruinLabs/DeltaMapper/compare/v1.1.0...v1.2.0
[1.1.0]: https://github.com/OrodruinLabs/DeltaMapper/compare/v1.0.0...v1.1.0
[1.0.0]: https://github.com/OrodruinLabs/DeltaMapper/compare/v1.0.0-rc.8...v1.0.0
[1.0.0-rc.8]: https://github.com/OrodruinLabs/DeltaMapper/compare/v1.0.0-rc.7...v1.0.0-rc.8
[1.0.0-rc.7]: https://github.com/OrodruinLabs/DeltaMapper/compare/v1.0.0-rc.6...v1.0.0-rc.7
[1.0.0-rc.6]: https://github.com/OrodruinLabs/DeltaMapper/compare/v1.0.0-rc.5...v1.0.0-rc.6
[1.0.0-rc.5]: https://github.com/OrodruinLabs/DeltaMapper/compare/v1.0.0-rc.4...v1.0.0-rc.5
[1.0.0-rc.4]: https://github.com/OrodruinLabs/DeltaMapper/compare/v1.0.0-rc.3...v1.0.0-rc.4
[1.0.0-rc.3]: https://github.com/OrodruinLabs/DeltaMapper/compare/v1.0.0-rc.2...v1.0.0-rc.3
[1.0.0-rc.2]: https://github.com/OrodruinLabs/DeltaMapper/compare/v1.0.0-rc.1...v1.0.0-rc.2
[1.0.0-rc.1]: https://github.com/OrodruinLabs/DeltaMapper/compare/v0.2.0-alpha...v1.0.0-rc.1
[0.2.0-alpha]: https://github.com/OrodruinLabs/DeltaMapper/compare/v0.1.0-alpha...v0.2.0-alpha
[0.1.0-alpha]: https://github.com/OrodruinLabs/DeltaMapper/releases/tag/v0.1.0-alpha
