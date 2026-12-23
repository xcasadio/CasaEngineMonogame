#!/usr/bin/env bash
# Checks the layout of docs/ (see docs/decisions, "documentation layout").
#
# Usage: bash Tools/check-docs.sh [--strict] [--no-header] [--require-verification] [--root <dir>] [--only <file>...]
#
#   --strict     exit 1 when at least one violation is found; implies --require-verification
#   --no-header  skip the header block checks of the document folders (NO-HEADER and NO-VERIFICATION)
#   --require-verification
#                also report the documents whose header block has no "Verification" line
#                (always on with --strict)
#   --root       tree to check (default: the repository that holds this script)
#   --only       must come last; limits the per-file checks to the listed files
#
# Violations (one per line, sorted): KIND<TAB>file<TAB>detail
#   NO-README   folder holding .md files without a README.md
#   NOT-INDEXED .md file whose name is not cited by the README.md of its folder
#   BROKEN-LINK relative Markdown link whose target does not exist
#   MISSING-DOC docs/(engine|editor|architecture|tutorials)/*.md path cited outside docs/ that does not exist
#   NO-HEADER   document without "Status:" and "Verified against:" in its first 12 lines
#   NO-VERIFICATION
#               document without "**Verification:**" in its first 12 lines (with --strict or --require-verification)
#
# The document folders are docs/engine, docs/editor, docs/architecture and docs/tutorials
# (ADR-0173, ADR-0389). Their README.md files carry no header block.
#
# Broken links found in read-only files (existing audits, numbered ADRs) are printed
# as INFO-LINK and never counted: those files cannot be edited. A link that leaves the
# repository is printed as INFO-OUTSIDE and never counted: it cannot be checked from here.
# Targets holding a placeholder (<...>) are skipped.

set -u

strict=0
header=1
require_verification=0
root="$(cd "$(dirname "$0")/.." && pwd)"
only=()

while [ $# -gt 0 ]; do
  case "$1" in
    --strict) strict=1; require_verification=1 ;;
    --no-header) header=0 ;;
    --require-verification) require_verification=1 ;;
    --root) shift; root="$1" ;;
    --only) shift; only=("$@"); break ;;
    *) echo "unknown argument: $1" >&2; exit 2 ;;
  esac
  shift
done

cd "$root" || exit 2

out="$(mktemp)"
trap 'rm -f "$out" "$out.files" "$out.links"' EXIT

roots=()
[ -d docs ] && roots+=(docs)

