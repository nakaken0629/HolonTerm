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

## Linux

Packages for 64-bit Intel and AMD machines are provided from version 0.2.0. Download the file for your distribution from [GitHub Releases](https://github.com/nakaken0629/HolonTerm/releases/latest), then install it from the folder you saved it in.

Ubuntu 22.04 or later:

```sh
sudo apt install ./holonterm_*_amd64.deb
```

Fedora, and Red Hat Enterprise Linux 10 or a compatible distribution:

```sh
sudo dnf install ./holonterm-*.x86_64.rpm
```

Start HolonTerm from the applications menu, or run `holonterm`. To update, install the newer file the same way. To remove it, run `sudo apt remove holonterm` or `sudo dnf remove holonterm`.

You can also [build it from the source code](https://github.com/nakaken0629/HolonTerm/blob/main/docs/how-to/build.md).

## Requirements

| OS | Requirement |
|---|---|
| macOS | 12 or later |
| Windows | 10 version 1809 or later, with the OpenSSH Client that Windows includes |
| Linux | x86-64 with a graphical desktop, OpenGL and glibc 2.35 or later. Red Hat Enterprise Linux 9 is too old |
