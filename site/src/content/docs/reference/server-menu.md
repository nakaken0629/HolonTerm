---
title: Server menu
description: The list of servers shown on Windows.
---

On Windows the first window is a menu of servers, because there is no local shell to start from.

## Entries

1. Up to five recent destinations, newest first.
2. The `Host` names in `%USERPROFILE%\.ssh\config`, including files named by `Include`. Names containing `*`, `?` or `!` are left out.

## Keys

| Key | Action |
|---|---|
| `Up` / `Down` | Choose an entry |
| Any text | Narrow the list to entries containing it |
| `Enter` | Connect to the chosen entry, or to the typed text if nothing matches or it contains a space |
| `Backspace` | Delete a character |
| `Esc` | Clear the typed text; with nothing typed, close the window. Closing the last window quits |

Typed text with a space is used as `ssh` arguments, for example `-p 2222 me@host`. Quoting is not interpreted.

## Files

| Item | Location |
|---|---|
| ssh program | `%SystemRoot%\System32\OpenSSH\ssh.exe` |
| Recent destinations | `recent-hosts.txt` in Unity's persistent data folder for HolonTerm |
