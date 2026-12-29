#!/bin/sh
# Build the files of a release into dist/. Nothing is published.
#
#   packaging/release.sh             signed and notarized macOS app, Windows installer, Linux packages, package manifests
#   packaging/release.sh --unsigned  the same without an Apple Developer ID, for trying the script only
#
# Requires Unity, Docker, ImageMagick, and for signing a "Developer ID Application" certificate
# and a notarytool keychain profile (NOTARY_PROFILE, default "holonterm").
set -eu
cd "$(dirname "$0")/.."
ROOT=$PWD
VERSION=$(cat VERSION)
UNITY="${UNITY:-/Applications/Unity/Hub/Editor/6000.4.2f1/Unity.app}"
NOTARY_PROFILE="${NOTARY_PROFILE:-holonterm}"
DIST=$ROOT/dist
SUFFIX=
[ "${1:-}" = --unsigned ] && SUFFIX=-unsigned

# Fail before the long build when something is missing
if [ -z "$SUFFIX" ]; then
  IDENTITY=$(security find-identity -v -p codesigning | sed -n 's/.*"\(Developer ID Application: .*\)"/\1/p' | head -1)
  [ -n "$IDENTITY" ] || { echo "No Developer ID Application certificate in the keychain" >&2; exit 1; }
  xcrun notarytool history --keychain-profile "$NOTARY_PROFILE" >/dev/null 2>&1 ||
    { echo "No usable notarytool keychain profile: $NOTARY_PROFILE" >&2; exit 1; }
else
  IDENTITY=-
fi
docker info >/dev/null 2>&1 || { echo "Docker is not running" >&2; exit 1; }
command -v magick >/dev/null || { echo "ImageMagick is not installed" >&2; exit 1; }

rm -rf "$DIST" Build/windows Build/linux Build/HolonTerm.app
mkdir -p "$DIST"

build() { # <unity build target> <method>
  "$UNITY/Contents/MacOS/Unity" -batchmode -quit -projectPath "$ROOT" -buildTarget "$1" \
    -executeMethod "HolonTerm.EditorTools.Build.$2" -logFile "$DIST/$2.log" ||
    { echo "Build failed, see $DIST/$2.log" >&2; exit 1; }
}
build OSXUniversal Mac
build Win64 Windows
build Linux64 Linux

# macOS: sign inside out, notarize, staple, zip
APP=Build/HolonTerm.app
sign() { codesign --force --options runtime --timestamp${SUFFIX:+=none} --sign "$IDENTITY" "$@"; }
find "$APP/Contents/Frameworks" "$APP/Contents/PlugIns" -type f -name '*.dylib' | while read -r f; do sign "$f"; done
sign --entitlements packaging/macos/entitlements.plist "$APP"
codesign --verify --deep --strict "$APP"
ZIP=$DIST/HolonTerm-$VERSION-macos$SUFFIX.zip
ditto -c -k --keepParent "$APP" "$ZIP"
if [ -z "$SUFFIX" ]; then
  xcrun notarytool submit "$ZIP" --keychain-profile "$NOTARY_PROFILE" --wait
  xcrun stapler staple "$APP"
  spctl --assess --type execute "$APP"
  rm "$ZIP"
  ditto -c -k --keepParent "$APP" "$ZIP"
fi

# Windows: installer made with Inno Setup
STAGE=$DIST/windows
mkdir -p "$STAGE/app"
(cd Build/windows && tar -cf - --exclude '*DoNotShip*' --exclude '*DontShip*' .) | (cd "$STAGE/app" && tar -xf -)
cp LICENSE packaging/windows/holonterm.iss "$STAGE/"
magick Assets/HolonTerm/Icon/AppIcon.png -define icon:auto-resize=256,128,64,48,32,16 "$STAGE/holonterm.ico"
docker run --rm --platform linux/amd64 -v "$STAGE:/work" amake/innosetup "/DAppVersion=$VERSION" holonterm.iss
SETUP=HolonTerm-$VERSION-windows-x64-setup.exe
mv "$STAGE/out/$SETUP" "$DIST/"
rm -rf "$STAGE"

# Linux: .deb and .rpm
packaging/linux/package.sh "$DIST"

# Package manager files, filled in with the version and checksums
sha() { shasum -a 256 "$1" | cut -d' ' -f1; }
SHA_MAC=$(sha "$ZIP")
SHA_WIN=$(sha "$DIST/$SETUP" | tr a-f A-F)
fill() { sed -e "s/@VERSION@/$VERSION/g" -e "s/@SHA256_MACOS@/$SHA_MAC/" -e "s/@SHA256_WINDOWS@/$SHA_WIN/" "$1"; }
mkdir -p "$DIST/homebrew" "$DIST/winget"
fill packaging/homebrew/holonterm.rb >"$DIST/homebrew/holonterm.rb"
for f in packaging/winget/*.yaml; do fill "$f" >"$DIST/winget/$(basename "$f")"; done

echo "Done: $DIST"
ls "$DIST"
