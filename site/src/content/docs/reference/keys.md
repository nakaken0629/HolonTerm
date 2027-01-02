---
title: Keys and mouse
description: Keyboard shortcuts and mouse operations.
---

Keys are written for macOS. On Windows and Linux, press `Ctrl+Shift` in place of `Cmd`. For text size, press `Ctrl` alone: `Ctrl++`, `Ctrl+-` and `Ctrl+0`.

## Windows

| Input | Action |
|---|---|
| `Cmd+Up` | Go to a connection opened from this window: the one it is waiting for, else the last viewed, else the newest |
| `Cmd+Down` | Go back to the window this one was opened from |
| `Cmd+N` | Open a new root window: a local shell, or the server menu on Windows. It is placed to the right |
| `Cmd+Left` / `Right` | Go to another connection opened from the same window. On a root window, go to another root window |
| `Cmd+W` | Force a connection window to close (not the local shell, and not a read-only window) |

## Scrolling

| Input | Action |
|---|---|
| Mouse wheel, trackpad | Scroll |
| `Shift+PageUp` / `PageDown` (`fn+Shift+Up` / `Down` on a MacBook) | Scroll by a page |

History holds 5000 lines. In full-screen applications such as `less` or `vim`, scrolling sends arrow keys.

## Selection and clipboard

| Input | Action |
|---|---|
| Drag | Select characters. Dragging past the top or bottom scrolls |
| Double click | Select a word. Paths and URLs count as one word |
| Triple click | Select a line |
| `Shift+click` | Extend the selection |
| `Cmd+C` | Copy. Lines wrapped by the window width are copied as one line |
| `Cmd+V` | Paste |

Typing, pasting, clicking and resizing clear the selection, as does output that overwrites the selected text.

## Full screen

| Input | Action |
|---|---|
| `F11` (Linux only) | Switch between a window and full screen |

## Text size

| Input | Action |
|---|---|
| `Cmd++` / `Cmd+-` | Larger / smaller |
| `Cmd+0` | Default size |

The number of columns and rows follows the size of the application window.

Japanese input methods are supported, except on Linux. Text being composed is shown at the cursor.
