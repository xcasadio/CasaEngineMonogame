#!/usr/bin/env bash
# Publishes CasaEngine.Launcher without the debug tools (CasaEngineDebugTools=false), then proves it (ADR-0485):
#   1. FreeCamera, DebugToolsMenu, BuiltInDebugTools, UIInspector and ErrorPause are types of an ordinary CasaEngine.dll and not of the published one;
#   2. the publication holds no DLL of the remote access (ADR-0504), and no Tahoma or Arial font (ADR-0600);
#   3. the published launcher, started on a sample project with CASAENGINE_DEBUG_TOOLS=1 and CASAENGINE_DEBUG_REMOTE=1, logs
#      that it has no tools and opens no pipe.
# Usage: Tools/publish-launcher.sh <output-folder> [dotnet publish arguments...]
#        Tools/publish-launcher.sh --check <published-folder>      (only proofs 1 and 2, on an existing publication)
# A game gets its name and its icon with -p:CasaEngineGameName=<name> -p:CasaEngineGameIcon=<file.ico, absolute>: the
# executable is then <name>.exe, which is checked and is the one started.
# The output folder must not exist or be empty. Everything else goes to <folder>.work, removed on exit: a build without the
# tools must not leave its CasaEngine.dll in the bin folders of the repository.
# The launched game opens a window for about 30 seconds. PROJECT=<folder of Projects/> changes the sample (VideoSample).
set -uo pipefail
REPO="$(cd "$(dirname "$0")/.." && pwd)"
PROJECT="${PROJECT:-VideoSample}"
WARNING="This build of CasaEngine has no debug tools"
REMOTE_DLLS="CasaEngine.Remote.dll CasaEngine.Editor.Remote.Protocol.dll"
TOOL_TYPES="FreeCamera DebugToolsMenu BuiltInDebugTools UIInspector ErrorPause MeasurementTools FrameRecorder MeasurementPeriod DebugOutputFolder GpuFrameTimer GlGpuQueries RenderDebugTools EngineDrawTools DebugDrawStore EntityInspectorPanel DebugToolsTabs InspectableProperties EntityPicker EntityOverlay ScriptReadouts"

fail() {
  echo "publish-launcher: FAILED: $*" >&2
  exit 1
}

check_only=0
if [ "${1:-}" = "--check" ]; then
  check_only=1
  shift
fi
[ $# -ge 1 ] || fail "usage: Tools/publish-launcher.sh [--check] <folder> [dotnet publish arguments...]"
mkdir -p "$1" || fail "cannot create $1"
OUT="$(cd "$1" && pwd)"
shift
if [ "$check_only" = 0 ] && [ -n "$(ls -A "$OUT")" ]; then
  fail "$OUT is not empty"
fi

NAME="CasaEngine.Launcher"
ICON=""
# Every spelling of a property (-p:, /p:, --property:) ends with <name>=<value>.
for argument in "$@"; do
  case "$argument" in
    *CasaEngineGameName=*) NAME="${argument#*CasaEngineGameName=}" ;;
    *CasaEngineGameIcon=*) ICON="${argument#*CasaEngineGameIcon=}" ;;
  esac
done

WORK="$OUT.work"
[ ! -e "$WORK" ] || fail "$WORK already exists"
mkdir -p "$WORK"
trap 'rm -rf "$WORK"' EXIT

win() {
  cygpath -m "$1" 2>/dev/null || echo "$1"
}

# Prints the names of the tool types a CasaEngine.dll holds, read from its metadata.
tool_types_of() {
  DLL="$(win "$1")" NAMES="$TOOL_TYPES" pwsh -NoProfile -Command '
    $ErrorActionPreference = "Stop"
    $stream = [System.IO.File]::OpenRead($env:DLL)
    try {
      $pe = [System.Reflection.PortableExecutable.PEReader]::new($stream)
      $metadata = [System.Reflection.Metadata.PEReaderExtensions]::GetMetadataReader($pe)
      $names = $env:NAMES -split " "
      foreach ($handle in $metadata.TypeDefinitions) {
        $name = $metadata.GetString($metadata.GetTypeDefinition($handle).Name)
        if ($names -contains $name) { $name }
      }
    } finally { $stream.Dispose() }
  ' | tr -d '\r' | sort | tr '\n' ' '
}

BUILD_OPTIONS="-c Release -nodeReuse:false -p:UseSharedCompilation=false"

if [ "$check_only" = 0 ]; then
  echo "publish-launcher: publishing without the debug tools into $OUT"
  # The property is global (command line): CasaEngine.csproj is built through a reference.
  dotnet publish "$(win "$REPO/CasaEngine.Launcher/CasaEngine.Launcher.csproj")" $BUILD_OPTIONS \
    -p:CasaEngineDebugTools=false --artifacts-path "$(win "$WORK/without")" -o "$(win "$OUT")" "$@" || fail "publish"
  [ -f "$OUT/$NAME.exe" ] || fail "no $NAME.exe in $OUT"
  if [ "$NAME" != "CasaEngine.Launcher" ] && [ -e "$OUT/CasaEngine.Launcher.dll" ]; then
    fail "the publication still holds CasaEngine.Launcher.dll"
  fi
  if [ -n "$ICON" ]; then
    # The resource that keeps MonoGame from showing its own logo on the window (ADR-0601).
    has_resource="$(DLL="$(win "$OUT/$NAME.dll")" pwsh -NoProfile -Command '
      $stream = [System.IO.File]::OpenRead($env:DLL)
      $pe = [System.Reflection.PortableExecutable.PEReader]::new($stream)
      $metadata = [System.Reflection.Metadata.PEReaderExtensions]::GetMetadataReader($pe)
      @($metadata.ManifestResources | Where-Object { $metadata.GetString($metadata.GetManifestResource($_).Name) -eq "Icon.bmp" }).Count
      $stream.Dispose()' | tr -d '\r')"
    [ "$has_resource" = 1 ] || fail "$NAME.dll has no Icon.bmp resource for the icon of the window"
  fi
