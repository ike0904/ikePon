・C:\Users\ike09\.claude\claude.md 初回起動時と更新あり時は必ず読むこと。


・このclaude.md内の作業記録は、mdファイルの一番後ろにつけること。
作業記録は、上に行くほど新しく、下に行くほど古くすること。（目視しやすさを重視）
また、作業記録は、バージョンの中間値インクリメントもしくは左値インクリメントで消去すること。これは全プロジェクト共通なので、共通claude.mdにメモすること。

---

・スタンバイ画像がいつの間にかフェードインしなくなっている。（パッと出る）

・ALL FADE と PAUSEのフォントサイズがALL CUT,FULL SCR,DISPLAYの横並びより少し小さい気がする。サイズを合わせて。


---

## 作業記録 (v1.7.9 / 2026-12-06)

### TALK まわりのレイアウト・トークボタンモードの移設 ※プロンプト直接指示

- **TALK と MOV/BGM の仕切りを削除**: 両フェーダーの境界側の枠線・角丸を消し、1 つの枠としてつなげた（`VFaderControl.JoinBorder()`）。
- **TALK ボタンを正方形（66×66）に**: 「TALK」を上下中央に、キー表示 `L` は右下のまま。
- **TALK スライダーを上下中央寄せ**: 上だけ縮めていた（Margin 上 36）のを上下 18 ずつに変更（少し上に移動）。
- **全体設定からトークボタンモードを削除**し、**TALK ボタンの右クリックメニュー**へ移設（「押すたびにON/OFF切り替え」「押している間だけON」、選択中に ✓）。選択は AppSettings に保存。
- 「押している間だけON」モードでは画面の TALK ボタンもマウスを押している間だけ ON（L キー・フットスイッチと OR）。
- 仕様書を更新。

**バージョン**: v1.7.8 → v1.7.9（Debug ビルド済み）

---

## 作業記録 (v1.7.8 / 2026-12-03)

### TALK の PC キー割り当て・トークボタンモード ※プロンプト直接指示

- **L キー = TALK**。確認メッセージ表示中も有効。MovieWindow アクティブ時も対象キーに追加。
- **TALK ボタン**: 列幅 0.8→0.9 倍、ボタンを列幅いっぱいに広げ、右下に ESC 等と同じスタイルのキー表示 `L` を追加。
- **フットスイッチモード → トークボタンモード** に改名し、MIDI 設定から独立（PA セパレートモードの直下）。`AppSettings.TalkButtonMode`。L キーとフットスイッチ共通。
- **競合時の事故防止**（押している間だけON）: L とフットスイッチは OR（どちらか押下中は ON）。両方離したらホールド前の状態に戻す。ホールド中は画面ボタン・MIDI ノートを無効化。L のオートリピート無視、L 押下中にウィンドウ非アクティブ化で解放扱い、設定変更時は全ホールド解除。
- 仕様書を更新。

**バージョン**: v1.7.7 → v1.7.8（Debug ビルド済み）

---

## 作業記録 (v1.7.7 / 2026-12-03)

### MIDI モニターの表示位置変更 ※プロンプト直接指示

- MIDI モニターを上部バー（LOCK の左）から**メニューバー（ファイル/編集の行）の右端**へ移動。上部バーの列構成は v1.7.5 以前に戻した。
- 仕様書を更新。

**バージョン**: v1.7.6 → v1.7.7（Debug ビルド済み）

---

## 作業記録 (v1.7.6 / 2026-12-03)

### MIDI モニター追加 ※プロンプト直接指示

- 上部バーの LOCK ボタン左に MIDI モニター（`MidiMonitor`）を新設。受信ノート/CC と割り当て機能を表示し、5 秒で消去。
- 非対応ノート/CC は「割り当てなし」、ピックアップ待ちは画面値を併記、オクターブ補正値も併記。ノートオフは表示しない。
- インフォメーション欄（確認メッセージと共用）とは別表示にして、確認中のメッセージを上書きしないようにした。
- MidiController の各ディスパッチが割り当て機能名を返すよう変更し、`MessageMonitored` イベントを追加。
- 仕様書を更新。

**バージョン**: v1.7.5 → v1.7.6（Debug ビルド済み）

---

## 作業記録 (v1.7.5 / 2026-12-03)

### MIDI キーボードモード実装 ※プロンプト直接指示（claude.md の案＋相談結果）

