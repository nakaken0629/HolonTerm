#!/bin/sh
# Unity 同梱の Mono で Core を単体テストする
set -eu
cd "$(dirname "$0")/.."
UNITY="${UNITY:-/Applications/Unity/Hub/Editor/6000.4.2f1/Unity.app}"
SCRIPTING="$UNITY/Contents/Resources/Scripting"
MONO="$SCRIPTING/MonoBleedingEdge/bin"
API="$SCRIPTING/MonoBleedingEdge/lib/mono/4.7.1-api"
OUT=$(mktemp -d)
trap 'rm -rf "$OUT"' EXIT
"$MONO/mono" "$SCRIPTING/MonoBleedingEdge/lib/mono/4.5/csc.exe" -nologo -noconfig -nostdlib \
  -r:"$API/mscorlib.dll" -r:"$API/System.dll" -r:"$API/System.Core.dll" -out:"$OUT/tests.exe" Assets/Holoterm/Core/*.cs tests/CoreTests.cs
cp Assets/Plugins/macOS/libholopty.dylib "$OUT/"
DYLD_LIBRARY_PATH="$OUT" "$MONO/mono" "$OUT/tests.exe"
