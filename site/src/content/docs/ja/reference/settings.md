---
title: 設定
description: HolonTerm が次の起動まで覚えておく項目と、保存先のファイル。
---

HolonTerm は、文字の大きさと、ウィンドウ表示かフルスクリーン表示かを覚えます。起動時に読み込み、終了時に保存します。

## ファイル

ファイルはユーザーごとにあります。

| OS | 場所 |
|---|---|
| macOS | `~/.config/holonterm/settings` |
| Linux | `$XDG_CONFIG_HOME/holonterm/settings`。`XDG_CONFIG_HOME` が未設定なら `~/.config/holonterm/settings` |
| Windows | `%APPDATA%\HolonTerm\settings` |

ファイルには、1行に1つの `キー = 値` を書きます。

```
font_scale = 1.21
window_mode = window
```

| キー | 値 | 標準 |
|---|---|---|
| `font_scale` | 標準の大きさに対する文字の倍率。`0.5` から `2.5` まで。小数点は `.` | `1` |
| `window_mode` | `window` または `fullscreen` | `window` |

## 動作

- ファイルがない、読めない、値が不正な場合は、標準の値になります。
- 終了するとファイル全体が置き換わるため、手で追加したコメントなどの行は消えます。
- HolonTerm の実行中にファイルを変更しても、終了時に上書きされます。
- 強制終了やクラッシュのときは保存されません。
- 複数の HolonTerm を起動した場合は、最後に終了したものの設定が残ります。
- ウィンドウの大きさと位置は、このファイルには保存されません。
