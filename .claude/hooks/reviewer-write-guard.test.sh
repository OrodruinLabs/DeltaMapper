#!/bin/bash
# Feeds the reviewer write guard the JSON Claude Code sends: findings and temp writes pass; repo writes are refused.
guard="$(dirname "$0")/reviewer-write-guard.sh"
findings="$HOME/.claude/proj-coord/DeltaMapper/reviews/66.md"
repo="/Users/someone/DeltaMapper-w/topic"
failures=0

check() { # <case> <expected exit> <tool> <field> <value>
  jq -n --arg tool "$3" --arg field "$4" --arg value "$5" \
    '{tool_name: $tool, tool_input: {($field): $value}}' | bash "$guard" >/dev/null 2>&1
  status=$?
  if [ "$status" -ne "$2" ]; then
    echo "reviewer-write-guard test: $1: exit $status, expected $2" >&2
    failures=$((failures + 1))
  fi
}

check "Write to the findings file" 0 Write file_path "$findings"
check "Write to /tmp" 0 Write file_path "/tmp/notes.md"
check "Write to /private/tmp" 0 Write file_path "/private/tmp/claude-501/s/x/notes.md"
check "Write into the repo" 2 Write file_path "$repo/src/A.cs"
check "Edit into the repo" 2 Edit file_path "$repo/README.md"
check "Write that climbs out of /tmp" 2 Write file_path "/tmp/../Users/someone/x"
check "Write to a sibling of the findings dir" 2 Write file_path "$HOME/.claude/proj-coord/DeltaMapper/briefs/66.md"
check "Write with a relative path" 2 Write file_path "notes.md"

check "dotnet test" 0 Bash command "dotnet test tests/A -c Release --filter X"
check "git diff" 0 Bash command "git -C \"$repo\" diff origin/main...HEAD"
check "grep with a pipe" 0 Bash command "git log | grep fix | head"
check "stderr to stdout" 0 Bash command "dotnet build 2>&1 | tail"
check "redirect to /dev/null" 0 Bash command "git status > /dev/null 2>&1"
check "redirect to the findings file" 0 Bash command "echo x >> \"$findings\""
check "redirect to /tmp" 0 Bash command "git diff > /tmp/d.patch"
check "tee into /tmp" 0 Bash command "git diff | tee /tmp/d.patch"
check "git commit" 2 Bash command "git commit -m x"
check "git commit with -C" 2 Bash command "git -C \"$repo\" commit -m x"
check "git push" 2 Bash command "git push origin topic"
check "git add" 2 Bash command "git add -A"
check "chained git add" 2 Bash command "pwd && git add ."
check "sed -i" 2 Bash command "sed -i '' s/a/b/ file"
check "sed -i with a suffix" 2 Bash command "sed -i.bak s/a/b/ file"
check "redirect into the repo" 2 Bash command "echo x > \"$repo/a.txt\""
check "append into the repo" 2 Bash command "echo x >> a.txt"
check "tee into the repo" 2 Bash command "echo x | tee \"$repo/a.txt\""
check "tee -a into the repo" 2 Bash command "echo x | tee -a a.txt"
check "grep for a lambda arrow" 0 Bash command "grep -n \"=>\" src/a.cs"
check "rg with a quoted comparison" 0 Bash command "rg 'x > 0' src"
check "git grep for a member arrow" 0 Bash command "git grep -n \"->\" origin/main"
check "stderr to /dev/null" 0 Bash command "dotnet test 2>/dev/null"
check "redirect to a quoted /tmp path with a space" 0 Bash command "echo x > \"/tmp/a b\""
check "stderr into the repo" 2 Bash command "dotnet test 2>src/err.txt"
check "redirect into a relative repo path" 2 Bash command "echo x > src/a.cs"
check "tee after a pipe into the repo" 2 Bash command "cat a | tee src/b"
check "an empty Bash command" 0 Bash command ""

[ "$failures" -eq 0 ] || exit 1
echo "reviewer-write-guard test: findings and temp writes allowed; repo writes, commits, pushes and adds refused"
