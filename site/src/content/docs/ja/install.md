---
title: インストール
description: HolonTerm の入手方法。
---

HolonTerm は開発の初期段階です。最新版は [GitHub Releases](https://github.com/nakaken0629/HolonTerm/releases/latest) からダウンロードできます。

## macOS

[Homebrew](https://brew.sh) を使う場合:

```sh
brew install --cask nakaken0629/tap/holonterm
```

アップデートは `brew upgrade --cask holonterm` で行います。

Homebrew を使わない場合:

1. [HolonTerm-0.1.0-macos.zip](https://github.com/nakaken0629/HolonTerm/releases/download/v0.1.0/HolonTerm-0.1.0-macos.zip) をダウンロードします。Apple シリコンと Intel の Mac で動作します。
2. zip を開き、HolonTerm を「アプリケーション」フォルダに移動します。
3. HolonTerm を開きます。

## Windows

1. [HolonTerm-0.1.0-windows-x64-setup.exe](https://github.com/nakaken0629/HolonTerm/releases/download/v0.1.0/HolonTerm-0.1.0-windows-x64-setup.exe) をダウンロードします。
2. 実行します。インストーラーはコード署名をしていないため、「Windows によって PC が保護されました」と表示されることがあります。「詳細情報」を選んでから「実行」を選びます。
3. スタートメニューから HolonTerm を起動します。

[ソースコードからビルド](https://github.com/nakaken0629/HolonTerm/blob/main/docs/how-to/build.md)することもできます（英語）。

## 動作環境

| OS | 条件 |
|---|---|
| macOS | 12 以降 |
| Windows | 10 バージョン 1809 以降。Windows に含まれる OpenSSH クライアントが必要 |