fi

echo "publish-launcher: building an ordinary CasaEngine.dll as the positive control"
dotnet build "$(win "$REPO/CasaEngine/CasaEngine.csproj")" $BUILD_OPTIONS \
  --artifacts-path "$(win "$WORK/with")" -o "$(win "$WORK/ordinary")" || fail "ordinary build"

expected="$(echo $TOOL_TYPES | tr ' ' '\n' | sort | tr '\n' ' ')"
ordinary="$(tool_types_of "$WORK/ordinary/CasaEngine.dll")" || fail "cannot read the ordinary CasaEngine.dll"
[ "$ordinary" = "$expected" ] || fail "positive control: the ordinary CasaEngine.dll holds '$ordinary', expected '$expected'"
[ -f "$OUT/CasaEngine.dll" ] || fail "no CasaEngine.dll in $OUT"
published="$(tool_types_of "$OUT/CasaEngine.dll")" || fail "cannot read the published CasaEngine.dll"
[ -z "$published" ] || fail "the published CasaEngine.dll still holds: $published"
echo "publish-launcher: the tool types are in the ordinary build and not in the published one"
for dll in $REMOTE_DLLS; do
  [ ! -e "$OUT/$dll" ] || fail "the publication holds $dll"
done
echo "publish-launcher: the publication holds no remote access DLL"
# Fonts of Microsoft must not be published (ADR-0600). An existing checkout keeps the old ones in its content build folders.
microsoft_fonts="$(find "$OUT/Content" \( -iname 'tahoma*' -o -iname 'arial*' \) 2>/dev/null)"
[ -z "$microsoft_fonts" ] || fail "the publication holds fonts of Microsoft left by an earlier build (delete the bin and obj folders of the content projects and publish again): $microsoft_fonts"
[ "$check_only" = 0 ] || exit 0

# The game runs on a copy of the sample, from a folder of its own; CASAENGINE_LOG_FILE puts its log there (ADR-0601).
cp -r "$REPO/Projects/$PROJECT" "$WORK/sample" || fail "cannot copy Projects/$PROJECT"
mkdir -p "$WORK/run"
(cd "$WORK/run" && CASAENGINE_LOG_FILE="$(win "$WORK/run/log.txt")" CASAENGINE_NO_ERROR_DIALOG=1 CASAENGINE_DEBUG_TOOLS=1 CASAENGINE_DEBUG_REMOTE=1 timeout 30 "$OUT/$NAME.exe" "$(win "$WORK/sample/$PROJECT.json")")
code=$?
# 124: the game was still running when the time was up. 0: it left by itself.
[ "$code" = 124 ] || [ "$code" = 0 ] || fail "the published game exited with code $code"
grep -q "$WARNING" "$WORK/run/log.txt" || fail "no warning about the missing tools in the log of the published game"
! grep -q "Remote control started" "$WORK/run/log.txt" || fail "the published game opened a remote pipe"
if grep -q "\[Error\]" "$WORK/run/log.txt"; then
  grep "\[Error\]" "$WORK/run/log.txt" | head -20 >&2
  fail "the log of the published game holds errors"
fi
echo "publish-launcher: the published game ran on $PROJECT and logged: $(grep -m1 -o "$WARNING.*" "$WORK/run/log.txt")"
# The player's path: the sample in Game beside the executable, no argument, from another folder, the log in the user's
# folder. The name of the trial is its own, and its folder is removed on exit.
trial="publish-launcher-trial-$$"
trial_folder="$(cygpath -u "$LOCALAPPDATA")/$trial"
[ ! -e "$trial_folder" ] || fail "$trial_folder already exists"
trap 'rm -rf "$WORK" "$trial_folder"' EXIT
cp -r "$OUT" "$WORK/player" || fail "cannot copy the publication"
cp -r "$REPO/Projects/$PROJECT" "$WORK/player/Game" || fail "cannot copy Projects/$PROJECT"
mv "$WORK/player/Game/$PROJECT.json" "$WORK/player/Game/project.json"
sed -i "s/\"ProjectName\": *\"[^\"]*\"/\"ProjectName\": \"$trial\"/" "$WORK/player/Game/project.json"
(cd "$WORK/run" && CASAENGINE_NO_ERROR_DIALOG=1 timeout 20 "$WORK/player/$NAME.exe")
code=$?
[ "$code" = 124 ] || [ "$code" = 0 ] || fail "the game started without an argument exited with code $code"
[ -f "$trial_folder/Logs/log.txt" ] || fail "no log in $trial_folder/Logs"
if grep -q "\[Error\]" "$trial_folder/Logs/log.txt"; then
  fail "the log of the game started without an argument holds errors"
fi
echo "publish-launcher: the game in Game started without an argument and logged in the user's folder"
echo "publish-launcher: done, the game is in $OUT"
