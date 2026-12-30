---
title: Keep several connections open
description: Work with several connections at the same time.
---

1. Connect in the background:

   ```sh
   ssh host1 &
   ```

   The new window opens and the shell you came from stays usable.

2. Go back with `Cmd+Option+Down`.
3. Connect again:

   ```sh
   ssh host2 &
   ```

   The new sphere is placed beside the first one.

4. Move between the connections with `Cmd+Option+Left` and `Cmd+Option+Right`.

Alternatively, press `Cmd+N` for another local shell beside the first one, connect from there, and move between the two with `Cmd+Option+Left` and `Cmd+Option+Right`.

Exiting a local shell closes its window and every connection opened from it, including background ones.
