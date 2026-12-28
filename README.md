# holoterm

電脳空間にウィンドウが浮かぶ、サイバーパンク風ターミナルアプリ（Unity 製・開発中）。

## 現状
macOS でローカルシェルを 1 ウィンドウで開ける。ウィンドウは電脳空間に浮かび、開閉の演出がある。設計と今後の予定は [docs/design.md](docs/design.md) を参照。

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
