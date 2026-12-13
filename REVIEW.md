# Review guide

How a reviewer reads a branch here. The rules live in `CLAUDE.md`; this file says what to weigh and how to report it.

## Order

1. **Correctness first.** Does the change do what its brief says, edge cases included? Trace each path by reading it.
   The source-generated and runtime paths must agree, and every target framework must build.
2. **Weakened checks.** CLAUDE.md rule 4. A deleted, skipped or loosened test, analyzer rule, warning level, CI step or
   hook is a blocker.
3. **Clean code and SOLID.** CLAUDE.md rule 3. These findings are must-fix, never nits.
4. **Tests.** CLAUDE.md rule 2. Each test guards behaviour that could break, and failed before the change.
5. **Public text.** CLAUDE.md rule 6. A claim anyone could call false, or a self-critical line, is a finding.
6. **Scope.** Every changed file is one the brief allows.

## Proof

A must-fix or blocker names the file and line and gives the input, call or sequence that fails, with what happens and
what should. If you cannot produce it, say it is unconfirmed and grade it a nit at most. Run a filtered
`dotnet test` to confirm; nothing heavier.

## Grades

- **blocker:** a correctness, security or data defect, a weakened check, missing tests for real logic, a broken contract.
- **must-fix:** a clean-code, SOLID or meaningful-tests finding, or public text that breaks rule 6.
- **nit:** wording or taste, or a suspicion you could not prove.

## Skip

Formatting, naming style and comment style that the analyzers, `dotnet format` and `agent-comment-lint` already judge.
Do not restate what the diff does, and do not add praise or a verdict line.

## Report

One numbered finding per problem: grade, `file:line`, what is wrong, the proof, the smallest fix. A reviewer writes only
its findings file; it never edits, commits or pushes product files.
