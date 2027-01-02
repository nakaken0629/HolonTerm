# Architecture

## Goals

- A terminal with a cyberpunk look: windows float in cyberspace.
- A shell opened on another server appears as a new window. Leaving it closes the window and returns focus.
- On macOS and Linux, start with the local shell. On Windows, which has no local shell to start from, let the user choose a starting server.
- Built with Unity.

## Out of scope

telnet. Only ssh connections open new windows; `telnet` runs in the current window like any other command.

## Layers

| Layer | Role | Approach |
|---|---|---|
| Session | Input and output of the shell | macOS and Linux: a small native C plugin opens a PTY. Windows: the pseudo console (ConPTY), called from C# |
| Emulator | VT/xterm escape sequences and the screen buffer | Written for this project in `Assets/HolonTerm/Core`, independent of Unity so that it can be unit tested |
| Renderer | Drawing text | Meshes textured by a dynamic OS font, with wide-character support |
| Window | Panels in 3D space, focus and the parent-child tree | Each connection remembers the window it was opened from |
| Effects | Background, spheres, cables, glow, scanlines and movement | Built-in render pipeline with custom shaders |

## Why the windows are arranged in depth

A connection goes "further away" than where you started, so each one is placed farther into the scene and the camera travels to it. Spheres mark what belongs to one connection. The cables show the route, and are hidden while you are inside a sphere so that they do not compete with the text.

## Why Windows uses its own ssh.exe

Running the OpenSSH client that ships with Windows, instead of an SSH library, keeps the user's keys, `~/.ssh/config` and password prompts working, and lets the same connection code serve both systems.

The server menu behaves like a shell to the rest of the program: it sends the same notice as the `ssh` wrapper and receives the same reply, so windows open and close the same way.

## Status

Implemented: local shell, effects, windows for ssh, Japanese input (not on Linux), copy and paste, remembering the text size and full screen.

Not yet done:

- On Linux, nothing has been verified on physical hardware, and sound has not been verified.
- On Linux, Japanese input does not work: Unity 6000.4 does not support input methods there ([#25](https://github.com/nakaken0629/HolonTerm/issues/25)).
- On Linux, HiDPI has not been verified. In a virtual machine `Screen.dpi` was 0, so the text size there is the one for ordinary screens, whatever scaling the desktop uses.
- On Windows, keyboard and mouse operation, input methods and password prompts have not been verified by hand.