if [ ${#roots[@]} -eq 0 ]; then
  echo "no docs/ folder under $root" >&2
  exit 2
fi

fd -e md . "${roots[@]}" --path-separator // | LC_ALL=C sort > "$out.files"

in_scope() {
  # true when the per-file checks apply to "$1"
  [ ${#only[@]} -eq 0 ] && return 0
  local f
  for f in "${only[@]}"; do
    [ "${f//\\//}" = "$1" ] && return 0
  done
  return 1
}

is_read_only() {
  case "$1" in
    docs/audits/*) return 0 ;;
    docs/decisions/[0-9][0-9][0-9][0-9]-*) return 0 ;;
  esac
  return 1
}

# --- sizes (information only, no threshold) ---------------------------------
echo "# sizes: folder, .md files, lines, bytes (direct children only)"
for d in $(sed 's#/[^/]*$##' "$out.files" | LC_ALL=C sort -u); do
  n=0; lines=0; bytes=0
  for f in "$d"/*.md; do
    [ -f "$f" ] || continue
    n=$((n + 1))
    lines=$((lines + $(wc -l < "$f")))
    bytes=$((bytes + $(wc -c < "$f")))
  done
  printf 'SIZE\t%s\t%d\t%d\t%d\n' "$d" "$n" "$lines" "$bytes"
done

# --- README per folder and index coverage -----------------------------------
while IFS= read -r f; do
  d="${f%/*}"
  b="${f##*/}"
  if [ ! -f "$d/README.md" ]; then
    printf 'NO-README\t%s\t\n' "$d" >> "$out"
    continue
  fi
  [ "$b" = "README.md" ] && continue
  in_scope "$f" || continue
  if ! grep -qF -- "$b" "$d/README.md"; then
    printf 'NOT-INDEXED\t%s\tnot cited by %s/README.md\n' "$f" "$d" >> "$out"
  fi
done < "$out.files"

# --- relative links ----------------------------------------------------------
rg -o --no-line-number --with-filename --path-separator // '\]\(([^)\s]+)' -r '$1' -g '*.md' "${roots[@]}" \
  | awk '
    {
      i = index($0, ":"); file = substr($0, 1, i - 1); target = substr($0, i + 1)
      if (target ~ /^(#|<|[?]|[a-zA-Z][a-zA-Z0-9+.-]*:)/ || target ~ /[<>]/) next
      raw = target
      sub(/#.*$/, "", target); sub(/:[0-9]+(-[0-9]+)?$/, "", target)
      gsub(/%20/, " ", target)
      if (target == "") next
      if (substr(target, 1, 1) == "/") path = substr(target, 2)
      else { dir = file; sub(/\/[^\/]*$/, "", dir); path = dir "/" target }
      n = split(path, parts, "/"); m = 0
      for (k = 1; k <= n; k++) {
        if (parts[k] == "" || parts[k] == ".") continue
        if (parts[k] == "..") { if (m > 0) m--; else { m = -1; break } ; continue }
        stack[++m] = parts[k]
      }
      if (m < 0) { print file "\t" raw "\tOUTSIDE"; next }
      res = stack[1]; for (k = 2; k <= m; k++) res = res "/" stack[k]
      print file "\t" raw "\t" res
    }' > "$out.links"

while IFS=$'\t' read -r file raw path; do
  in_scope "$file" || continue
  if [ "$path" = "OUTSIDE" ]; then printf 'INFO-OUTSIDE\t%s\t%s\n' "$file" "$raw"; continue; fi
  if [ -n "$path" ] && [ -e "$path" ]; then continue; fi
  if is_read_only "$file"; then
    printf 'INFO-LINK\t%s\t%s\n' "$file" "$raw"
  else
    printf 'BROKEN-LINK\t%s\t%s\n' "$file" "$raw" >> "$out"
  fi
done < "$out.links"

# --- doc paths cited outside the documents ------------------------------------
if [ ${#only[@]} -eq 0 ]; then
  rg -o --no-line-number --with-filename --path-separator // 'docs/(engine|editor|architecture|tutorials)/[A-Za-z0-9_./-]+\.md' \
     -g '!docs/**' -g '!CasaEngine.Tests/UI/MainMenuScreenTests.cs' -g '!MGUI/**' -g '!NvgSharp/**' -g '!Tools/check-docs.sh' . 2>/dev/null \
    | LC_ALL=C sort -u \
    | while IFS= read -r line; do
        file="${line%%:*}"; path="${line#*:}"
        [ -f "$path" ] || printf 'MISSING-DOC\t%s\t%s\n' "${file#./}" "$path" >> "$out"
      done
fi

# --- header block -------------------------------------------------------------
if [ "$header" -eq 1 ]; then
  while IFS= read -r f; do
    case "$f" in docs/engine/*|docs/editor/*|docs/architecture/*|docs/tutorials/*) ;; *) continue ;; esac
    [ "${f##*/}" = "README.md" ] && continue
    in_scope "$f" || continue
    top="$(head -n 12 "$f")"
    case "$top" in
      *"Status:"*"Verified against:"*) ;;
      *) printf 'NO-HEADER\t%s\t\n' "$f" >> "$out" ;;
    esac
  done < "$out.files"
fi

# --- verification line of the header block (ADR-0389) ---------------------------
if [ "$require_verification" -eq 1 ] && [ "$header" -eq 1 ]; then
  while IFS= read -r f; do
    case "$f" in docs/engine/*|docs/editor/*|docs/architecture/*|docs/tutorials/*) ;; *) continue ;; esac
    [ "${f##*/}" = "README.md" ] && continue
    in_scope "$f" || continue
    top="$(head -n 12 "$f")"
    case "$top" in
      *"**Verification:**"*) ;;
      *) printf 'NO-VERIFICATION\t%s\t\n' "$f" >> "$out" ;;
    esac
  done < "$out.files"
fi

LC_ALL=C sort -u "$out"
count=$(LC_ALL=C sort -u "$out" | wc -l)
echo "# violations: $count"
if [ "$strict" -eq 1 ] && [ "$count" -gt 0 ]; then
  exit 1
fi
exit 0
