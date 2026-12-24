#!/bin/bash
# Builds the macOS player of the Unity project in medival_combat/ in batch mode.
#
#   scripts/build-macos.sh            build only
#   scripts/build-macos.sh --smoke    build, then run the app headless for a few seconds
#                                     and fail if its log has errors or exceptions
#
# Output: medival_combat/Builds/macOS/MedievalCombat.app (git-ignored).
# Logs:   medival_combat/Logs/build-macos.log and smoke-macos.log (git-ignored).
# The Unity version comes from ProjectSettings/ProjectVersion.txt; set UNITY to
# another editor binary to override it. The project must not be open in the
# editor (batch mode cannot share it).
set -euo pipefail

SMOKE=0
for arg in "$@"; do
  case "$arg" in
    --smoke) SMOKE=1 ;;
    -h|--help) sed -n '2,12p' "$0" | sed 's/^# \{0,1\}//'; exit 0 ;;
    *) echo "unknown argument: $arg" >&2; exit 2 ;;
  esac
done

REPO="$(cd "$(dirname "$0")/.." && pwd)"
PROJECT="$REPO/medival_combat"
APP="$PROJECT/Builds/macOS/MedievalCombat.app"
LOG="$PROJECT/Logs/build-macos.log"
SMOKE_LOG="$PROJECT/Logs/smoke-macos.log"
SMOKE_SECONDS=8

VERSION="$(sed -n 's/^m_EditorVersion: //p' "$PROJECT/ProjectSettings/ProjectVersion.txt")"
UNITY="${UNITY:-/Applications/Unity/Hub/Editor/$VERSION/Unity.app/Contents/MacOS/Unity}"
if [ ! -x "$UNITY" ]; then
  echo "Unity $VERSION not found at $UNITY (install it with Unity Hub or set UNITY=...)" >&2
  exit 1
fi

if lsof "$PROJECT/Temp/UnityLockfile" >/dev/null 2>&1; then
  echo "The project is open in the Unity editor. Close it first." >&2
  exit 1
fi

BEFORE="$(git -C "$REPO" status --porcelain)"
echo "Building $(git -C "$REPO" rev-parse --abbrev-ref HEAD) @ $(git -C "$REPO" rev-parse --short HEAD) with Unity $VERSION"
[ -n "$BEFORE" ] && echo "note: the working tree has uncommitted changes; they are included in the build"

mkdir -p "$(dirname "$LOG")"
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
  ERRORS="$(grep -ciE "error|exception" "$SMOKE_LOG" || true)"
  if [ "$ERRORS" != "0" ]; then
    echo "Smoke run: $ERRORS error/exception lines in $SMOKE_LOG:" >&2
    grep -iE "error|exception" "$SMOKE_LOG" | head -10 >&2
    exit 1
  fi
  echo "Smoke run: ${SMOKE_SECONDS}s headless, no errors or exceptions"
fi

echo "Open it with: open \"$APP\"  (unsigned: the first launch may need right-click > Open)"
