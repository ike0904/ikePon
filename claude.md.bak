・C:\Users\ike09\.claude\claude.md 初回起動時と更新あり時は必ず読むこと。


・このclaude.md内の作業記録は、mdファイルの一番後ろにつけること。
作業記録は、上に行くほど新しく、下に行くほど古くすること。（目視しやすさを重視）
また、作業記録は、バージョンの中間値インクリメントもしくは左値インクリメントで消去すること。これは全プロジェクト共通なので、共通claude.mdにメモすること。

---


---

## 作業記録 (v2.1.0 / 2026-12-21)

### ASIO でブザー音になる原因の調査（途中・コード変更なし） ※プロンプト直接指示（2026-12-22）

- 要望: ikePon には反映しなくてよいが、一般的な ASIO で KORG 2ch 1bit Audio Device がブザー音になる理由を突き止めたい。
- 検証プログラム（セッションの scratchpad にある asioprobe。ASIO を直接呼ぶ方法と NAudio AsioOut の 2 通り）で分かったこと:
  - ドライバの仕様: 48kHz、Int32LSB、バッファ 832 フレーム固定（約 17ms）、OutputReady 対応、TimeInfo 非対応。
  - 無音時の呼び出し間隔は 17ms で乱れなし。CPU 全コアに負荷をかけても、WASAPI 共有と同時に使っても変わらない → タイミングの問題ではない。
  - ikePon v2.0.7 の Read() は MMCSS 登録に失敗し（err=1552）、代わりに Thread.Priority=Highest を設定していた。このため ASIO のコールバックスレッドの優先度が 18 から 2 に**下がっていた**（ブザーの原因かは未確認）。
  - 440Hz を音を出して鳴らすテスト: ASIO を直接呼ぶ方法は再生できた（聞こえ方は未確認）。NAudio の方法は「Used by another ASIO host」（DAW 起動のため）で中断。
  - 利用者の DAW は、普段から同じ KORG の ASIO ドライバで問題なく鳴っている → ドライバ自体は正常。原因はアプリ側（NAudio AsioOut、または ikePon v2.0.7 での使い方）に絞られる。
- 次回: 利用者に聞いてもらいながら、直接呼ぶ方法と NAudio の方法の 440Hz を比べる（DAW を閉じてから）。

### v2.1.0 リリース ※プロンプト直接指示

- 公開バージョン変更のため、v2.0.0〜v2.0.9 の作業記録を消去（内容は git 履歴・仕様書のバージョン履歴に残っている）。
- **マニュアル更新**: v2.0.0 も未公開のため、更新履歴の v2.0.0 の行を v2.1.0（2026-12-21）にまとめ、v2.0.x の変更を追記（終了確認、パッドのマウスカーソル、音声出力の安定性）。日英とも。
  - 表紙・タイトルを v2.1 に。3 章に「アプリの終了」、4.5 に「マウスカーソルの形」の表を追加。
  - ASIO は追加して削除したため、利用者から見た差分ではないので載せていない。Momentum Cache 関連の調査も同様。
- **画像更新**: メイン画面（日英）を Release exe で撮り直し（タイトルが v2.0.0 のままだったため）。abc.ikp を開いて U キーで BANK B に切り替えて撮影。撮影前の settings.json は settings.json.bak_before_shot210 に保存し、撮影後に復元。全体設定の画像は v2.0.0 と同じ見た目のため差し替えなし。
- **Release publish**: `dotnet publish -c Release`。`dist/ikePon210/`（ikePon.exe・libvlc/・ikePon_manual.pdf）と `dist/ikePon210.zip` を作成。ファイルバージョン 2.1.0.0、Release 実行でデバッグログが更新されないことを確認。
  dist 直下の publish の余り（ikePon.dll・runtimeconfig）は `tmp/dist_debug_leftovers/` へ移動。

**バージョン**: v2.0.9 → v2.1.0（Release publish 済み・git tag v2.1.0）
