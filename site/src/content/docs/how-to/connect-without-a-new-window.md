---
title: Connect without opening a new window
description: Run ssh in the current window.
---

Put `command` in front:

```sh
command ssh host
```

The connection runs in the current window, and nothing is installed on the remote host.

Use this for devices that do not have a normal shell, such as some network equipment, or when you do not want HolonTerm to load its functions on a server.
