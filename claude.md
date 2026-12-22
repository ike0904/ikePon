・C:\Users\ike09\.claude\claude.md 初回起動時と更新あり時は必ず読むこと。


・このclaude.md内の作業記録は、mdファイルの一番後ろにつけること。
作業記録は、上に行くほど新しく、下に行くほど古くすること。（目視しやすさを重視）
また、作業記録は、バージョンの中間値インクリメントもしくは左値インクリメントで消去すること。これは全プロジェクト共通なので、共通claude.mdにメモすること。

---


---

## 作業記録 (v2.1.0 / 2026-12-21)

### v2.1.1 ブザー音の修正（出力バッファの 0 クリア） ※プロンプト直接指示

- 下記の調査結果を受けて、利用者の選択（案 1）で修正のみ実施。ASIO 出力は戻していない。
- AudioEngine.cs: `ClearOutput()`（for ループで 0 を入れる）を追加し、ReadCore() の `Array.Clear(buffer, …)` 3 か所を置き換え。Array.Clear を使ってはいけない理由をコメントに記載。
- 検証（WASAPI 共有モードに一時切り替え、WasapiLoopbackCapture で実際の出力を録音、abc.ikp のパッド 1 を 5 秒再生して停止）:
  - v2.1.0: 再生中はピーク 0.99 で頭打ち。**停止後も 10ms 周期（100Hz）の同じ波形が鳴り続ける**（相関 0.997、RMS 0.375 で一定）。
  - v2.1.1: 再生中ピーク 0.80、停止後は完全な無音。
- 利用者の指摘どおり、v1.6.3〜v1.6.5 の「低遅延ワイヤレス（G733 等）で停止後もブザーが鳴り止まない」もこの不具合と考えられる（共有モードを通っていた）。当時のリサンプラー原因説・48kHz 原因説は誤りで、v1.6.5 の「排他 44.1kHz 優先」は共有モードを避けただけの回避策だった。
- Debug ビルド OK（警告 0）。settings.json は検証前に戻した（settings.json.bak_before_shared_test）。仕様書のバージョン履歴に追記。

**バージョン**: v2.1.0 → v2.1.1

### ASIO でブザー音になる原因を特定（ikePon のコード変更なし） ※プロンプト直接指示（2026-12-22）

- 要望: ikePon には反映しなくてよいが、一般的な ASIO で KORG 2ch 1bit Audio Device がブザー音になる理由を突き止めたい。
- **結論: ドライバでも ASIO でもなく、ikePon の AudioEngine.ReadCore() の不具合。**
  - NAudio の `SampleToWaveProvider` は byte[] を float[] に見せかけて（WaveBuffer）`Read(float[] buffer, …)` に渡す。`buffer.Length` は実際にはバイト数（6656）。
  - ReadCore() の先頭の `Array.Clear(buffer, offset, count)` は実際の型（byte）で動くので、**count バイト＝float 1/4 ぶんしか 0 にならない**。残り 3/4 には前回のデータが残り、その上に各パッドの音を `+=` で足すため、バッファ 1 回分（832 フレーム＝17ms）ごとに音が積み重なる → 57.7Hz 周期のブザー、かつレベルが上がり続ける。
- 検証（v2.0.7 を scratchpad の worktree でビルドし、ASIO に渡すデータを WAV に記録。abc.ikp のパッド 1 をキー送信で再生）:
  - 修正なし: ピーク 2.7 → 9.7 と増加し続ける。隣り合うバッファの相関 0.982、57.7Hz とその倍音が 89.2%。利用者の耳でもブザーを確認。
  - 0 にする処理を for ループにすると、ピーク 0.80（WASAPI と同じ）、相関 0.099、57.7Hz 成分 3.0%。
  - 検証プログラム（asioprobe）で 440Hz を直接 ASIO / NAudio AsioOut で鳴らすと、どちらもきれい（利用者が確認）。優先度低下・CPU 負荷・WASAPI 同時使用でもきれい。DAW も同じドライバで普段から問題なし。
- **今の v2.1.0 にも潜在**: `_wasapiOut.Init(this)`（WASAPI 共有。NAudio が内部で SampleToWaveProvider を挟む）、WaveOutEvent への切り替え時、排他で float32 が通った場合に同じことが起きる。普段の設定（排他・pcm24）は PcmOutputProvider が本物の float[] を使うので無事。
  - v2.0.5 で「共有 40ms で音がちゃんと鳴らない」、v1.6.3〜v1.6.5 の「WASAPI 共有でブザー」も、この不具合だった可能性が高い（当時は 48kHz の問題と判断していた）。
  - 直し方の案: ReadCore() の `Array.Clear(buffer, …)`（3 か所）を `for (int i = 0; i < count; i++) buffer[offset + i] = 0f;` にする。指示どおり今回は反映していない。
- 検証に使ったファイル: `tmp/asio_buzz_investigation/`（AsioTap.cs、v2.0.7 への計測コードの差分、asioprobe のソース、解析スクリプト）。
- 利用者の settings.json は検証前の状態に戻した（settings.json.bak_before_asio_test から復元）。worktree は削除済み。

### v2.1.0 リリース ※プロンプト直接指示

- 公開バージョン変更のため、v2.0.0〜v2.0.9 の作業記録を消去（内容は git 履歴・仕様書のバージョン履歴に残っている）。
- **マニュアル更新**: v2.0.0 も未公開のため、更新履歴の v2.0.0 の行を v2.1.0（2026-12-21）にまとめ、v2.0.x の変更を追記（終了確認、パッドのマウスカーソル、音声出力の安定性）。日英とも。
  - 表紙・タイトルを v2.1 に。3 章に「アプリの終了」、4.5 に「マウスカーソルの形」の表を追加。
  - ASIO は追加して削除したため、利用者から見た差分ではないので載せていない。Momentum Cache 関連の調査も同様。
- **画像更新**: メイン画面（日英）を Release exe で撮り直し（タイトルが v2.0.0 のままだったため）。abc.ikp を開いて U キーで BANK B に切り替えて撮影。撮影前の settings.json は settings.json.bak_before_shot210 に保存し、撮影後に復元。全体設定の画像は v2.0.0 と同じ見た目のため差し替えなし。
- **Release publish**: `dotnet publish -c Release`。`dist/ikePon210/`（ikePon.exe・libvlc/・ikePon_manual.pdf）と `dist/ikePon210.zip` を作成。ファイルバージョン 2.1.0.0、Release 実行でデバッグログが更新されないことを確認。
  dist 直下の publish の余り（ikePon.dll・runtimeconfig）は `tmp/dist_debug_leftovers/` へ移動。

**バージョン**: v2.0.9 → v2.1.0（Release publish 済み・git tag v2.1.0）
