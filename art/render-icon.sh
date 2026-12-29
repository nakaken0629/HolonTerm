#!/bin/sh
# Render the app icon that Unity uses from art/icon.svg (requires librsvg)
set -eu
cd "$(dirname "$0")/.."
rsvg-convert -w 1024 -h 1024 art/icon.svg -o Assets/HolonTerm/Icon/AppIcon.png
