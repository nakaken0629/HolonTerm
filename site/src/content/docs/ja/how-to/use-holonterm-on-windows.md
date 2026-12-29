---
title: Windows で使う
description: Windows でサーバーを選んで接続します。
---

Windows 10 バージョン 1809 以降と、Windows に含まれる OpenSSH クライアントが必要です。

1. [Windows 版をビルド](https://github.com/nakaken0629/HolonTerm/blob/main/docs/how-to/build.md)し、`Build/windows` フォルダ全体を Windows のマシンにコピーします（手順は英語）。
2. 必要に応じて、`%USERPROFILE%\.ssh\config` にサーバーを登録します。

   ```
   Host web
     HostName web.example.com
     User me
   ```

3. `HolonTerm.exe` を起動します。
4. `↑` `↓` でサーバーを選んで `Enter` を押すか、`user@host` を入力して `Enter` を押します。

サーバーからログアウトすると、選択画面に戻ります。`Ctrl+Shift+T` で選択画面のウィンドウを追加できます。何も入力していない状態で `Esc` を押すと、そのウィンドウを閉じます。
