#!/bin/sh
# Unit test Core with the Mono bundled with Unity, or with an installed Mono
set -eu
cd "$(dirname "$0")/.."
UNITY="${UNITY:-/Applications/Unity/Hub/Editor/6000.4.2f1/Unity.app}"
SCRIPTING="$UNITY/Contents/Resources/Scripting"
OUT=$(mktemp -d)
trap 'rm -rf "$OUT"' EXIT
SOURCES="Assets/HolonTerm/Core/*.cs tests/CoreTests.cs"

if [ -x "$SCRIPTING/MonoBleedingEdge/bin/mono" ]; then
  MONO="$SCRIPTING/MonoBleedingEdge/bin/mono"
  API="$SCRIPTING/MonoBleedingEdge/lib/mono/4.7.1-api"
  "$MONO" "$SCRIPTING/MonoBleedingEdge/lib/mono/4.5/csc.exe" -nologo -noconfig -nostdlib \
    -r:"$API/mscorlib.dll" -r:"$API/System.dll" -r:"$API/System.Core.dll" -out:"$OUT/tests.exe" $SOURCES
else
  MONO=mono
  CSC=$(command -v csc || echo mcs) # distribution packages of Mono may only have mcs
  "$CSC" -nologo -out:"$OUT/tests.exe" $SOURCES
fi

if [ "$(uname)" = Darwin ]; then
  cp Assets/Plugins/macOS/libholonpty.dylib "$OUT/"
  DYLD_LIBRARY_PATH="$OUT" "$MONO" "$OUT/tests.exe"
else
  cp Assets/Plugins/Linux/x86_64/libholonpty.so "$OUT/"
  LD_LIBRARY_PATH="$OUT" "$MONO" "$OUT/tests.exe"
fi
