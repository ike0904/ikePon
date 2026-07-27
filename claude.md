・C:\Users\ike09\.claude\claude.md 初回起動時と更新あり時は必ず読むこと。


・このclaude.md内の作業記録は、mdファイルの一番後ろにつけること。
作業記録は、上に行くほど新しく、下に行くほど古くすること。（目視しやすさを重視）
また、作業記録は、バージョンの中間値インクリメントもしくは左値インクリメントで消去すること。これは全プロジェクト共通なので、共通claude.mdにメモすること。

---

・スタンバイ画像がいつの間にかフェードインしなくなっている。（パッと出る）

・ALL FADE と PAUSEのフォントサイズがALL CUT,FULL SCR,DISPLAYの横並びより少し小さい気がする。サイズを合わせて。


---

## 作業記録 (v1.7.1 / 2026-07-27)

### スタンバイ画像フェードイン復活（MovieWindow.xaml.cs）

**根本原因**: v1.5.2 の VLC 白地フラッシュ対策で `StopVideo()` が `ShowStandby(immediate: true)` に変更され、フェードインが消えた。
また `ShowStandby(false)` は `_fgStandbyLayer.Opacity=0`（レイヤー透明）からのフェードインだったため、VLC 描画が透けるリスクがあった。

**修正内容**:
- `ShowStandby(false)` の設計を変更: レイヤー全体ではなく**画像の Opacity**をフェードアニメーション対象に変更。
  レイヤーは常に即時不透明（opacity=1）→ VLC 白地フラッシュを防ちつつ、画像が黒背景上でフェードイン。
- `StopVideo()` を `ShowStandby(immediate: false)` に変更し、手動停止時もフェードインするよう復元。
- `SetStandbyImageOpacity()` ヘルパーを追加。
- `StartStandbyFadeIn()` / `StandbyFadeIn_Tick()` / `StopStandbyFadeIn()` を画像 Opacity 制御に変更。
- `CacheFgWin()`: `_fgStandbyImage` の初期 Opacity を `StandbyImage.Opacity` と同期。
- フェードアウト完了後・静止画・ビデオなし・ビデオトラックなし等の各ケースで `SetStandbyImageOpacity(1.0)` を明示的に追加。

### ALL FADE / PAUSE フォントサイズ統一（MainWindow.xaml）

- ALL FADE / PAUSE: `FontSize="13"` → `FontSize="14"` に変更（ALL CUT/FULL SCR/DISPLAY と統一）

**バージョン**: v1.7.0 → v1.7.1（Debug ビルド済み）

---

## 作業記録 (v1.7.0 / 2026-07-24)

### ALL CUT が映像フェードを止めない不具合修正（MainWindow.xaml.cs）

**根本原因**: `ExecutePanic()` の早期リターン条件に `!_movieCtrl.IsFading` が含まれていなかった。
一時停止中 MOV パッドへの右クリック FadeOut → 音声は v1.6.12 修正で `Paused→Idle` 即移行、各インデックスも -1 となり ALL CUT を押しても早期リターンしてしまっていた。

**修正内容**:
- `ExecutePanic()` 早期リターン条件に `&& !_movieCtrl.IsFading` を追加（MainWindow.xaml.cs）

### フェード中に最終フレーム到達時の音声継続修正（MovieWindow.xaml.cs / MovieController.cs / MainWindow.xaml.cs）

**Bug 2a – FreezeLastFrame 中**: フェード開始時に `_currentMoviePadIndex = -1` がセットされるため、`OnVideoFreezeAtEnd()` が早期リターンし音声がカットされなかった。
**Bug 2b – Stop/Loop 中**: `OnMediaEnded()` default case にフェード終端イベントが存在せず音声継続した。

**修正内容**:
- `MovieWindow` に `VideoEndedWhileFading` イベントを追加。`OnMediaEnded` default case で `_fadeTimer != null` の場合に発火。
- `MovieController` でイベントをフォワード（購読/解除も OpenDisplay/CloseDisplay に組み込み）。
- `MainWindow` で `OnVideoFreezeAtEnd()` を修正: `_currentMoviePadIndex < 0` のとき `FindFadingMoviePad()` でフォールバック検索。
- `MainWindow` に `OnVideoEndedWhileFading()` ハンドラを追加: FadingOut の Movie パッドを `StopImmediate()`。
- `FindFadingMoviePad()` ヘルパーを追加。

### マニュアル更新（v1.6.0→v1.7.0 差分）・PDF 生成・Release publish

- 表紙・各セクションのバージョン表記を v1.7.0 に更新
- 映像ウィンドウ 16:9 自動維持の記述を追加（JA/EN）
- 連打防止時間デフォルトを 500ms → 100ms に更新
- WASAPI レイテンシ設定行を削除（設定画面テーブル）
- FreezeLastFrame の一時停止/再開挙動をマニュアルに反映（右クリックメニュー）
- v1.7.0 更新履歴を追記（JA/EN）
- `python gen_pdf.py` で PDF 生成 → dist/ に自動コピー
- `dotnet publish -c Release` でシングルファイル Release 済み（警告 0 / エラー 0）

**バージョン**: v1.6.13 → v1.7.0（Release publish 済み）
