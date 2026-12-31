#!/bin/bash
# Builds the macOS player of the Unity project in medival_combat/ in batch mode.
#
#   scripts/build-macos.sh            build only
#   scripts/build-macos.sh --smoke    build, then run the app headless for a few seconds
#                                     and fail if its log has errors or exceptions
#   scripts/build-macos.sh --scenes   first rebuild every scene, prefab and material
#                                     (Medieval Combat > Build All Scenes), then build;
#                                     this rewrites tracked files. Goes with --smoke
#
# Output: medival_combat/Builds/macOS/MedievalCombat.app (git-ignored).
# Logs:   medival_combat/Logs/build-macos.log, build-scenes.log and smoke-macos.log
# (git-ignored).
# Clears the macOS "hidden" flag from the project first, and fails when the app came out
# without the game in it, even if Unity reports success.
# The Unity version comes from ProjectSettings/ProjectVersion.txt; set UNITY to
# another editor binary to override it. The project must not be open in the
# editor (batch mode cannot share it). The game's code is built with IL2CPP: that needs
# Unity's module "Mac Build Support (IL2CPP)" and Apple's Command Line Tools.
set -euo pipefail

SMOKE=0
SCENES=0
for arg in "$@"; do
  case "$arg" in
    --smoke) SMOKE=1 ;;
    --scenes) SCENES=1 ;;
    -h|--help) sed -n '2,19p' "$0" | sed 's/^# \{0,1\}//'; exit 0 ;;
    *) echo "unknown argument: $arg" >&2; exit 2 ;;
  esac
done

REPO="$(cd "$(dirname "$0")/.." && pwd)"
PROJECT="$REPO/medival_combat"
APP="$PROJECT/Builds/macOS/MedievalCombat.app"
LOG="$PROJECT/Logs/build-macos.log"
SCENES_LOG="$PROJECT/Logs/build-scenes.log"
SMOKE_LOG="$PROJECT/Logs/smoke-macos.log"
SMOKE_SECONDS=8

VERSION="$(sed -n 's/^m_EditorVersion: //p' "$PROJECT/ProjectSettings/ProjectVersion.txt")"
UNITY="${UNITY:-/Applications/Unity/Hub/Editor/$VERSION/Unity.app/Contents/MacOS/Unity}"
if [ ! -x "$UNITY" ]; then
  echo "Unity $VERSION not found at $UNITY (install it with Unity Hub or set UNITY=...)" >&2
  exit 1
fi

# With IL2CPP the game's scripts take far less time than with Mono, but Unity does not bring it along.
if sed -n '/^  scriptingBackend:/,/^  [a-z]/p' "$PROJECT/ProjectSettings/ProjectSettings.asset" | grep -q "Standalone: 1"; then
  PLAYERS="$(dirname "$UNITY")/../../../PlaybackEngines/MacStandaloneSupport/Variations"
  if ! ls -d "$PLAYERS"/*_il2cpp >/dev/null 2>&1; then
    echo "Unity $VERSION has no \"Mac Build Support (IL2CPP)\" (about 0.8 GB to download)." >&2
    echo "Add it in Unity Hub (Installs > $VERSION > Add modules), or with Unity's command line tool:" >&2
    echo "  unity install-modules --editor-version $VERSION -m mac-il2cpp" >&2
    exit 1
  fi
  if ! xcode-select -p >/dev/null 2>&1; then
    echo "IL2CPP needs Apple's compiler. Install it with: xcode-select --install" >&2
    exit 1
  fi
fi

if lsof "$PROJECT/Temp/UnityLockfile" >/dev/null 2>&1; then
  echo "The project is open in the Unity editor. Close it first." >&2
  exit 1
fi

# Unity ignores files with the macOS "hidden" flag and still builds, without the game in
# the app. Whole git worktrees have turned up with the flag set. Names that start with a
# dot are left alone: Unity skips those anyway, and packages ship some of them hidden.
hidden_files() {
  (cd "$PROJECT" && find . -flags +hidden ! -path '*/.*' "$@")
}

