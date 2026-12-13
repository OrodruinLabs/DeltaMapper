# DeltaMapper.SourceGen

The Roslyn incremental generator and analyzers behind `[GenerateMap]`. Read the root `CLAUDE.md` first.

- **Target is `netstandard2.0`** (the compiler loads it), with `EnforceExtendedAnalyzerRules` on. Use only
  netstandard2.0 APIs; no modern BCL, no `System.Text.Json`, no reflection over user types. `LangVersion latest` is
  fine for syntax, but not for APIs the target lacks.
- **Ships as an analyzer:** the built dll is packed under `analyzers/dotnet/cs`, and it references
  `Microsoft.CodeAnalysis.CSharp` with `PrivateAssets="all"`. Do not add a runtime dependency; anything the generator
  needs at run time is emitted as source (see `AttributeSources/` and `GenerateMapAttributeSource.cs`).
- **Output is source text:** escape identifiers and string literals, emit deterministic output (stable ordering, no
  timestamps), and report a diagnostic (the DM001 to DM005 family, in `Diagnostics/`) rather than emit broken code.
  A new diagnostic needs an id, a test that triggers it, and a line in `docs/source-generator.md`.
- **Generated code must behave like the runtime path** in `DeltaMapper.Core`. Change one and the other together, with a
  test in `tests/DeltaMapper.SourceGen.Tests` that compiles the sample and checks the result.
- **Incremental means cheap:** keep pipeline models small, value-equatable and free of `ISymbol` or `SyntaxNode`
  references, so unchanged input does not regenerate.
- `InternalsVisibleTo` exposes internals to `DeltaMapper.SourceGen.Tests` only.
- Target one project and one framework while you work:
  `dotnet test tests/DeltaMapper.SourceGen.Tests -c Release -f net10.0 --filter <expression>`.
- The net8.0 test target runs on Roslyn 4.8, the generator's floor. Run `-f net8.0` before landing a change to emitted code.
