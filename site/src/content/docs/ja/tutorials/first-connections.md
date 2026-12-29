---
title: はじめての接続
description: 2台の練習用サーバーに接続して、ウィンドウを行き来します。
---

このチュートリアルでは、HolonTerm をビルドし、自分のマシン上の練習用サーバー2台に接続して、ウィンドウを行き来します。

macOS、Unity 6000.4.2f1、起動中の Docker が必要です。まずソースコードを取得し、そのフォルダで作業します。

```sh
git clone https://github.com/nakaken0629/HolonTerm.git
cd HolonTerm
```

## 1. 練習用サーバーを起動する

```sh
docker/ssh-lab/up.sh
```

最後の行に `ssh -F ... container-1` というコマンドが表示されれば、準備完了です。

## 2. HolonTerm をビルドして起動する

このフォルダを Unity で開き、メニューの **HolonTerm > Build macOS** を選びます。ビルドが終わったら、次を実行します。

```sh
open Build/HolonTerm.app
```

電脳空間に浮かぶターミナルウィンドウが現れます。

## 3. サーバーに接続する

HolonTerm のウィンドウで、ソースコードのフォルダに移動して接続します。

```sh
cd /path/to/HolonTerm
ssh -F docker/ssh-lab/ssh_config container-1
```

奥に球体が現れ、ケーブルがつながります。カメラがそこへ移動すると、中で `container-1:~$` のプロンプトが待っています。

## 4. さらに先のサーバーへ

`container-1` から、2台目に接続します。

```sh
ssh container-2
```

同じ演出が、もう一段奥で起こります。

## 5. 接続を切らずに戻って見る

`Cmd+Option+↓` を押すと `container-1` に戻ります。タイトルには閲覧のみ（read only）と表示されます。`Cmd+Option+↑` で `container-2` に戻ります。

## 6. 切断する

`container-2` で `exit`、続けて `container-1` でも `exit` を入力します。ウィンドウが閉じるたびに、カメラは1つ手前に戻ります。

## 7. 後片付け

```sh
docker compose -f docker/ssh-lab/compose.yaml down
```

これで、2台のサーバーを経由して接続し、ウィンドウを行き来できました。次は[複数の接続を開いたままにする](/ja/how-to/keep-several-connections-open/)を試してください。
