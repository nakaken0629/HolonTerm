#!/bin/sh
# Make the .deb and .rpm from a Linux build. Run by packaging/release.sh; requires Docker and ImageMagick.
#
#   packaging/linux/package.sh <output folder>
set -eu
cd "$(dirname "$0")/../.."
VERSION=$(cat VERSION)
mkdir -p "$1"
OUT=$(cd "$1" && pwd)
STAGE=$(mktemp -d "$OUT/linux.XXXXXX")
trap 'rm -rf "$STAGE"' EXIT

mkdir -p "$STAGE/app"
(cd Build/linux && tar -cf - --exclude '*DoNotShip*' --exclude '*DontShip*' --exclude '*.debug' .) | (cd "$STAGE/app" && tar -xf -)
chmod -R u=rwX,go=rX "$STAGE/app"
chmod 755 "$STAGE/app/HolonTerm"
for size in 48 128 256 512; do
  mkdir -p "$STAGE/icons/${size}x${size}/apps"
  magick Assets/HolonTerm/Icon/AppIcon.png -resize ${size}x${size} "$STAGE/icons/${size}x${size}/apps/holonterm.png"
done
cp LICENSE packaging/linux/holonterm.desktop packaging/linux/nfpm.yaml "$STAGE/"
chmod 644 "$STAGE/LICENSE" "$STAGE/holonterm.desktop"
# Without a date the symlink in the .rpm gets one in 2042
MTIME=$(git log -1 --format=%ct)
for format in deb rpm; do
  docker run --rm -e VERSION="$VERSION" -e SOURCE_DATE_EPOCH="$MTIME" -v "$STAGE:/work" -v "$OUT:/out" -w /work goreleaser/nfpm:v2.43.0 \
    package -f nfpm.yaml -p $format -t /out/
done
