#!/bin/sh
set -eu
cd "$(dirname "$0")/.."
clang -dynamiclib -O2 -Wall -arch arm64 -arch x86_64 -mmacosx-version-min=12.0 \
  -o Assets/Plugins/macOS/libholonpty.dylib native/holonpty.c
