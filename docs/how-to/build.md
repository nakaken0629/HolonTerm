# Build holoterm

Requirements: macOS and Unity 6000.4.2f1.

## Build from the Unity editor

1. Open the repository as a Unity project.
2. Choose **holoterm > Build macOS**.

The app is written to `Build/holoterm.app`.

## Build from the command line

Close the project in the editor first.

```sh
/Applications/Unity/Hub/Editor/6000.4.2f1/Unity.app/Contents/MacOS/Unity \
  -batchmode -quit -projectPath "$PWD" \
  -executeMethod Holoterm.EditorTools.Build.Mac -logFile build.log
```

Use `Holoterm.EditorTools.Build.MacDevelopment` for a development build.

## Rebuild the PTY plugin

Only needed after changing `native/holopty.c`. Requires the Xcode Command Line Tools.

```sh
native/build.sh
```
