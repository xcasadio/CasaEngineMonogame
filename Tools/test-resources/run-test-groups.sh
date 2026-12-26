#!/usr/bin/env bash
# Runs namespace groups of one test project, one at a time and without parallelization, under the external
# watchdog (watchdog.ps1). Stops at the first group whose testhost the watchdog stopped, and when the watchdog itself
# is no longer running. Never retries.
# See docs/architecture/test-resource-safety.md.
#
# usage: Tools/test-resources/run-test-groups.sh <test project .csproj> <root namespace> <out dir> <group>...
#   <group> is the namespace segment under the root namespace: "Rendering" runs FullyQualifiedName~<root>.Rendering.
# environment: TEST_USER_LIMIT (default 2000), TEST_SAMPLE_MS (default 200), TEST_NO_BUILD=0 to let dotnet test build,
#   TEST_EXTRA_FILTER, a filter term added to every group, e.g. "Category!=Graphics",
#   TEST_CONFIGURATION (default Debug), Debug or Release.
# Unless TEST_NO_BUILD=0, nothing starts when the binaries are missing or older than the sources (check_test_binaries.py).
# output in <out dir>: samples.csv (watchdog), groups.log (one START and one END line per group), test-<group>.log.
# exit code: 0 when every group ran and passed, 1 when a group failed or matched no test, 2 when the watchdog stopped
#   a testhost, 3 when the watchdog is not running, 4 when the binaries are missing or stale.
set -u
if [ "$#" -lt 4 ]; then
  sed -n '2,16p' "$0"
  exit 64
fi
PROJECT="$1"; ROOT_NS="$2"; OUT="$3"; shift 3
HERE="$(cd "$(dirname "$0")" && pwd)"
REPO="$(cd "$HERE/../.." && pwd)"
LIMIT="${TEST_USER_LIMIT:-2000}"
INTERVAL="${TEST_SAMPLE_MS:-200}"
EXTRA_FILTER=""
if [ -n "${TEST_EXTRA_FILTER:-}" ]; then EXTRA_FILTER="&$TEST_EXTRA_FILTER"; fi
CONFIGURATION="${TEST_CONFIGURATION:-Debug}"
case "$CONFIGURATION" in
  Debug|Release) ;;
  *) echo "TEST_CONFIGURATION must be Debug or Release, not: $CONFIGURATION" >&2; exit 64 ;;
esac
NO_BUILD="--no-build"
if [ "${TEST_NO_BUILD:-1}" = "0" ]; then NO_BUILD=""; fi

mkdir -p "$OUT" || exit 1
OUT="$(cd "$OUT" && pwd)"
rm -f "$OUT/stop" "$OUT/samples.csv"
cd "$REPO" || exit 1
if [ ! -f "$PROJECT" ]; then
  echo "test project not found from the repository root: $PROJECT" >&2
  exit 64
fi
echo "configuration: $CONFIGURATION"
if [ -n "$NO_BUILD" ]; then
  python -I "$(cygpath -w "$HERE/check_test_binaries.py")" "$PROJECT" "$CONFIGURATION" || exit 4
fi
echo "$(date -Iseconds) CONFIGURATION $CONFIGURATION" >> "$OUT/groups.log"
# The testhost of this project runs from its bin folder: the trailing separator keeps sibling working trees out.
MATCH="$(cygpath -w "$(cd "$(dirname "$PROJECT")" && pwd)/bin")\\"

powershell -NoProfile -ExecutionPolicy Bypass -File "$(cygpath -w "$HERE/watchdog.ps1")" \
  -Match "$MATCH" -Csv "$(cygpath -w "$OUT/samples.csv")" -StopFile "$(cygpath -w "$OUT/stop")" \
  -Limit "$LIMIT" -IntervalMs "$INTERVAL" &
WATCHDOG=$!

watchdog_runs() {
  kill -0 "$WATCHDOG" 2>/dev/null && [ -f "$OUT/samples.csv" ]
}

for _ in 1 2 3 4 5 6 7 8 9 10; do
  if [ -f "$OUT/samples.csv" ]; then break; fi
  sleep 1
done

status=0
for group in "$@"; do
  if ! watchdog_runs; then
    echo "$(date -Iseconds) ABORT before $group: the watchdog is not running" >> "$OUT/groups.log"
    status=3
    break
  fi
  start=$(date +%s)
  echo "$(date -Iseconds) START $group" >> "$OUT/groups.log"
  dotnet test "$PROJECT" -c "$CONFIGURATION" $NO_BUILD --filter "FullyQualifiedName~$ROOT_NS.$group.$EXTRA_FILTER" \
    -- xUnit.ParallelizeTestCollections=false xUnit.MaxParallelThreads=1 > "$OUT/test-$group.log" 2>&1
  code=$?
  summary=$(LC_ALL=C grep -a -E "^[^ ]+! +- |Aucun test|No test" "$OUT/test-$group.log" | tail -1)
  echo "$(date -Iseconds) END $group exit=$code seconds=$(( $(date +%s) - start )) $summary" >> "$OUT/groups.log"
  if grep -q -E ",(killed|kill-failed)" "$OUT/samples.csv"; then
    echo "$(date -Iseconds) KILLED during $group: the watchdog stopped a testhost above $LIMIT USER objects" >> "$OUT/groups.log"
    status=2
    break
  fi
  if ! watchdog_runs; then
    echo "$(date -Iseconds) ABORT after $group: the watchdog is not running" >> "$OUT/groups.log"
    status=3
    break
  fi
  if [ "$code" -ne 0 ]; then status=1; fi
  if grep -a -q -E "Aucun test|No test" "$OUT/test-$group.log"; then
    echo "$(date -Iseconds) EMPTY $group: the filter matched no test" >> "$OUT/groups.log"
    status=1
  fi
done

touch "$OUT/stop"
wait "$WATCHDOG" 2>/dev/null
exit "$status"
