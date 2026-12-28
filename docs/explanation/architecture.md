# Architecture

## Goals

- A terminal with a cyberpunk look: windows float in cyberspace.
- A shell opened on another server appears as a new window. Leaving it closes the window and returns focus.
- On macOS and Linux, start with the local shell. On Windows, which has no local shell to start from, let the user choose a starting server.
- Built with Unity.

## Layers

| Layer | Role | Approach |
|---|---|---|
| Session | Input and output of the shell | A small native C plugin opens a PTY. |
| Emulator | VT/xterm escape sequences and the screen buffer | Written for this project in `Assets/Holoterm/Core`, independent of Unity so that it can be unit tested |
| Renderer | Drawing text | Meshes textured by a dynamic OS font, with wide-character support |
| Window | Panels in 3D space, focus and the parent-child tree | Each connection remembers the window it was opened from |
| Effects | Background, spheres, cables, glow, scanlines and movement | Built-in render pipeline with custom shaders |

## Why the windows are arranged in depth

A connection goes "further away" than where you started, so each one is placed farther into the scene and the camera travels to it. Spheres mark what belongs to one connection. The cables show the route, and are hidden while you are inside a sphere so that they do not compete with the text.

## Status

Implemented: local shell, effects, windows for ssh, Japanese input, copy and paste.

Not yet done:

- telnet is untested, and macOS does not ship a `telnet` command. It has to be decided whether to bundle one or to implement the protocol.
- Windows support, including the screen for choosing the starting server. The plan is an SSH library such as SSH.NET and an own telnet implementation.