- **キーボードモードのノートマップ**（C4=60）: C3〜C5 白鍵=パッド1〜15、Bb4/D5=パッド16、C#3=TALK、F#3/G#3/A#3=ALL CUT/ALL FADE/PAUSE、C#4/D#4=バンク前/次（循環）、F5〜C6=バンク1〜8、C2〜B2=MOV/BGM・SE・MASTER の M1/M2/M3/MU。
- **CC**: CC1→TALK、CC7→MASTER、CC64→TALK（フットスイッチ）を追加。CC はパッド/キーボード両モードで有効。
- **ピックアップ方式**: 全フェーダーの CC 入力を、画面値に到達/またぐまで無視（両モード共通）。画面操作・メモリ移動・プロジェクト読込で再ピックアップ待ち。
- **既存不具合修正**: MIDI CC でフェーダーが画面上だけ動き、音量に反映されていなかった（Value セッターがイベントを抑制していた）。SmoothMoveTo(…, 0) で反映するよう修正。
- **設定**: MIDI入力モードの下に「オクターブ補正（-2〜+2、パッド時グレーアウト）」「フットスイッチモード（押すたびに切り替え／押している間だけON）」を追加。後者は ON 中、画面ボタン・MIDI からの TALK トグルを無効化。
- MIDI ノート 55/68 の TALK トグルを専用イベント（TalkTriggered）に整理。
- 仕様書を更新。

**バージョン**: v1.7.4 → v1.7.5（Debug ビルド済み）

---

## 作業記録 (v1.7.4 / 2026-12-03)

### ※プロンプト直接指示

- **MIDI ノート 55 に TALK トグルを割り当て**（従来の 68 もそのまま有効）。MidiController に `NoteTalk = 55` を追加。仕様書のノートマップを更新。

**バージョン**: v1.7.3 → v1.7.4（Debug ビルド済み）

---

## 作業記録 (v1.7.3 / 2026-12-03)

### ※プロンプト直接指示

- **MOV/BGM ラベル**: 「MOV」をパッドの MOV バッジと同色（#9A4ACC）に。`VFaderControl.SetLabelRuns()` を追加。
- **最近使ったファイル(U)**: ファイルメニュー「開く」の直下に追加。右側サブメニューに最大 10 件表示。開く/保存時に履歴更新（`AppSettings.RecentProjectFiles`）。未保存確認は「開く」と同じ流れ。存在しないファイルは選択時に履歴から削除。メニューテンプレートに SubmenuHeader 用の右矢印・右側ポップアップを追加。
- **MIDI入力モード**: 全体設定の MIDI入力デバイス直下に「パッド / キーボード」を追加（`AppSettings.MidiInputMode`）。パッド=従来通り。キーボードは次フェーズで相談（現状は受信を無視）。
- 仕様書を更新。

**バージョン**: v1.7.2 → v1.7.3（Debug ビルド済み）

---

## 作業記録 (v1.7.2 / 2026-12-03)

### TALK 機能（BGM/MOVIE の声帯域カット）追加 ※プロンプト直接指示

- **ミキサー構成変更**: MOVIE と BGM フェーダーを「MOV/BGM」に一本化（音量・MU 共通）。左端を TALK フェーダーに変更。
- **TALK フェーダー**: 値 0〜127（既定 0）・数値表示あり。列幅 0.8 倍、スライダー長・幅を一回り小さく。100 白目盛り・メモリ機能なし。
- **TALK ボタン**: M1〜M3/MU の代わりにメモリボタン約 1.5 倍の大ボタンを配置。MU の青版。ON で枠黄色。
- **音声処理（AudioEngine）**: BGM/MOVIE を音楽バスに集約し、ピーキング EQ（中心 1.5kHz、Q=0.6、127 で -15dB）を適用。カット量は 150dB/秒で滑らかに追従。SE は対象外。PA セパレート時も L（音楽）側に適用。
- **プロジェクト互換**: `ProjectData.MixerLayout` を追加。旧ファイル読込時は旧 MOVIE フェーダー値を破棄し TALK=0、MOV/BGM は旧 BGM 値を使用。
- **MIDI**: CC16 → TALK、CC17 → MOV/BGM。ノート 68 → TALK トグル、72/76/80 は無効。
- 仕様書（docs/ikePon仕様書.md）を更新。
- TALK ON/OFF 状態はプロジェクトに保存しない（フェーダー位置のみ）。

**バージョン**: v1.7.1 → v1.7.2（Debug ビルド済み）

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
