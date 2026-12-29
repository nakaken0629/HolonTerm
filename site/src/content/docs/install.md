---
title: Install
description: How to get HolonTerm.
---

HolonTerm is in early development. Download the latest version from [GitHub Releases](https://github.com/nakaken0629/HolonTerm/releases/latest).

## macOS

With [Homebrew](https://brew.sh):

```sh
brew install --cask nakaken0629/tap/holonterm
```

Update later with `brew upgrade --cask holonterm`.

Without Homebrew:

1. Download [HolonTerm-0.1.0-macos.zip](https://github.com/nakaken0629/HolonTerm/releases/download/v0.1.0/HolonTerm-0.1.0-macos.zip). It runs on Apple silicon and Intel Macs.
2. Open the zip and move HolonTerm to the Applications folder.
3. Open HolonTerm.

## Windows

1. Download [HolonTerm-0.1.0-windows-x64-setup.exe](https://github.com/nakaken0629/HolonTerm/releases/download/v0.1.0/HolonTerm-0.1.0-windows-x64-setup.exe).
2. Run it. The installer is not code-signed, so Windows may show "Windows protected your PC". Choose **More info**, then **Run anyway**.
3. Start HolonTerm from the Start menu.

You can also [build it from the source code](https://github.com/nakaken0629/HolonTerm/blob/main/docs/how-to/build.md).

## Requirements

| OS | Requirement |
|---|---|
| macOS | 12 or later |
| Windows | 10 version 1809 or later, with the OpenSSH Client that Windows includes |
