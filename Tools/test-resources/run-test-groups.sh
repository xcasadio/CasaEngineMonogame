#!/usr/bin/env bash
# Runs namespace groups of one test project, one at a time and without parallelization, under the external
# watchdog (watchdog.ps1). Stops at the first group whose testhost the watchdog killed. Never retries.
# See docs/architecture/test-resource-safety.md.
#
# usage: Tools/test-resources/run-test-groups.sh <test project .csproj> <root namespace> <out dir> <group>...
#   <group> is the namespace segment under the root namespace: "Rendering" runs FullyQualifiedName~<root>.Rendering.
# environment: TEST_USER_LIMIT (default 2000), TEST_SAMPLE_MS (default 200), TEST_NO_BUILD=0 to let dotnet test build,
#   TEST_EXTRA_FILTER, a filter term added to every group, e.g. "Category!=Graphics".
# output in <out dir>: samples.csv (watchdog), groups.log (one START and one END line per group), test-<group>.log.
# exit code: 0 when every group ran and passed, 1 when a group failed, 2 when the watchdog killed a testhost.
set -u
if [ "$#" -lt 4 ]; then
  sed -n '2,11p' "$0"
  exit 64
fi
PROJECT="$1"; ROOT_NS="$2"; OUT="$3"; shift 3
HERE="$(cd "$(dirname "$0")" && pwd)"
REPO="$(cd "$HERE/../.." && pwd)"
LIMIT="${TEST_USER_LIMIT:-2000}"
INTERVAL="${TEST_SAMPLE_MS:-200}"
EXTRA_FILTER=""
if [ -n "${TEST_EXTRA_FILTER:-}" ]; then EXTRA_FILTER="&$TEST_EXTRA_FILTER"; fi
NO_BUILD="--no-build"
if [ "${TEST_NO_BUILD:-1}" = "0" ]; then NO_BUILD=""; fi

mkdir -p "$OUT"
rm -f "$OUT/stop"
cd "$REPO" || exit 1
MATCH="$(cygpath -w "$REPO")"

powershell -NoProfile -ExecutionPolicy Bypass -File "$(cygpath -w "$HERE/watchdog.ps1")" \
  -Match "$MATCH" -Csv "$(cygpath -w "$OUT/samples.csv")" -StopFile "$(cygpath -w "$OUT/stop")" \
  -Limit "$LIMIT" -IntervalMs "$INTERVAL" &
WATCHDOG=$!
sleep 4

status=0
for group in "$@"; do
  start=$(date +%s)
  echo "$(date -Iseconds) START $group" >> "$OUT/groups.log"
  dotnet test "$PROJECT" $NO_BUILD --filter "FullyQualifiedName~$ROOT_NS.$group.$EXTRA_FILTER" \
    -- xUnit.ParallelizeTestCollections=false xUnit.MaxParallelThreads=1 > "$OUT/test-$group.log" 2>&1
  code=$?
  summary=$(grep -E "^(Réussi|Échec|Ignoré|Passed|Failed|Skipped)!|Aucun test|No test" "$OUT/test-$group.log" | tail -1)
  echo "$(date -Iseconds) END $group exit=$code seconds=$(( $(date +%s) - start )) $summary" >> "$OUT/groups.log"
  if grep -q ",killed" "$OUT/samples.csv"; then
    echo "$(date -Iseconds) KILLED during $group: the watchdog stopped a testhost above $LIMIT USER objects" >> "$OUT/groups.log"
    status=2
    break
  fi
  if [ "$code" -ne 0 ]; then status=1; fi
done

touch "$OUT/stop"
wait "$WATCHDOG" 2>/dev/null
exit "$status"
