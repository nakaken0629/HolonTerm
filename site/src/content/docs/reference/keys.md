---
title: Keys and mouse
description: Keyboard shortcuts and mouse operations.
---

Keys are written for macOS. On Windows and Linux:

| macOS | Windows | Linux |
|---|---|---|
| `Cmd+Option+arrows` | `Ctrl+Alt+arrows` | `Alt+Shift+arrows` |
| `Cmd+N` | `Ctrl+Shift+N` | `Ctrl+Shift+N` |
| `Cmd+C`, `Cmd+V`, `Cmd+W` | `Ctrl+Shift+C`, `Ctrl+Shift+V`, `Ctrl+Shift+W` | `Ctrl+Shift+C`, `Ctrl+Shift+V`, `Ctrl+Shift+W` |
| `Cmd+Up` / `Down` | `Ctrl+Shift+Up` / `Down` | `Ctrl+Shift+Up` / `Down` |
| `Cmd++`, `Cmd+-`, `Cmd+0` | `Ctrl++`, `Ctrl+-`, `Ctrl+0` | `Ctrl++`, `Ctrl+-`, `Ctrl+0` |

## Windows

| Input | Action |
|---|---|
| `Cmd+Option+Up` | Go to a connection opened from this window: the one it is waiting for, else the last viewed, else the newest |
| `Cmd+Option+Down` | Go back to the window this one was opened from |
| `Cmd+N` | Open a new root window: a local shell, or the server menu on Windows. It is placed to the right |
| `Cmd+Option+Left` / `Right` | Go to another connection opened from the same window. On a root window, go to another root window |
| `Cmd+W` | Force a connection window to close (not the local shell, and not a read-only window) |

## Scrolling

| Input | Action |
|---|---|
| Mouse wheel, trackpad | Scroll |
| `Shift+PageUp` / `PageDown` (`fn+Shift+Up` / `Down` on a MacBook) | Scroll by a page |
| `Cmd+Up` / `Down` | Scroll by a page |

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

## Text size

| Input | Action |
|---|---|
| `Cmd++` / `Cmd+-` | Larger / smaller |
| `Cmd+0` | Default size |

The number of columns and rows follows the size of the application window.

Japanese input methods are supported. Text being composed is shown at the cursor.
