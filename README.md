# holoterm

電脳空間にウィンドウが浮かぶ、サイバーパンク風ターミナルアプリ（Unity 製・開発中）。

## 現状
macOS でローカルシェルを 1 ウィンドウで開ける。ウィンドウは電脳空間に浮かび、開閉の演出がある。

ローカルシェル (zsh / bash) で `ssh` や `telnet` を実行すると新しいウィンドウが開き、接続を抜けると閉じて元のウィンドウに戻る。

- 日本語入力に対応 (変換中の文字はカーソル位置に表示)
- スクロール: マウスホイール / トラックパッド、`Shift+PageUp/Down`、`Cmd+↑/↓` (5000 行まで保持。`less` や `vim` では矢印キーとして送る)
- アプリのウィンドウの大きさに合わせて桁数と行数が変わる。文字の大きさは `Cmd +` / `Cmd -` / `Cmd 0`
- 接続に失敗した場合は、エラーを表示したまま残る (Enter で閉じる)
- `Cmd+W` で接続先のウィンドウを強制的に閉じる
- `ssh host command` のようなシェルを開かない呼び出しは、元のウィンドウで実行する
- 接続先でさらに `ssh` した場合は、同じウィンドウ内で動く
- `telnet` は macOS に標準で入っていないため、別途インストールが必要設計と今後の予定は [docs/design.md](docs/design.md) を参照。

## 必要なもの
- macOS
- Unity 6000.4.2f1
- Xcode Command Line Tools（ネイティブプラグインを作り直す場合）

## ビルドと実行
Unity でプロジェクトを開き、メニューの `holoterm > macOS ビルド` を実行すると `Build/holoterm.app` ができる。

```sh
native/build.sh   # PTY プラグインを作り直す
tests/run.sh      # エミュレータと PTY のテスト
```

## ssh 接続のテスト

テスト用のサーバーを 5 個起動できる。[docker/ssh-lab/README.md](docker/ssh-lab/README.md) を参照。
