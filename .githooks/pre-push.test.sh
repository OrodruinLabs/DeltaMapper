#!/bin/sh
# Feeds pre-push the stdin lines git would: a branch push passes; main, land/x and a delete of main are refused.
hook="$(dirname "$0")/pre-push"
sha=1111111111111111111111111111111111111111
zero=0000000000000000000000000000000000000000
failures=0

check() { # <case> <expected exit> <stdin line>
  printf '%s\n' "$3" | sh "$hook" >/dev/null 2>&1
  status=$?
  if [ "$status" -ne "$2" ]; then
    echo "pre-push test: $1: exit $status, expected $2" >&2
    failures=$((failures + 1))
  fi
}

check "a branch push" 0 "refs/heads/topic $sha refs/heads/topic $zero"
check "a push to main" 1 "refs/heads/topic $sha refs/heads/main $sha"
check "a push to land/x" 1 "refs/heads/topic $sha refs/heads/land/x $zero"
check "a delete of main" 1 "(delete) $zero refs/heads/main $sha"
check "a push to check/x" 0 "refs/heads/topic $sha refs/heads/check/x $zero"

[ "$failures" -eq 0 ] || exit 1
echo "pre-push test: branch push allowed; main, land/x and a delete of main refused"