show_hidden_files() {
  local hidden
  hidden="$(hidden_files | wc -l | tr -d ' ')"
  [ "$hidden" -gt 0 ] || return 0
  echo "note: $hidden files or folders in $PROJECT had the macOS hidden flag, which makes Unity ignore them; clearing it"
  if ! hidden_files -exec chflags -h nohidden {} +; then
    echo "Could not clear the hidden flag. Try: chflags -R nohidden \"$PROJECT\"" >&2
    exit 1
  fi
}

# Unity reports success for an app without the game in it. Prints what is wrong with the
# app, one line each; prints nothing when it is whole. An empty app can still have
# RuntimeInitializeOnLoads.json and one level file per scene, so this looks inside them.
missing_from_app() {
  local data="$APP/Contents/Resources/Data" code="MedievalCombat.Runtime" scenes levels
  local il2cpp="$data/il2cpp_data/Metadata/global-metadata.dat"
  grep -oE "folder 'Assets/[^']*' can't be found" "$LOG" | sort -u | sed 's/^/in the Unity log: /' || true
  if [ -f "$il2cpp" ]; then
    grep -qa "$code" "$il2cpp" || echo "the game's code is missing: global-metadata.dat does not name $code"
    [ -f "$APP/Contents/Frameworks/GameAssembly.dylib" ] || echo "the game's code is missing: GameAssembly.dylib"
  elif [ ! -f "$data/Managed/$code.dll" ]; then
    echo "the game's code is missing: Managed/$code.dll"
  fi
  if [ ! -f "$data/RuntimeInitializeOnLoads.json" ]; then
    echo "RuntimeInitializeOnLoads.json is missing"
  elif ! grep -q "MedievalCombat" "$data/RuntimeInitializeOnLoads.json"; then
    echo "RuntimeInitializeOnLoads.json does not name the game's code"
  fi
  # Scenes that Unity could not read become level files that are all the same.
  scenes="$(grep -c "enabled: 1" "$PROJECT/ProjectSettings/EditorBuildSettings.asset" || true)"
  levels="$(find "$data" -maxdepth 1 -name 'level*' -exec md5 -q {} + 2>/dev/null | sort -u | wc -l | tr -d ' ')" || true
  if [ "$scenes" -eq 0 ] || [ "$levels" -lt "$scenes" ]; then
    echo "the build settings list $scenes scenes, but the app has $levels different levels"
  fi
}

# The player packs the scenes as they are. Are they older than what they are built from?
scenes_are_old() {
  local scenes="medival_combat/Assets/_Project/Scenes"
  local from=(medival_combat/Assets/_Project/Scripts/Editor medival_combat/Assets/_Project/Models)
  if [ -n "$(git -C "$REPO" status --porcelain -- "$scenes")" ]; then
    # Rebuilt here and not committed: go by the files' times.
    local newest
    newest="$(ls -t "$REPO/$scenes"/*.unity | head -1)"
    [ -n "$(cd "$REPO" && find "${from[@]}" -type f ! -name '*.meta' -newer "$newest" | head -1)" ]
  else
    [ -z "$(git -C "$REPO" status --porcelain -- "${from[@]}")" ] || return 0
    local built changed
    built="$(git -C "$REPO" log -1 --format=%ct -- "$scenes")"
    changed="$(git -C "$REPO" log -1 --format=%ct -- "${from[@]}")"
    [ "${changed:-0}" -gt "${built:-0}" ]
  fi
}

