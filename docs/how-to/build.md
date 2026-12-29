# Build holoterm

Requirements: Unity 6000.4.2f1 on macOS. A Windows build also needs the **Windows Build Support (Mono)** module.

## Build from the Unity editor

1. Open the repository as a Unity project.
2. Choose **holoterm > Build macOS** or **holoterm > Build Windows**.

The macOS app is written to `Build/holoterm.app`, the Windows one to `Build/windows/`.

## Build from the command line

Close the project in the editor first.

```sh
/Applications/Unity/Hub/Editor/6000.4.2f1/Unity.app/Contents/MacOS/Unity \
  -batchmode -quit -projectPath "$PWD" \
  -executeMethod Holoterm.EditorTools.Build.Mac -logFile build.log
```

For Windows use `Holoterm.EditorTools.Build.Windows`. Add `Development` to either method name for a development build.

## Rebuild the PTY plugin

Only needed after changing `native/holopty.c`. Requires the Xcode Command Line Tools.

```sh
native/build.sh
```
