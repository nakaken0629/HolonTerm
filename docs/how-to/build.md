# Build HolonTerm

Requirements: Unity 6000.4.2f1 on macOS. A Windows build also needs the **Windows Build Support (Mono)** module.

## Build from the Unity editor

1. Open the repository as a Unity project.
2. Choose **HolonTerm > Build macOS** or **HolonTerm > Build Windows**.

The macOS app is written to `Build/HolonTerm.app`, the Windows one to `Build/windows/`.

## Build from the command line

Close the project in the editor first.

```sh
/Applications/Unity/Hub/Editor/6000.4.2f1/Unity.app/Contents/MacOS/Unity \
  -batchmode -quit -projectPath "$PWD" \
  -executeMethod HolonTerm.EditorTools.Build.Mac -logFile build.log
```

For Windows use `HolonTerm.EditorTools.Build.Windows`. Add `Development` to either method name for a development build.

## Rebuild the PTY plugin

Only needed after changing `native/holonpty.c`. Requires the Xcode Command Line Tools.

```sh
native/build.sh
```

## Change the app icon

Edit `art/icon.svg`, then render it (requires `brew install librsvg`):

```sh
art/render-icon.sh
```

The next build uses the new `Assets/HolonTerm/Icon/AppIcon.png`.
