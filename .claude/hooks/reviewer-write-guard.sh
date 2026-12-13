#!/bin/bash
# PreToolUse guard for the reviewer agent: it may write only findings files and temp files, never the repo.
input=$(cat)
tool=$(jq -er '.tool_name // ""' <<<"$input") || { echo "Blocked: can't read hook input" >&2; exit 2; }

findings_pattern="$HOME/.claude/proj-coord/*/reviews/*"
refusal="Blocked: a reviewer writes only its findings file or /tmp; put the text there and leave the repo alone."

refuse() {
  echo "$refusal" >&2
  exit 2
}

is_allowed_path() { # <path>
  local path=$1
  [ "$path" = /dev/null ] && return 0
  case "$path" in
    /*) ;;
    *) return 1 ;;
  esac
  case "$path" in
    */../* | */..) return 1 ;;
  esac
  case "$path" in
    /tmp/* | /private/tmp/*) return 0 ;;
    $findings_pattern) return 0 ;;
  esac
  return 1
}

strip_quotes() { # <word>
  local word=$1
  word=${word#[\"\']}
  printf '%s' "${word%[\"\']}"
}

unquoted_redirects() { # <command>: masks every quoted string except one right after a redirect operator
  perl -pe 's/(>>?\s*)?("[^"]*"|\x27[^\x27]*\x27)/defined $1 ? $& : "Q"/ge' <<<"$1"
}

redirect_targets() { # <command>
  unquoted_redirects "$1" |
    grep -oE '(^|[^&>])&?[0-9]*>>?[[:space:]]*("[^"]*"|'"'"'[^'"'"']*'"'"'|[^[:space:];&|<>]+)' |
    sed -E 's/^[^>]*>>?[[:space:]]*//'
  grep -oE '\btee([[:space:]]+-[a-zA-Z]+)*([[:space:]]+("[^"]*"|[^[:space:];&|<>]+))+' <<<"$1" |
    sed -E 's/^tee//' | tr -s ' ' '\n' | grep -v -e '^-' -e '^$'
}

case "$tool" in
  Write | Edit | MultiEdit | NotebookEdit)
    path=$(jq -er '.tool_input.file_path // .tool_input.notebook_path // ""' <<<"$input") || refuse
    is_allowed_path "$path" || refuse
    ;;
  Bash)
    command=$(jq -er '.tool_input.command // ""' <<<"$input") || refuse
    if grep -qE '(^|[;&|(]|&&)[[:space:]]*git([[:space:]]+-C[[:space:]]+("[^"]*"|[^[:space:]]+))?[[:space:]]+(commit|push|add)\b' <<<"$command" ||
      grep -qE '\bsed[[:space:]]+(-[a-zA-Z]*i|--in-place)' <<<"$command"; then
      refuse
    fi
    while IFS= read -r target; do
      [ -n "$target" ] || continue
      is_allowed_path "$(strip_quotes "$target")" || refuse
    done < <(redirect_targets "$command")
    ;;
esac
exit 0
