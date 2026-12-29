---
title: Use HolonTerm on Windows
description: Choose a server and connect on Windows.
---

Requirements: Windows 10 version 1809 or later, with the OpenSSH Client that Windows includes.

1. [Build HolonTerm for Windows](https://github.com/nakaken0629/HolonTerm/blob/main/docs/how-to/build.md) and copy the whole `Build/windows` folder to the Windows machine.
2. Optionally, list your servers in `%USERPROFILE%\.ssh\config`:

   ```
   Host web
     HostName web.example.com
     User me
   ```

3. Run `HolonTerm.exe`.
4. Choose a server with `Up` and `Down` and press `Enter`, or type `user@host` and press `Enter`.

Log out of the server to return to the menu. Press `Ctrl+Shift+T` for another menu window. To close a menu window, press `Esc` with nothing typed.