mkdir -p "$(dirname "$LOG")"
show_hidden_files
if [ $SCENES -eq 1 ]; then
  echo "Rebuilding every scene, prefab and material with Unity $VERSION"
  set +e
  "$UNITY" -batchmode -quit -projectPath "$PROJECT" -buildTarget OSXUniversal \
    -executeMethod MedievalCombat.EditorTools.GameScenesBuilder.BuildAll -logFile "$SCENES_LOG"
  STATUS=$?
  set -e
  if [ $STATUS -ne 0 ] || ! grep -q "\[GameScenesBuilder\] Built every scene" "$SCENES_LOG"; then
    echo "Rebuilding the scenes failed (exit $STATUS). Errors from $SCENES_LOG:" >&2
    grep -E "error CS|Exception|executeMethod" "$SCENES_LOG" | sort -u | head -20 >&2 || true
    exit 1
  fi
  echo "Rebuilt the scenes; commit the files it changed once they look right in the game"
elif scenes_are_old; then
  echo "note: the scenes may be older than the code and models they are built from; --scenes rebuilds them first"
fi

BEFORE="$(git -C "$REPO" status --porcelain)"
echo "Building $(git -C "$REPO" rev-parse --abbrev-ref HEAD) @ $(git -C "$REPO" rev-parse --short HEAD) with Unity $VERSION"
[ -n "$BEFORE" ] && echo "note: the working tree has uncommitted changes; they are included in the build"

set +e
"$UNITY" -batchmode -quit -projectPath "$PROJECT" -buildTarget OSXUniversal \
  -buildOSXUniversalPlayer "$APP" -logFile "$LOG"
STATUS=$?
set -e

if [ $STATUS -ne 0 ] || ! grep -q "Build Finished, Result: Success" "$LOG"; then
  echo "Build failed (exit $STATUS). Errors from $LOG:" >&2
  grep -E "error CS|Error building|Exception|Build Finished" "$LOG" | sort -u | head -20 >&2 || true
  exit 1
fi

MISSING="$(missing_from_app)"
if [ -n "$MISSING" ]; then
  echo "Unity reported success, but $APP does not hold the game:" >&2
  echo "$MISSING" | sed 's/^/  /' >&2
  HIDDEN="$(hidden_files | wc -l | tr -d ' ')"
  [ "$HIDDEN" -eq 0 ] || echo "$HIDDEN files have the macOS hidden flag again, which makes Unity ignore them. Something set it during the build." >&2
  echo "Do not use this app. Full log: $LOG" >&2
  exit 1
fi

EXE="$(find "$APP/Contents/MacOS" -type f -perm -u+x | head -1)"
echo "Built $APP ($(du -sh "$APP" | cut -f1), $(file -b "$EXE" | cut -d, -f1))"

AFTER="$(git -C "$REPO" status --porcelain)"
if [ "$AFTER" != "$BEFORE" ]; then
  echo "warning: the build changed files in the repo:"
  diff <(echo "$BEFORE") <(echo "$AFTER") | sed -n 's/^> /  /p' || true  # diff ends with 1 when they differ
fi

if [ $SMOKE -eq 1 ]; then
  rm -f "$SMOKE_LOG"
  "$EXE" -batchmode -nographics -logFile "$SMOKE_LOG" >/dev/null 2>&1 &
  PID=$!
  sleep $SMOKE_SECONDS
  kill $PID 2>/dev/null || true
  wait $PID 2>/dev/null || true
  # An app without the game says "Failed reading ..." and no "error".
  BAD="error|exception|Failed reading 'RuntimeInitializeOnLoads\.json'"
  ERRORS="$(grep -ciE "$BAD" "$SMOKE_LOG" || true)"
  if [ "$ERRORS" != "0" ]; then
    echo "Smoke run: $ERRORS error/exception lines in $SMOKE_LOG:" >&2
    grep -iE "$BAD" "$SMOKE_LOG" | head -10 >&2
    exit 1
  fi
  echo "Smoke run: ${SMOKE_SECONDS}s headless, no errors or exceptions"
fi

echo "Open it with: open \"$APP\"  (unsigned: the first launch may need right-click > Open)"
