#!/bin/sh
# Builds the PTY plugin. On a Mac, both libraries; the Linux one needs Docker
set -eu
cd "$(dirname "$0")/.."
clang -dynamiclib -O2 -Wall -arch arm64 -arch x86_64 -mmacosx-version-min=12.0 \
  -o Assets/Plugins/macOS/libholonpty.dylib native/holonpty.c
# Built on the oldest supported Ubuntu, so that it loads on that and every newer system
mkdir -p Assets/Plugins/Linux/x86_64
docker run --rm --platform linux/amd64 -v "$PWD:/src" -w /src ubuntu:22.04 sh -c '
  apt-get update -qq && apt-get install -qq -y gcc libc6-dev >/dev/null &&
  gcc -shared -fPIC -O2 -Wall -o Assets/Plugins/Linux/x86_64/libholonpty.so native/holonpty.c -lutil'
