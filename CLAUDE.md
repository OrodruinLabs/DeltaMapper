# DeltaMapper

A diff-aware object mapper for .NET: expression-compiled mapping delegates, a `FrozenDictionary` registry,
fluent profiles, `MappingDiff<T>` and patching, middleware, and an optional Roslyn source generator. Public library
(MIT) on NuGet; GitHub: OrodruinLabs/DeltaMapper.

## Layout

- `src/DeltaMapper.Core` - the `DeltaMapper` package: configuration, profiles, runtime mapping, diff, middleware, DI.
  Targets net8.0, net9.0, net10.0.
- `src/DeltaMapper.SourceGen` - Roslyn generator and DM analyzers (`netstandard2.0`; see its `CLAUDE.md`).
- `src/DeltaMapper.EFCore` - EF Core proxy detection. Targets net8.0, net9.0, net10.0.
- `src/DeltaMapper.OpenTelemetry` - `Activity` spans. Targets net8.0, net9.0, net10.0.
- `tests/` - `UnitTests`, `IntegrationTests`, `SourceGen.Tests`, `TestFixtures` (shared), `Benchmarks` (BenchmarkDotNet).
- `docs/` guides, `README.md`, `NUGET_README.md`, `CHANGELOG.md`, `BENCHMARKS.md`. `Directory.Build.props` sets
  nullable, implicit usings and `LangVersion latest` for every project. All four packages share one `<Version>`.

## Commands

```sh
dotnet restore
dotnet build -c Release --no-restore
dotnet test tests/<Project> -c Release -f net10.0 --filter "<expression>"   # targeted, while you work
uvx --from agent-comment-lint==1.8.0 agent-comment-lint --all   # comment lint; judges every covered file in the working tree
dotnet restore && dotnet build -c Release --no-restore && dotnet test -c Release --no-build   # full verify (landing CI), then the comment lint
```

Turn on the hooks once per clone: `git config core.hooksPath .githooks`.

## Rules

1. **TDD:** write the failing test first and watch it fail.
2. **Only meaningful tests:** each guards behaviour that could realistically break; none restates the code, asserts a
   constant or tests the framework.
3. **Clean code and SOLID:** one copy of each rule, no god classes or methods, no magic numbers, honest names, no dead
   code, no `!` papering over a real null. The simplest thing that works.
4. **Never weaken a check:** do not delete or skip a test, loosen an analyzer rule or warning level, or edit CI to get
   green. A reviewer treats that as a blocker.
5. **Versions:** the latest stable release, pinned exactly; no preview tools.
6. **Public text** (README, NUGET_README, BENCHMARKS.md, CHANGELOG, docs, package descriptions) makes no claim anyone
   could call false and no self-critical statement. Headline benchmark tables show only the source-generated path,
   labelled as such. A new public number comes from a re-run, with its environment block.
7. **Public API** has XML doc comments; CHANGELOG entries use Keep a Changelog and the present tense.
8. **Comments** pass `agent-comment-lint`. XML docs are one line each: `/// <summary>...</summary>` (about 90 characters
   of prose; the line cap is 120), one-line `<param>`, `<typeparam>`, `<returns>`, `<exception>`, `<value>`, at most one
   one-line `<remarks>` per member, and `<inheritdoc/>` on implementations. Longer text and examples go to `docs/*.md`.
   **Loophole ban (a reviewer treats it as a blocker):** no stacked one-line `<para>` lines, no repeated `<remarks>`
   tags, no bare prose line under the summary, no multi-line `<remarks>`, `<example>` or `<code>`.

## Landing work

- Work on a branch in its own worktree and push that branch. **No pull requests.**
- Work lands on `main` only through the coordinator's `land.sh`: it pushes the squashed commit to `land/<branch>` so
  CI runs once (`.github/workflows/ci.yml`), then fast-forwards `main` only if CI passed at that exact SHA. Main's
  ruleset requires the `build-and-test` check.
- Never push to `main` or `land/*` yourself (`.githooks/pre-push` refuses it). Never `git stash`.
- A lane may push `HEAD:check/<branch>` to run the full verify on hosted runners; `land/**` and main stay the coordinator's.
- NuGet publishing happens only through `publish.yml`, when the owner publishes a GitHub release. Never run
  `dotnet nuget push`, never create a release.

## Agents

`.claude/agents/`: `dotnet-engineer`, `devops-engineer`, `docs-writer` (builders); `architect`, `reviewer`,
`security-auditor`, `researcher` (read-only). `.claude/agents/generated/` is git-ignored; leave it alone.
