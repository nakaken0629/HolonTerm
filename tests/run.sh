#!/bin/sh
# Unit test Core with the Mono bundled with Unity
set -eu
cd "$(dirname "$0")/.."
UNITY="${UNITY:-/Applications/Unity/Hub/Editor/6000.4.2f1/Unity.app}"
SCRIPTING="$UNITY/Contents/Resources/Scripting"
MONO="$SCRIPTING/MonoBleedingEdge/bin"
API="$SCRIPTING/MonoBleedingEdge/lib/mono/4.7.1-api"
OUT=$(mktemp -d)
trap 'rm -rf "$OUT"' EXIT
"$MONO/mono" "$SCRIPTING/MonoBleedingEdge/lib/mono/4.5/csc.exe" -nologo -noconfig -nostdlib \
  -r:"$API/mscorlib.dll" -r:"$API/System.dll" -r:"$API/System.Core.dll" -out:"$OUT/tests.exe" Assets/HolonTerm/Core/*.cs tests/CoreTests.cs
cp Assets/Plugins/macOS/libholonpty.dylib "$OUT/"
DYLD_LIBRARY_PATH="$OUT" "$MONO/mono" "$OUT/tests.exe"
