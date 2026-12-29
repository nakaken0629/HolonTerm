# Build HolonTerm

Requirements: Unity 6000.4.2f1 on macOS. A Windows build also needs the **Windows Build Support (Mono)** module, and a Linux build the **Linux Build Support (Mono)** module.

## Build from the Unity editor

1. Open the repository as a Unity project.
2. Choose **HolonTerm > Build macOS**, **Build Windows** or **Build Linux**.

The macOS app is written to `Build/HolonTerm.app`, the Windows one to `Build/windows/` and the Linux one to `Build/linux/`.

## Build from the command line

Close the project in the editor first.

```sh
/Applications/Unity/Hub/Editor/6000.4.2f1/Unity.app/Contents/MacOS/Unity \
  -batchmode -quit -projectPath "$PWD" \
  -executeMethod HolonTerm.EditorTools.Build.Mac -logFile build.log
```

For Windows use `HolonTerm.EditorTools.Build.Windows`, and for Linux `HolonTerm.EditorTools.Build.Linux`. Add `Development` to any of the method names for a development build.

## Make the Linux packages

Requires Docker and ImageMagick. After a Linux build:

```sh
packaging/linux/package.sh dist
```

## Rebuild the PTY plugin

Only needed after changing `native/holonpty.c`. Requires the Xcode Command Line Tools for the macOS library and Docker for the Linux one.

```sh
native/build.sh
```

## Change the app icon

Edit `art/icon.svg`, then render it (requires `brew install librsvg`):

```sh
art/render-icon.sh
```

The next build uses the new `Assets/HolonTerm/Icon/AppIcon.png`.
