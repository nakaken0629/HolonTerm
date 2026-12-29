---
title: Your first connections with HolonTerm
description: Connect to two practice servers and move between the windows.
---

In this tutorial you build HolonTerm, connect to two practice servers on your own machine, and move between the windows.

You need macOS, Unity 6000.4.2f1 and Docker (running). Get the source code first, then work in its folder:

```sh
git clone https://github.com/nakaken0629/HolonTerm.git
cd HolonTerm
```

## 1. Start the practice servers

```sh
docker/ssh-lab/up.sh
```

The last line shows an `ssh -F ... container-1` command. The servers are ready.

## 2. Build and start HolonTerm

Open the project in Unity and choose **HolonTerm > Build macOS**. When the build finishes:

```sh
open Build/HolonTerm.app
```

A terminal window appears, floating in cyberspace.

## 3. Connect to a server

In the HolonTerm window, go to the repository and connect:

```sh
cd /path/to/HolonTerm
ssh -F docker/ssh-lab/ssh_config container-1
```

A sphere appears in the distance with a cable running to it. The camera flies there, and the prompt `container-1:~$` is waiting inside.

## 4. Go one server further

From `container-1`, connect to the second server:

```sh
ssh container-2
```

The same thing happens again, one level deeper.

## 5. Look back without disconnecting

Press `Cmd+Option+Down`. You are back at `container-1`, and its title says it is read only. Press `Cmd+Option+Up` to return to `container-2`.

## 6. Disconnect

Type `exit` in `container-2`, then `exit` in `container-1`. Each window closes and the camera returns to the one before.

## 7. Clean up

```sh
docker compose -f docker/ssh-lab/compose.yaml down
```

You have connected through two servers and moved between their windows. Next, try [keeping several connections open](/how-to/keep-several-connections-open/).
