---
title: Settings
description: What HolonTerm remembers between runs, and the file it is kept in.
---

HolonTerm remembers the text size and whether it is in a window or full screen. They are read when it starts and saved when it quits.

## File

Each user has their own file.

| OS | Location |
|---|---|
| macOS | `~/.config/holonterm/settings` |
| Linux | `$XDG_CONFIG_HOME/holonterm/settings`, or `~/.config/holonterm/settings` if `XDG_CONFIG_HOME` is not set |
| Windows | `%APPDATA%\HolonTerm\settings` |

The file holds one `key = value` per line.

```
font_scale = 1.21
window_mode = window
```

| Key | Value | Default |
|---|---|---|
| `font_scale` | Text size relative to the default, from `0.5` to `2.5`, with a decimal point | `1` |
| `window_mode` | `window` or `fullscreen` | `window` |

## Behavior

- A missing or unreadable file, or an invalid value, gives the default.
- Quitting replaces the whole file, so comments and other lines added by hand are removed.
- Changes made to the file while HolonTerm is running are overwritten when it quits.
- Nothing is saved if HolonTerm is killed or crashes.
- With several HolonTerm running, the settings of the one that quits last remain.
- The size and position of the window are not in this file.
