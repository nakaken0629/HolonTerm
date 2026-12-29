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

## Linux

64 ビットの Intel / AMD マシン向けのパッケージを、バージョン 0.2.0 から提供します。お使いのディストリビューション向けのファイルを [GitHub Releases](https://github.com/nakaken0629/HolonTerm/releases/latest) からダウンロードし、保存したフォルダでインストールします。

Ubuntu 22.04 以降:

```sh
sudo apt install ./holonterm_*_amd64.deb
```

Fedora、Red Hat Enterprise Linux 10 とその互換ディストリビューション:

```sh
sudo dnf install ./holonterm-*.x86_64.rpm
```

アプリケーションのメニューから HolonTerm を起動するか、`holonterm` を実行します。アップデートは、新しいファイルを同じ手順でインストールします。削除するには `sudo apt remove holonterm` または `sudo dnf remove holonterm` を実行します。

[ソースコードからビルド](https://github.com/nakaken0629/HolonTerm/blob/main/docs/how-to/build.md)することもできます（英語）。

## 動作環境

| OS | 条件 |
|---|---|
| macOS | 12 以降 |
| Windows | 10 バージョン 1809 以降。Windows に含まれる OpenSSH クライアントが必要 |
| Linux | グラフィカルなデスクトップ、OpenGL、glibc 2.35 以降がある x86-64。Red Hat Enterprise Linux 9 は glibc が古いため非対応 |
