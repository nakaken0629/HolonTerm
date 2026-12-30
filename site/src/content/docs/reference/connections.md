---
title: Connections and windows
description: Which commands open windows, and what happens to them.
---

## Which commands open a window

The wrapper applies to `ssh` typed in an interactive shell: zsh or bash locally. An `ssh` function that you have defined yourself is not replaced. `git`, `scp` and `rsync` are not affected.

| Command | Result |
|---|---|
| `ssh host` | New window |
| `ssh -t host command` | New window |
| `ssh host command` | Runs in the current window |
| `ssh` to [the same machine](#connecting-to-the-same-machine) | Runs in the current window |
| `ssh` with `-N`, `-f`, `-G`, `-V`, `-Q`, `-O`, `-W`, `-T`, `-n` or `-s` | Runs in the current window |
| `ssh` with input or output piped or redirected | Runs in the current window |
| `ssh host &` | New window; the calling shell does not wait |
| `ssh host command &` | Runs in the current window, in the background |

Other commands, including `telnet`, run in the current window.

On Windows there is no local shell: connections start from the [server menu](/reference/server-menu/). `ssh` typed on a connected server opens a new window as described here.

## Connecting to the same machine

A destination is the machine `ssh` is run on when, after `~/.ssh/config` is applied, all of these hold:

- The host is `localhost`, an address starting with `127.`, `::1`, the name of that machine, an address of one of its network interfaces, or a name that resolves to one of these addresses.
- The port is 22. Another port, as used by a tunnel, a VM or a container, opens a new window.
- No `ProxyJump` or `ProxyCommand` is used.

The wrapper functions are not loaded in the shell opened this way, so `ssh` typed there does not open a window.

## Root windows

The first window and those opened with `Cmd+N` are root windows. Exiting the shell of a root window closes it and every connection opened from it. HolonTerm quits when the last window closes.

## While connected

A window that is waiting for a connection opened from it is read only: you can scroll, select and copy, but not type, paste or close it.

## When a connection ends

The window closes and the exit status is returned to the calling shell. The window stays open, with the sphere turned red and the message `press Enter to close`, when `ssh` exits with status 255.

## Connecting from a remote host

`ssh` run on a connected server also opens a new window.

- The connection goes through the intermediate server and uses that server's keys and name resolution.
- With password authentication, the passwords for the intermediate servers have to be entered again.
- Port forwarding options are not repeated on intermediate hops.

## Requirements on the remote host

The wrapper functions are loaded in `sh`, `ash`, `dash`, `bash` and `zsh`. Other shells are opened unchanged. `base64` is needed; background connections also need `od` and `fold`. Temporary files are removed as soon as they have been read.
