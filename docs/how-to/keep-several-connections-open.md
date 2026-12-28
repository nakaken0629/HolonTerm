# Keep several connections open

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

Exiting the local shell closes every window, including background connections.
