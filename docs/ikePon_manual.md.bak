<div style="page-break-after: always; text-align: center; padding-top: 55mm;">
<p style="font-size: 26pt; font-weight: bold; color: #1a1a2e; margin: 0 0 24px;">ikePon</p>
<p style="font-size: 13pt; color: #333; margin: 0 0 16px;">ユーザーマニュアル / User Manual</p>
<p style="font-size: 11pt; color: #888; margin: 0 0 32px;">v2.1.0</p>
<p style="font-size: 10pt; color: #555; margin: 0;">日本語マニュアルは次のページから始まります。</p>
<p style="font-size: 10pt; color: #555; margin: 0;">English manual starts on the second half of this document.</p>
</div>

# ikePon v2.1 ユーザーマニュアル

---

## 1. アプリケーション概要

**ikePon** は、イベント・ステージ現場向けのポン出しアプリです。

- 最大 8 バンク × 16 パッド（計 128 ファイル）の登録に対応
- 動画・静止画の表示に対応（動画を音無しで流し、BGM と同時に使うことも可能）
- パッド個別に音量・ループ・フェードイン・フェードアウトを設定可能
- MOV/BGM（動画・BGM）、SE で個別に音量調整が可能
- TALK 機能で BGM・動画の声の帯域を下げ、MC やアナウンスを聞き取りやすくできる
- イベントで PA 側での音量調整がしやすいよう、BGM・動画と SE をそれぞれステレオ出力の L と R に割り振る PA セパレートモード搭載
- マウスでの操作、キーボードショートカットに加えて、MIDI コントローラー（パッド型・キーボード型）での操作に対応

| 項目 | 仕様 |
|:---|:------|
| 対応 OS | Windows 10/11 x64 |
| 動作要件 | .NET 9 デスクトップランタイム（[ダウンロード](https://dotnet.microsoft.com/ja-jp/download/dotnet/9.0)）<br>※ 未インストールの場合、初回起動時に自動でダウンロード＆インストールの確認が表示されます |
| 開発環境 | C# / WPF / .NET 9 |
| オーディオエンジン | NAudio（WASAPI Shared モード） |
| 映像エンジン | LibVLCSharp |
| プロジェクトファイル | `.ikp`（JSON 形式） |
| 設定ファイル | `%APPDATA%\ikePon\settings.json` |

<div style="page-break-before: always;"></div>

## 2. 画面構成

![メイン画面](pic/メイン画面.png)

画面は大きく **5 つのエリア** に分かれています。

| エリア | 場所 | 内容 |
|:---|:---|:---------|
| メニューバー | 最上部 | ファイル操作・編集・設定。右端に MIDI モニター（13.8 参照） |
| グローバルエリア | メニュー直下 | ALL CUT, ALL FADE, PAUSE, LOCK, FULL SCR, DISPLAY の 6 ボタンとインフォメーション表示 |
| KEYPAD | 左側 | 4×4 パッドボタン（1 バンクあたり 16 個） |
| BANK | 右上 | バンク A〜H の切り替えボタン |
| MIXER | 右下 | TALK, MOV/BGM, SE, MASTER の 4 本フェーダー |

<div style="page-break-before: always;"></div>

## 3. メニュー操作

プロジェクトファイル（`.ikp`）に全パッドのファイル登録情報・バンク設定・ミキサー値を保存します。

| 操作 | メニュー | ショートカット |
|:---|:---|:---|
| 新規プロジェクト | ファイル → 新規プロジェクト | `Ctrl+N` |
| プロジェクトを開く | ファイル → 開く... | `Ctrl+O` |
| 最近使ったファイル | ファイル → 最近使ったファイル | — |
| 上書き保存 | ファイル → 上書き保存 | `Ctrl+S` |
| 名前を付けて保存 | ファイル → 名前を付けて保存... | — |
| 元に戻す | 編集 → 元に戻す | `Ctrl+Z` |
| やり直し | 編集 → やり直し | `Ctrl+Y` |
| 全体設定を開く | 設定 → 全体設定... | `Ctrl+E` |

**最近使ったファイル：** 最近開いた・保存したプロジェクトを最大 10 件、新しい順に表示します。存在しないファイルを選ぶと、一覧から削除されます。

**アプリの終了：** ウィンドウの × ボタン、または ファイル → 終了 で、インフォメーション欄に終了の確認が表示されます。`Y` で終了、`N` でキャンセルです。
未保存の変更があるときは警告色で「保存せずに終了しますか？」と表示されます。確認中に `Ctrl+S` で保存すると、通常の確認に切り替わります。

**ヒント：** `.ikp` ファイルをメインウィンドウにドラッグ＆ドロップして開くことができます。また、拡張子ikpを関連付けすることにより、`.ikp` ファイルのダブルクリックで ikePon が起動してプロジェクトを直接読み込めます。

<div style="page-break-before: always;"></div>

## 4. パッドの設定と登録

### 4.1 ファイルの登録

音声・動画・静止画ファイルを **パッドにドラッグ＆ドロップ** するか、パッドを **右クリック → 詳細設定...** でファイルを選択します。

対応フォーマット：

| 種別 | 拡張子 |
|:---|:---|
| 音声 | `.mp3` `.wav` `.flac` `.ogg` `.aac` `.m4a` |
| 動画 | `.mp4` `.mov` `.mkv` `.avi` `.wmv` |
| 静止画 | `.jpg` `.jpeg` `.png` `.bmp` `.gif` `.webp` `.tiff` `.tif` |

動画ファイルを登録するとカテゴリが自動的に **MOV**（音声の入っていない動画は **PIC**）、静止画ファイルを登録すると **PIC** に設定されます。

| カテゴリ | 内容 |
|:---|:---------|
| MOV | 動画（映像と音声） |
| PIC | 静止画、または音無しの動画（映像のみ）。BGM と同時に出せる |
| BGM | 音楽・環境音など |
| SE | 効果音 |

- 静止画は PIC 固定です（変更できません）
- 動画は MOV, PIC, BGM, SE のどれにでも変更できます。PIC にすると音を出さずに映像だけを流すので、BGM を流しながら背景映像を出す、といった使い方ができます
- 音声ファイルは BGM, SE, MOV から選べます

### 4.2 パッド詳細設定ダイアログ

パッドを **右クリック → 詳細設定...** で開きます。

![パッド詳細設定](pic/パッド詳細設定.png)

| 項目 | 説明 |
|:---|:----------|
| ファイル名（フルパス） | 登録されているファイルのパス。別ファイルへの変更は D&D で可。`×` でクリア |
| カテゴリ | `MOV`, `BGM`, `SE`, `PIC` から選択（PIC は静止画・動画のみ。静止画は PIC 固定）。カテゴリを切り替えて戻すと、「再生終了位置での挙動」「再生中タップ」の選択も元に戻ります |
| 表示名 | パッド上に表示する名前（空欄ならファイル名） |
| パッド背景色 | 8 色から選択（初期値：ダークグレー） |
| 音量 | このパッドのみの音量（100% = 標準、0〜500%）。PIC は音が出ないため設定不可 |
| 再生開始位置 | 途中から再生する場合の開始タイムスタンプ。通常時は `0.00.00`  |
| 再生終了位置 | 途中で終了する場合のタイムスタンプ（空欄 = ファイル末尾）。MOV, PIC の動画は再生開始位置と同じ値にもでき、そのフレームで止めた静止画として表示します（4.3 参照） |
| ループ再生開始位置 | ループ時の折り返し先（空欄 = 先頭から） |
| フェードイン | `OFF`, `ON`。再生開始時に映像・音声をフェードインします。時間は全体設定の「フェードイン時間」で一括指定 |
| 再生終了位置での挙動 | `そのまま終了`, `フェードアウト`, `最終フレームで停止`（MOV, PIC の動画のみ）, `ループ`（SE・静止画以外） |
| 再生中タップ | `フェードアウト`, `カットアウト`, `一時停止・再開`（SE は選択不可） |

再生開始位置・再生終了位置・ループ再生開始位置は、マウスのドラッグ・ホイールで **1 秒単位**（`Shift` を押しながらで **10 秒単位**）で調整できます。

「再生終了位置での挙動」のフェードアウトが再生開始位置（フェードイン ON のときはフェードインの終わり）と重なる場合は、フェードアウト・フェードイン ON は選べません（警告が表示されます）。

### 4.3「再生終了位置での挙動」の動作

| 設定 | 動作 |
|:---|:---------|
| そのまま終了 | 再生終了後、スタンバイ画像に戻る（BGM は無音になる） |
| フェードアウト | 再生終了位置（空欄ならファイル末尾）からフェードアウト時間だけ手前でフェードアウトを始め、再生終了位置でちょうど消える（映像・音声とも）。フェードアウト時間は全体設定で指定 |
| 最終フレームで停止 | 最終フレームで静止して映像を表示し続ける（MOV, PIC の動画のみ）。パッドは黄色点滅状態になる |
| ループ | ループ再生開始位置（または先頭）に戻って繰り返す（SE・静止画以外で有効）。動画を PIC にしたときの初期値 |

MOV, PIC の動画で再生開始位置と再生終了位置を同じにすると、そのフレームで止めた静止画として表示できます。
この場合「再生終了位置での挙動」は「最終フレームで停止」に固定されます。
0:00.00 は指定できないため、先頭のフレームは 0:00.01 などを指定してください。

### 4.4 パッドの並べ替え（D&D 入れ替え）

アイドル状態のパッドをクリックしたままドラッグすると、別のパッドへ設定を丸ごと入れ替えることができます。LOCK ON 時は無効です。

### 4.5 パッドボタンの見方

![パッドボタンの見方](pic/pad_anatomy.png){width=100%}

左上の **カテゴリバッジ** はパッドのカテゴリを示します（待機中にタップするとカテゴリが切り替わります）：

| バッジ | カテゴリ |
|:---|:---------|
| MOV | MOVIE（動画） |
| PIC | PICTURE（静止画、または音無しの動画） |
| BGM | BGM（音楽・環境音など） |
| SE | SE（効果音：常に最初から再再生） |

バッジのタップでの切り替え順は、動画が MOV → PIC → BGM → SE → MOV、音声ファイルが MOV → BGM → SE → MOV です（静止画は PIC のまま変わりません）。カテゴリごとに「再生終了位置での挙動」「再生中タップ」の設定を覚えていて、一周して戻ると元の設定に戻ります（アプリ起動中のみ）。

カテゴリバッジの右の **色つきの丸** は再生中タップ設定を示します（色は ALL CUT, ALL FADE, PAUSE ボタンと対応。SE カテゴリ時は非表示）：

| 表示 | 再生中タップ設定 |
|:---|:---------|
| 赤丸に C | カットアウト（即座に停止） |
| 青丸に F | フェードアウト（デフォルト） |
| 緑丸に P | 一時停止・再開（SE は選択不可） |

右上の **＜ バッジ** はフェードインの ON/OFF を示します（明るい ＜ = ON、薄い ＜ = OFF）。待機中にクリックで切り替えます。

その右の **再生終了位置での挙動バッジ** は待機中のクリックで循環変更でき、再生終了位置での動作を示します：

| アイコン | 再生終了位置での挙動 |
|:---|:---------|
| ■（グレー四角） | そのまま終了（デフォルト） |
| ＞ | フェードアウト（再生開始位置・フェードインと重なる場合はスキップ） |
| ‖（縦 2 本線） | 最終フレームで停止（MOV, PIC の動画のみ有効） |
| ↻（ループ矢印） | ループ再生（SE・静止画以外で有効） |

#### マウスカーソルの形

パッド上では、マウスカーソルの形でクリックしたときの動作が分かります。

| カーソル | 場所 | クリックしたときの動作 |
|:---|:-----|:-------|
| 手 | パッド中央（ファイル名のエリア） | 再生開始（再生中は「再生中タップ」の動作） |
| 左右矢印 | 下端のプログレスバー | その位置から再生（5.3 参照） |
| 上下矢印 | 音量表示、左下の現在時間 | 上下ドラッグ・ホイールで変更 |
| 矢印 | 上部のバッジ、余白、キー表示 | バッジは設定の切り替え。それ以外は何も起きない |

#### パッド枠のカラー状態

| 状態 | ボーダー色 | 意味 |
|:---|:---|:---------|
| 待機中（Idle） | グレー | 再生待機 |
| 再生中（Playing） | 黄色 | 再生中 |
| フェードアウト中 | 黄色 → グレー補間 | フェードアウト中 |
| 一時停止中 | 黄色（じんわり点滅） | PAUSE 中、または動画の最終フレームで停止中 |
| 行方不明（Missing） | 赤点滅 | ファイルが見つからない |

#### 右クリックメニュー

**待機中のパッド：**

| メニュー項目 | 動作 |
|:---|:---------|
| 詳細設定... | パッド詳細設定ダイアログを開く |
| コピー | パッドの全設定をコピー |
| ペースト | コピーした設定を貼り付け |
| 削除 | パッドの設定を初期化 |

**再生中のパッド、および MOV の「最終フレームで停止」中のパッド：**

| メニュー項目 | 動作 |
|:---|:---------|
| フェードアウト | フェードアウトして停止（MOV 一時停止中・最終フレーム停止中は映像のみフェード） |
| カットアウト | 即座に停止 |
| 一時停止／再開 | 一時停止・再開（SE カテゴリは無効）。最終フレーム停止中に選択するとフリーズを解除してアイドルに戻します（再生はパッドをタップ） |

<div style="page-break-before: always;"></div>

## 5. 再生操作

### 5.1 キーボードでの操作

パッドキーのレイアウトは以下のとおりです。キーボード左側の 4×4 のキーが、画面のパッド 1〜16 と同じ並びで対応します。

![パッドキー](pic/pc_keys_pad.png){width=80%}

### 5.2 再生中タップの動作

パッド詳細設定の **「再生中タップ」** によって、再生中のパッドを再度押したときの挙動が変わります。

| 設定 | MOV, PIC（動画）, BGM |
|:---|:--------------------|
| フェードアウト（デフォルト） | フェードアウトして停止 |
| カットアウト | 即座に停止 |
| 一時停止・再開 | 一時停止 → 再押しで再開 |

**SE カテゴリ：** 再生中タップの設定は選択不可です。SE は再生中に再度タップすると常に最初から再再生されます。

**同カテゴリの別パッドを再生した場合：** 旧パッドを即座に停止して新パッドを再生します。

**MOV と BGM は同時に鳴らしません。** MOV の再生中に BGM を出すと MOV（音声・映像）を停止し、BGM の再生中に MOV を出すと BGM を停止します。MOV のフェードアウト中に BGM や MOV を出した場合は、フェードアウトを打ち切って新しいパッドを再生します。

**PIC は BGM と同時に出せます。** 映像は 1 つしか出せないため、PIC と MOV は後から出した方に切り替わります（前の映像には戻りません）。

### 5.3 プログレスバーによるシーク

再生中にパッド下部の **プログレスバー** をクリックすると、クリックした位置に即ジャンプします。音声と映像は同時にシークされます。

また、パッド左下の **時間表示** をドラッグ・ホイール操作することでもシークできます。

### 5.4 インターロック

同一パッドへの連打（デフォルト 100 ms 以内）は無視されます（設定で変更可）。

<div style="page-break-before: always;"></div>

## 6. グローバル操作

### 6.1 ALL CUT（赤ボタン / `ESC`）

全パッドを即座に一括停止します。ボーダーが黄色にフラッシュし、動画も同時に停止します。MOV の「最終フレームで停止」状態も解除されます。

### 6.2 ALL FADE（青ボタン / `Space`）

再生中の全パッドをフェードアウトで停止します。MOV の「最終フレームで停止」状態のパッドがある場合も有効で、映像をフェードアウトします（音声は無音のまま）。

### 6.3 PAUSE（緑ボタン / `Enter`）

再生中の MOV, PIC（動画）, BGM のパッドを一時停止します（SE は対象外）。MOV と BGM は同時に鳴らないため、対象は最大で「MOV または BGM の 1 つ」と「PIC の動画 1 つ」です。

- 一時停止中：PAUSEボタンのボーダーが黄色になり、一時停止中の各パッドがじんわり点滅
- もう一度押すと全パッドを再開（PAUSEボタンのボーダーが緑に戻る）
- 一時停止中に該当パッドの再生が終了した場合、PAUSE 状態は自動解除されます

### 6.4 LOCK（暗赤ボタン / `9` キー）

操作ロックをトグルします。ON 時はボーダーが黄色に変わります。

**LOCK ON 時に制限される操作：**

- パッドのカテゴリ変更・ループ設定変更・D&D 入れ替え・ファイルの D&D 割り当て
- アイドル状態のパッドの右クリックメニュー（再生中・最終フレーム停止中は右クリック可）
- バンクの D&D 入れ替え・右クリックメニュー
- FULL SCR・DISPLAY の変更

ミキサー部（フェーダー・MU・メモリ）は LOCK ON 中も操作できます。

### 6.5 FULL SCR（暗緑ボタン / `0` キー）

動画ウィンドウの全画面/ウィンドウモードをトグルします。操作後 1 秒間グレーアウトし、連打を防止します。LOCK ON 時は無効です。

### 6.6 DISPLAY（暗緑ボタン / `-` キー）

動画ウィンドウを表示・非表示でトグルします。操作後 1 秒間グレーアウトし、連打を防止します。LOCK ON 時は無効です。

- DISPLAY が **OFF** の状態でも動画・静止画パッドをトリガーできます（音声は通常通り再生）。DISPLAY を ON にすると映像が即座に表示されます

<div style="page-break-before: always;"></div>

## 7. バンク（BANK）の使い方

### 7.1 バンクの構成

8 つのバンク（A〜H）がそれぞれ 16 個のパッドを持ちます。バンクキーのレイアウトは以下のとおりです（画面のバンクボタンと同じ 2 列 × 4 段の並び。H はカンマキー）。

![バンクキー](pic/pc_keys_bank.png){width=80%}

現在選択中のバンクは **黄色のボーダー** でハイライトされます。

### 7.2 バンクの切り替え

- **再生中のパッドがない場合：** バンクキーを押すと即座に切り替わります
- **再生中のパッドがある場合（MOV の最終フレーム停止中を含む）：** 切り替えを拒否し、インフォメーションに「再生中のバンク切り替えは出来ません」と表示されます

### 7.3 バンクの並べ替え（D&D 入れ替え）

バンクボタンをクリックしたままドラッグすると、別のバンクへ内容を丸ごと入れ替えることができます。再生中のパッドがある場合は入れ替えできません。LOCK ON 時は無効です。

### 7.4 バンク詳細設定

バンクボタンを **右クリック → 詳細設定...** で開きます。

![バンク詳細設定](pic/バンク詳細設定.png)

| 項目 | 説明 |
|:---|:---------|
| 表示名 | バンクボタンに表示する名前 |
| 背景色 | バンクボタンの背景色（8 色から選択） |

### 7.5 バンク右クリックメニュー

| メニュー項目 | 動作 |
|:---|:---------|
| 詳細設定... | バンク詳細設定ダイアログを開く |
| コピー | バンク詳細設定およびバンク内 16 パッドの全設定をコピー |
| ペースト | バンク詳細設定およびバンク内 16 パッドの全設定を貼り付け |
| 削除 | バンク詳細設定およびバンク内の全パッドを初期化（確認あり） |

<div style="page-break-before: always;"></div>

## 8. ミキサー（MIXER）の使い方

4 本の縦フェーダーで各カテゴリの音量などを調整します。

| フェーダー | カテゴリ | ラベル色 |
|:---|:---------|:------|
| TALK | BGM・動画の声の帯域カット（8.4 参照） | 青（つまみ・ボタン） |
| MOV/BGM | 動画・静止画 ＆ BGM | MOV 紫、BGM 青 |
| SE | SE | 緑 |
| MASTER | 全体 | グレー |

最終出力音量 = パッド音量 × カテゴリフェーダー（MOV/BGM または SE） × MASTER フェーダー

### 8.1 フェーダー操作

| 操作 | 動作 |
|:---|:---------|
| ドラッグ | フェーダー値を変更（0〜127） |
| マウスホイール | 1 ステップずつ変更 |
| `Shift` + ホイール | 10 ステップずつ変更 |

スケール：`0` = 無音、`100` = ±0 dB（標準）、`127` = 最大（約 +2.1 dB）

### 8.2 メモリーボタン（M1〜M3）

各フェーダーに M1〜M3 の 3 つのメモリーボタンがあります。

| 操作 | 動作 |
|:---|:---------|
| クリック（未登録） | 現在のフェーダー値を登録 |
| クリック（登録済み） | 記憶した値へフェード移動 |
| 右クリック | フェード移動, 即座に移動, 再登録, 削除 |

### 8.3 MU ボタン（ミュート）

各フェーダー下の **MU** ボタンを押すとカテゴリをミュート（ボーダーが黄色で ON 状態を表示）します。

### 8.4 TALK（声の帯域カット）

MC やアナウンスの最中に、BGM・動画の音から **声の帯域（約 600 Hz〜3.7 kHz）だけを下げて**、話し声を聞き取りやすくする機能です。BGM 全体の音量を下げずに、声とぶつかる部分だけを抑えます。

| 操作 | 動作 |
|:---|:---------|
| TALK ボタン<br>（クリック、`L` キー） | TALK の ON / OFF（ON 中はボタンの枠が黄色） |
| TALK フェーダー | ON 中にどれだけ下げるかを設定（0〜127。127 で約 -15 dB） |
| TALK ボタンを右クリック | トークボタンモードを選択（下表） |

| トークボタンモード | 動作 |
|:---|:---------|
| 押すたびにON/OFF切り替え（初期値） | ボタン・`L` キー・フットスイッチを押すたびに ON / OFF が切り替わる |
| 押している間だけON | ボタン（マウス）・`L` キー・フットスイッチのどれかを押している間だけ ON。離すと元の状態に戻る |

- SE には効きません（MOV/BGM のみ）
- ON / OFF やフェーダー操作による変化はなめらかに行われるため、ノイズは出ません
- プロジェクトにはフェーダー位置のみ保存されます（ON / OFF 状態は保存されません）
- v1.7 以前のプロジェクトを開くと、旧 BGM フェーダーの値が MOV/BGM に使われ、TALK は 0 になります

<div style="page-break-before: always;"></div>

## 9. 動画ウィンドウ

### 9.1 ウィンドウ操作

- ウィンドウの位置・サイズはアプリ終了時に自動保存され、次回起動時に復元されます
- ウィンドウのリサイズ時に **16:9** のアスペクト比を自動維持します
- **ダブルクリック** でも全画面/ウィンドウモードのトグルができます

### 9.2 スタンバイ画像

映像が再生されていない間、設定したスタンバイ画像を表示できます（全体設定 → スタンバイ画像）。未設定の場合は黒画面になります。

全体設定のスタンバイ画像の「フェードイン」を ON にすると、スタンバイ画像は「フェードイン時間」をかけて表示されます（DISPLAY を ON にした直後は即時表示）。

### 9.3 黒画面検出

DISPLAY ON 中に、何らかのトラブルで映像もスタンバイ画像も表示されていない状態（黒画面）を検出した場合、インフォメーションエリアにオレンジ色の警告が表示されます。映像が復帰すると自動消去されます。

### 9.4 既知の動作

映像再生中にウィンドウの端をドラッグしてサイズを変更すると、一瞬白い背景が見えることがあります。映像エンジン（LibVLC）の D3D11 バッファ更新タイミングによるもので、仕様の範囲です。イベント本番中にウィンドウサイズを変更することは通常ないため、実用上の影響はありません。

<div style="page-break-before: always;"></div>

## 10. スマートリロケート（自動ファイル再リンク）

プロジェクトファイル読み込み時に素材ファイルが見つからない（ドライブ変更やフォルダ移動など）場合、**自動的に素材を再検索して再リンク** します。

### 10.1 自動探索（フェーズ 1）

次の場所を順番に自動検索します（最大 30 秒・10 万ファイルで打ち切り）。

1. プロジェクトファイルと同じフォルダおよびその全サブフォルダ
2. 前回ファイルを読み込んだフォルダ

インフォメーションエリアにリアルタイムで進捗が表示されます：

```
行方不明のファイルを自動再検索中... (2/5本)  フォルダ走査中...
```

自動探索が完了すると結果が表示されます：

```
3 本の行方不明ファイルを自動修復しました。
```

同名ファイルが複数見つかった場合、元のパスの **親フォルダ名** まで一致するものを優先します。

### 10.2 手動起点による一括解決（フェーズ 2）

自動探索で見つからないファイルがある場合、ダイアログが表示されます。**1 つのファイルを手動で指定** すると、そのフォルダを起点に残りのファイルも一括で再リンクを試みます。

### 10.3 行方不明ファイルの表示

最終的に再リンクできなかったパッドは **赤点滅のボーダー** と **[未リンク] バッジ** で表示され、再生は無効になります。

<div style="page-break-before: always;"></div>

## 11. 全体設定ダイアログ（`Ctrl+E`）

![設定](pic/設定（全体）.png)

| 項目 | 説明 | デフォルト |
|:---|:---------|:---|
| 言語 / Language | 表示言語の切り替え（日本語 / English）。変更は再起動後に反映 | 日本語 |
| フェードイン時間 | パッドのフェードイン、スタンバイ画像のフェードインの秒数（共通） | 1.0 秒 |
| フェードアウト時間 | パッド音声・映像のフェードアウト、「再生終了位置での挙動」のフェードアウト、フェーダーのフェード移動、ALL FADE のフェード秒数（共通） | 2.0 秒 |
| スタンバイ画像 | 動画ウィンドウの背景画像（D&D で設定、`×` でクリア） | なし（黒画面） |
| フェードイン | スタンバイ画像をフェードインで表示するか | ON |
| PAセパレートモード | ON にすると BGM+MOV → L チャンネル、SE → R チャンネルで出力 | OFF |
| MIDI 入力デバイス | MIDIコントローラーを選択（詳細は「13. MIDIコントロール機能」を参照） | なし（無効） |
| MIDI入力モード | パッド, キーボード, キーボード（シンプル）（13.2 参照） | パッド |
| オクターブ補正 | キーボード系モードで受信ノートをオクターブ単位でずらす（-2〜+2） | 0 |
| 連打防止時間 | 同一パッドの連打を無視する時間 | 100 ms |
| プリロード上限 | プリロードする最大ファイル長（変更後は再起動が必要） | 10 秒 |

**注意：** 言語・プリロード上限を変更して OK を押すと、再起動確認が表示されます。`Y` で即座にアプリを再起動します。

<div style="page-break-before: always;"></div>

## 12. キーボードショートカット一覧

### パッドキー

| キー | パッド番号 |
|:---|:---------|
| `1` `2` `3` `4` | 1〜4 |
| `Q` `W` `E` `R` | 5〜8 |
| `A` `S` `D` `F` | 9〜12 |
| `Z` `X` `C` `V` | 13〜16 |

### バンクキー

| キー | バンク |
|:---|:---------|
| `7` / `8` | A / E |
| `U` / `I` | B / F |
| `J` / `K` | C / G |
| `M` / `,` | D / H |

### アクションキー

| キー | 動作 |
|:---|:---|
| `ESC` | ALL CUT（全パッドを即座に停止） |
| `Space` | ALL FADE（全パッドをフェードアウト） |
| `Enter` | PAUSE ALL（MOV, PIC（動画）, BGM を一時停止・再開） |
| `9` | LOCK トグル |
| `0` | FULL SCR トグル |
| `-` | DISPLAY トグル |
| `L` | TALK（トークボタンモードに従う） |
| `Y` | 各種確認で YES |
| `N` | 各種確認で NO |

### メニューショートカット

| キー | 動作 |
|:---|:---|
| `Ctrl+N` | 新規プロジェクト |
| `Ctrl+O` | プロジェクトを開く |
| `Ctrl+S` | 上書き保存 |
| `Ctrl+Z` | 元に戻す |
| `Ctrl+Y` | やり直し |
| `Ctrl+E` | 全体設定ダイアログを開く |

<div style="page-break-before: always;"></div>

## 13. MIDIコントロール機能

MIDIコントローラー（ドラムパッドやMIDIキーボードなど）を接続することで、離れた場所からでもパッドのトリガーやミキサー操作をハンズフリーで行えます。舞台袖からのキュー出しや、大型コントローラーを使った演出操作に最適です。

### 13.1 MIDIデバイスの接続と設定

1. MIDIコントローラーを PC に USB 接続します
2. `Ctrl+E` で設定ダイアログを開きます
3. **「MIDI 入力デバイス」** のプルダウンから使用するデバイスを選択します
4. **「MIDI入力モード」** で、使うコントローラーに合ったモードを選びます（13.2 参照）

設定は自動的に保存されます。次回起動時も同じデバイスが選択されます。

> **ヒント：** MIDIコントローラーを抜き差しした場合は、設定ダイアログを一度閉じて開き直し、デバイスを再選択してください。

---

### 13.2 MIDI入力モード

| モード | 向いているコントローラー | 使える機能 |
|:---|:---|:---------|
| パッド（初期値） | 16 パッド（4×4）＋フェーダー型 | すべて（13.3〜13.5） |
| キーボード | MIDI キーボード（25 鍵・49 鍵など） | すべて（13.5・13.6） |
| キーボード（シンプル） | MIDI キーボード | パッド 1〜16、ALL CUT, ALL FADE, PAUSE のみ（13.7） |

---

### 13.3 16 パッド＋4 フェーダー型コントローラー（パッドモード）

16 パッド（4×4）と 4 本のフェーダーを持つコントローラーは、ikePon との相性が特に良好です。コントローラー本体の **PAD BANK（A/B/C）** を切り替えることで、パッドトリガー・グローバル操作・ミキサー操作をすべて手元でコントロールできます。

| PAD BANK | 担当エリア | ノート番号 |
|:---|:---|:---|
| **PAD BANK A** | パッド 1〜16 のトリガー | 36〜51 |
| **PAD BANK B** | グローバル操作 ＆ バンク切り替え | 52〜67 |
| **PAD BANK C** | ミキサーのメモリ呼び出し ＆ ミュート ＆ TALK ＆ ALL CUT, ALL FADE, PAUSE | 68〜83 |

---

### 13.4 ノートマッピング詳細（パッドモード）

#### PAD BANK A：パッドトリガー（ノート 36〜51）

MIDIコントローラーの 4×4 グリッドが、ikePon の 16 パッドに 1 対 1 で対応します。物理パッドの「**左上 = パッド 1**、**右下 = パッド 16**」と、ikePon の画面と同じ並びになります（ノート番号は左下が 36 の、多くのドラムパッドコントローラーの標準レイアウト）。

![PAD BANK A](pic/midi_pad_a.png){width=72%}

パッドを叩くと、キーボードのパッドキーを押したときと同じ動作をします。ベロシティ（強弱）は音量に影響しません。

#### PAD BANK B：グローバル操作 ＆ バンク切り替え（ノート 52〜67）

![PAD BANK B](pic/midi_pad_b.png){width=72%}

| ボタン | 動作 |
|:---|:---|
| ALL CUT（52） | 全パッドを即座に停止 |
| ALL FADE（53） | 全パッドをフェードアウトで停止 |
| PAUSE（54） | MOV, PIC（動画）, BGM を一時停止・再開 |
| TALK（55） | TALK の ON / OFF |
| FULL SCR（58） | 動画ウィンドウの全画面トグル |
| DISPLAY（59） | 動画ウィンドウの表示／非表示トグル |
| BANK A〜H（64〜67, 60〜63） | バンクを切り替え |

LOCK は MIDI からは操作できません（本番前に PC で設定するボタンのため。押し間違いでロックが切り替わる事故を防ぎます）。

#### PAD BANK C：ミキサー操作（ノート 68〜83）

各列が TALK, MOV/BGM, SE, MASTER の各フェーダーに対応します。上から M1, M2, M3、一番下が MU です。左端の列だけは、上から ALL CUT, ALL FADE, PAUSE, TALK です。

![PAD BANK C](pic/midi_pad_c.png){width=72%}

- **ALL CUT（80）, ALL FADE（76）, PAUSE（72）：** PAD BANK B の 52〜54 と同じ動作です。PAD BANK を切り替えずに止められます
- **TALK（68）：** TALK の ON / OFF（55 と同じ）
- **MU（ミュート）：** 該当チャンネルをミュート ON/OFF します
- **M1〜M3（メモリ）：** ミキサーの M1〜M3 ボタンと同じ動作をします（値を登録、または呼び出し）

---

### 13.5 CC（コントロールチェンジ）によるフェーダー操作

外部コントローラーの物理フェーダーやノブを使って、ikePon のミキサーフェーダーをリアルタイムに操作できます（パッドモード・キーボードモード共通。キーボード（シンプル）では無効）。

| CC 番号 | 対応 |
|:---|:---|
| CC 16 / CC 1（モジュレーションホイール） | TALK フェーダー |
| CC 17 | MOV/BGM フェーダー |
| CC 18 | SE フェーダー |
| CC 19 / CC 7（ボリューム） | MASTER フェーダー |
| CC 64（フットスイッチ / サステインペダル） | TALK ボタン（トークボタンモードに従う） |

CC の値（0〜127）がそのままフェーダー値に反映されます（CC 値 100 = ±0 dB）。

**ピックアップ方式：** 手元のフェーダーが画面のフェーダー位置に追いつく（またはまたぐ）まで、入力は無視されます。手元と画面の位置がズレていても、音量が急に飛ぶことはありません。MIDI モニター（13.8）に「ピックアップ待ち」と表示されている間は、画面の値に向かってフェーダーを動かしてください。

> **設定のヒント：** コントローラーのフェーダー 1〜4 を CC 16〜19 に割り当てると、図のとおり TALK, MOV/BGM, SE, MASTER を手元のフェーダーで操作できます。割り当ての変更方法は、各コントローラーの説明書を参照してください。

---

### 13.6 キーボードモード

MIDI キーボードの鍵盤に ikePon の機能を割り当てます。白鍵にパッド 1〜16、黒鍵にグローバル操作などが並んでいます。

#### 25 鍵（C3〜C5）

![MIDIキーボード 25鍵](pic/midi_kb25.png)

- 白鍵 = パッド 1〜15。パッド 16 は A#4（黒鍵）
- 黒鍵 = バンク前・次（PREV BANK, NEXT BANK）、ALL CUT, ALL FADE, PAUSE、FULL SCR, DISPLAY、TALK
- バンクの直接指定、ミキサーのメモリ・MU は 25 鍵の範囲外です。バンクは前・次で切り替え可能です（8 の次は 1、1 の前は 8）

#### 49 鍵（C3〜C7）

![MIDIキーボード 49鍵](pic/midi_kb49.png)

- 25 鍵の範囲に加えて、D5 = パッド 16、E5 = TALK
- F5〜C7 の白鍵 = ミキサーの M1, M2, M3, MU（MOV/BGM, SE, MASTER の順）
- F#5〜A#6 の黒鍵 = バンク 1〜8（A〜H）

#### オクターブ補正

鍵盤によって、同じ位置の鍵でも送られる音の高さ（オクターブ）が違います。**下の表の「パッド 1 にする鍵」を押して、メニューバー右端の MIDI モニターに `→ パッド1` と表示されるように**、設定ダイアログの「オクターブ補正」を合わせてください。

| 鍵盤の例 | パッド 1 にする鍵 | オクターブ補正 |
|:---|:-------|:---|
| 25 鍵（C3〜C5） | 一番左の鍵（C3） | 0 |
| 49 鍵（C2〜C6） | 一番左の鍵（C2） | +1 |
| 61 鍵（C2〜C7） | 左から 2 つ目の C（C3）<br>※左の 1 オクターブは使いません | 0 |

> **ヒント：** 鍵盤本体のオクターブボタンでずらしても同じ効果がありますが、本番中に誤って押してしまうことのないよう、ikePon 側の「オクターブ補正」で合わせておくのがおすすめです。

---

### 13.7 キーボード（シンプル）モード

鍵盤の割り当てはキーボードモードと同じですが、**パッド 1〜16（A#4 を含む）と ALL CUT, ALL FADE, PAUSE だけ** が反応します。それ以外の鍵、フェーダー・ノブ・フットスイッチ（CC）はすべて無視されます。

![キーボード（シンプル） 25鍵](pic/midi_kb25_simple.png)

49 鍵の場合も、反応するのは上の図と同じ鍵（と D5 = パッド 16）だけです。

不慣れなオペレーターが操作する場合など、思わぬ操作（バンクが変わる、ミュートされる、映像が全画面になる など）を避けたいときに使ってください。

---

### 13.8 MIDI モニター

メニューバーの右端に、受信した MIDI 信号と、それに割り当てられた機能を表示します（例：`MIDI C3 (48) → パッド1`、`MIDI CC7 = 100 → MASTER`）。

- 割り当てのない鍵盤・CC は `→ 割り当てなし` と表示されます
- オクターブ補正中は `MIDI C2 (36) +1oct → パッド1` のように補正値も表示されます
- 最後の受信から 5 秒で消えます

<div style="page-break-before: always;"></div>

## 14. 更新履歴

| バージョン | 日付 | 内容 |
|:---|:------|:--------------------|
| v2.1.0 | 2026-12-21 | パッドごとのフェードイン（映像・音声・静止画）を追加。<br>パッド右上の ＜ バッジ、またはパッド詳細設定で ON/OFF を切り替え。<br>「再生終了位置での挙動」に「フェードアウト」を追加（再生終了位置から逆算してフェードアウトし、再生終了位置でちょうど消える）。<br>「最後まで再生した後」の名称を「再生終了位置での挙動」に変更。<br>MOV, PIC の動画で再生開始位置と再生終了位置を同じにして、そのフレームを静止画として表示できるよう変更。<br>全体設定にフェードイン時間（パッド、スタンバイ画像で共通）を追加し、スタンバイ画像はフェードインの ON/OFF を選べるよう変更。<br>スタンバイ画像のフェードインを復活（映像のフェードアウト後もフェードインで表示）。<br>再生中タップのアイコンを、色つきの丸に文字（C, F, P）を入れた表示に変更。<br>音声の入っていない動画で、再生中の黄色枠が出ず ALL CUT, ALL FADE も効かない不具合を修正（登録時は PIC に自動設定）。<br>動画を PIC カテゴリにすると音無しで映像だけを流せるようにし、BGM と同時に使えるように変更（静止画は PIC カテゴリに分離）。<br>MOV と BGM を同時に鳴らさないよう変更。<br>カテゴリを切り替えて一周したとき、カテゴリごとの「再生終了位置での挙動」「再生中タップ」の設定を元に戻すよう変更。<br>パッド詳細設定の再生開始位置・再生終了位置・ループ再生開始位置のドラッグ・ホイールを 1 秒単位（Shift で 10 秒単位）に変更。<br>再生中にパッドの枠が太くなっても、パッド内の表示が縮まないよう変更。<br>静止画のフェードアウトが正しく行われない不具合を修正。<br>動画のループの切り替わり中などに ALL CUT, ALL FADE が効かない不具合を修正。<br>TALK 機能を追加（BGM・動画の声の帯域を下げて MC を聞き取りやすくする。`L` キー・フットスイッチ対応、トークボタンモード選択可）。<br>ミキサーを TALK, MOV/BGM, SE, MASTER の 4 本に変更（MOVIE と BGM を MOV/BGM に一本化）。<br>MIDI入力モードに「キーボード」「キーボード（シンプル）」を追加し、オクターブ補正を追加。<br>MIDI の CC 1, 7, 64 に対応し、フェーダーをピックアップ方式に変更。<br>MIDI CC でフェーダーを動かしても音量が変わらなかった不具合を修正。<br>パッドモードの MIDI ノート 55, 68 に TALK を割り当て。<br>メニューバー右端に MIDI モニターを追加。<br>ファイルメニューに「最近使ったファイル」を追加。<br>ALL FADE, PAUSE ボタンの文字サイズを他のボタンと統一。<br>音声出力をデバイス本来のサンプルレートで処理するよう変更し、リアルタイムの変換処理を廃止。<br>パッドモードの MIDI ノート 80, 76, 72 に ALL CUT, ALL FADE, PAUSE を割り当て、FULL SCR, DISPLAY を 58, 59 に移動（LOCK は MIDI 非対応に変更）。<br>アプリ終了時（× ボタン, ファイル → 終了）に、インフォメーション欄で終了の確認（Y / N）を表示するよう変更。<br>未保存の変更があるときは警告色で表示し、確認中に Ctrl+S で保存可能。<br>パッドのマウスカーソルを場所ごとに区別（再生開始の場所は手、プログレスバーは左右矢印、音量・時間表示は上下矢印、バッジは矢印）。<br>音声出力の安定性を向上。 |
| v1.7.0 | 2026-07-24 | 動画ウィンドウのリサイズ時に 16:9 アスペクト比を自動維持。<br>連打防止時間のデフォルトを 500 ms から 100 ms に変更。<br>設定ダイアログの「WASAPI レイテンシ」項目を削除（内部自動設定に変更）。<br>MOV「最終フレームで停止」状態の操作を改善：右クリック「フェードアウト」「カットアウト」が正しく動作するよう修正、右クリック「一時停止/再開」でフリーズ解除が可能に、ALL CUT でフリーズ確実解除。<br>DISPLAY OFF→ON 時の映像・音声の復元安定性を向上。<br>その他安定性・信頼性の向上。 |
| v1.6.0 | 2026-07-14 | 映像ウィンドウのレターボックス・ピラーボックス白フラッシュを根本修正（VideoView 常時表示化）。<br>DISPLAY ON 時に映像が白くフラッシュする問題を修正。<br>ループ再生・音声同期の安定性向上。<br>DISPLAY OFF 状態で動画パッドをトリガーした際の音声即時再生を修正。<br>カットアウト実行時は連打防止（インターロック）の対象外に変更。<br>DISPLAY は毎回 OFF 状態で起動するよう変更（前回状態の引き継ぎを廃止）。<br>アプリ終了確認をポップアップからインフォメーションエリア表示に変更。<br>二重起動防止機能を追加。<br>バンク詳細設定ダイアログのエラーを修正。<br>映像フェードアウト中に DISPLAY / FULL SCR を操作すると映像が止まらなくなる問題を修正。<br>DISPLAY OFF 中にフェードアウト完了 → DISPLAY ON した際に映像が止まらなくなる問題を修正。<br>ALL FADE または PAUSE 中にパッドをタップした際、有効状態を即座に解除するよう変更。<br>DISPLAY ボタンの操作後グレーアウト時間を 1 秒に短縮。 |
| v1.3.0 | 2026-07-11 | 初版リリース。 |

<div style="page-break-before: always;"></div>

<!-- EN_START -->

# ikePon v2.1 User Manual

---

## 1. Application Overview

**ikePon** is a sound/video cue player designed for events and stage productions.

- Supports up to 8 banks × 16 pads (128 files total)
- Supports video and still-image display (video can also be played without sound alongside BGM)
- Per-pad volume, loop, fade-in, and fade-out settings
- Independent volume control for MOV/BGM (video and BGM) and SE
- TALK function: reduces the vocal range of BGM/video so MCs and announcements are easier to hear
- PA Separate mode: routes BGM+MOV to the Left channel and SE to the Right channel for easy PA-side mixing
- Mouse, keyboard shortcuts, and MIDI controller (pad or keyboard type) input support

| Item | Specification |
|:---|:------|
| OS | Windows 10/11 x64 |
| Requirements | .NET 9 Desktop Runtime ([Download](https://dotnet.microsoft.com/en-us/download/dotnet/9.0))<br>※ If not installed, a download & install confirmation dialog appears automatically on first launch |
| Framework | C# / WPF / .NET 9 |
| Audio Engine | NAudio (WASAPI Shared mode) |
| Video Engine | LibVLCSharp |
| Project File | `.ikp` (JSON format) |
| Settings File | `%APPDATA%\ikePon\settings.json` |

<div style="page-break-before: always;"></div>

## 2. Screen Layout

![Main Screen](pic/メイン画面.png)

The screen is divided into **5 areas**:

| Area | Location | Content |
|:---|:---|:---------|
| Menu Bar | Top | File, Edit, Settings menus. MIDI monitor at the right end (see 13.8) |
| Global Area | Below menu | ALL CUT, ALL FADE, PAUSE, LOCK, FULL SCR, DISPLAY buttons + information display |
| KEYPAD | Left | 4×4 pad buttons (16 pads per bank) |
| BANK | Upper right | Bank A–H selection buttons |
| MIXER | Lower right | TALK, MOV/BGM, SE, MASTER faders |

<div style="page-break-before: always;"></div>

## 3. Menu Operations

Project files (`.ikp`) store all pad file assignments, bank settings, and mixer values.

| Action | Menu | Shortcut |
|:---|:---|:---|
| New Project | File → New Project | `Ctrl+N` |
| Open Project | File → Open... | `Ctrl+O` |
| Recent Files | File → Recent Files | — |
| Save | File → Save | `Ctrl+S` |
| Save As | File → Save As... | — |
| Undo | Edit → Undo | `Ctrl+Z` |
| Redo | Edit → Redo | `Ctrl+Y` |
| Open Settings | Settings → Settings... | `Ctrl+E` |

**Recent Files:** Shows up to 10 recently opened or saved projects, newest first. Selecting a file that no longer exists removes it from the list.

**Exiting the app:** Clicking the window's × button, or File → Exit, shows an exit confirmation in the information area. Press `Y` to exit or `N` to cancel.
If there are unsaved changes, "Exit without saving?" is shown in the warning color. Pressing `Ctrl+S` during the confirmation saves the project and switches to the normal confirmation.

**Tip:** You can open `.ikp` files by dragging them onto the main window. You can also associate the `.ikp` extension with ikePon so that double-clicking an `.ikp` file launches the app and loads the project directly.

<div style="page-break-before: always;"></div>

## 4. Pad Settings and Registration

### 4.1 Registering Files

**Drag and drop** an audio, video, or still-image file onto a pad, or right-click a pad and select **Details...** to choose a file.

Supported formats:

| Type | Extensions |
|:---|:---|
| Audio | `.mp3` `.wav` `.flac` `.ogg` `.aac` `.m4a` |
| Video | `.mp4` `.mov` `.mkv` `.avi` `.wmv` |
| Image | `.jpg` `.jpeg` `.png` `.bmp` `.gif` `.webp` `.tiff` `.tif` |

When a video file is registered, the category is automatically set to **MOV** (**PIC** for video without an audio track); when a still-image file is registered, it is set to **PIC**.

| Category | Content |
|:---|:---------|
| MOV | Video (picture and sound) |
| PIC | Still image, or video without sound (picture only). Can be used at the same time as BGM |
| BGM | Music, ambient sound, etc. |
| SE | Sound effects |

- Still images are always PIC (cannot be changed)
- Video can be set to any of MOV, PIC, BGM, SE. As PIC, only the picture is shown without sound, so you can show background video while BGM is playing
- Audio files can be set to BGM, SE, MOV

### 4.2 Pad Details Dialog

Open by right-clicking a pad and selecting **Details...**

![Pad Details](pic/パッド詳細設定.png)

| Item | Description |
|:---|:----------|
| File Path | Path of the registered file. Drag & drop to change; `×` to clear |
| Category | Select `MOV`, `BGM`, `SE`, or `PIC` (PIC is for still images and video only; still images are always PIC). If you switch the category and then switch back, the "At End Position" and "Tap While Playing" selections are restored |
| Display Name | Name shown on the pad (blank = filename) |
| Pad Color | Choose from 8 colors (default: dark gray) |
| Volume | Per-pad volume (100% = standard, 0–500%). Not available for PIC, which has no sound |
| Start Position | Timestamp to start playback mid-file (normally `0:00:00`) |
| End Position | Timestamp to stop playback (blank = end of file). For MOV and PIC video, it can be the same as the Start Position to show that frame as a still image (see 4.3) |
| Loop Start Position | Loop return point (blank = from beginning) |
| Fade In | `OFF`, `ON`. Fades in the picture and sound when playback starts. The duration is set by "Fade In Duration" in Settings |
| At End Position | `Stop`, `Fade Out`, `Freeze Last Frame` (MOV and PIC video only), `Loop` (not for SE or still images) |
| Tap While Playing | `Fade Out`, `Cut Out`, `Pause/Resume` (SE not available) |

Start Position, End Position, and Loop Start Position can be adjusted by mouse drag or wheel in **1-second steps** (**10-second steps** while holding `Shift`).

If the "At End Position" fade-out would overlap the Start Position (or the end of the fade-in when Fade In is ON), Fade Out and Fade In ON cannot be selected (a warning is shown).

### 4.3 At End Position Behavior

| Setting | Behavior |
|:---|:---------|
| Stop | Returns to standby image after playback ends |
| Fade Out | Starts fading out one fade-out duration before the End Position (or the end of the file if blank) and finishes exactly at the End Position (both picture and sound). The fade-out duration is set in Settings |
| Freeze Last Frame | Freezes and holds the last video frame (MOV and PIC video only). The pad shows yellow blinking |
| Loop | Loops from the loop start position (or beginning) (not for SE or still images). Default when a video is set to PIC |

For MOV and PIC video, setting the Start Position and End Position to the same value shows that frame as a still image.
In this case, "At End Position" is fixed to "Freeze Last Frame".
0:00.00 cannot be used, so specify 0:00.01 or similar for the first frame.

### 4.4 Rearranging Pads (Drag & Drop Swap)

Click and drag an idle pad to swap its settings with another pad. Disabled when LOCK is ON.

### 4.5 Understanding the Pad Button

![Pad button](pic/pad_anatomy.png){width=100%}

The **category badge** (top-left) indicates the pad category (tap it on an idle pad to change the category):

| Badge | Category |
|:---|:---------|
| MOV | MOVIE (video) |
| PIC | PICTURE (still image, or video without sound) |
| BGM | BGM (music, ambient sound, etc.) |
| SE | SE (sound effect: always plays from the beginning) |

Tapping the badge cycles MOV → PIC → BGM → SE → MOV for video, and MOV → BGM → SE → MOV for audio files (still images stay PIC). The "At End Position" and "Tap While Playing" settings are remembered per category and restored when you cycle back (while the app is running).

The **colored circle** next to the category badge shows the tap behavior (the colors match the ALL CUT, ALL FADE, PAUSE buttons; hidden for SE):

| Display | Tap While Playing Setting |
|:---|:---------|
| C on red | Cut Out (instant stop) |
| F on blue | Fade Out (default) |
| P on green | Pause/Resume (SE not available) |

The **< badge** (top-right) shows whether Fade In is ON (bright <) or OFF (dim <). Click it on an idle pad to toggle.

The **At End Position badge** to its right cycles through states when you click it on an idle pad:

| Icon | At End Position |
|:---|:---------|
| ■ (gray square) | Stop (default) |
| > | Fade Out (skipped if it would overlap the Start Position or fade-in) |
| ‖ (two lines) | Freeze Last Frame (MOV and PIC video only) |
| ↻ (loop arrow) | Loop (not for SE or still images) |

#### Mouse Cursor Shapes

On a pad, the shape of the mouse cursor shows what a click will do.

| Cursor | Area | Click action |
|:---|:-----|:-------|
| Hand | Center of the pad (file name area) | Start playback ("Tap While Playing" action during playback) |
| Left-right arrow | Progress bar at the bottom | Play from that position (see 5.3) |
| Up-down arrow | Volume display, current time at the bottom left | Change by dragging up/down or with the wheel |
| Arrow | Top badges, margins, key label | Badges toggle settings; elsewhere nothing happens |

#### Pad Border States

| State | Border Color | Meaning |
|:---|:---|:---------|
| Idle | Gray | Ready to play |
| Playing | Yellow | Currently playing |
| Fading Out | Yellow → Gray blend | Fading out |
| Paused / Frozen | Yellow (slow blink) | Paused, or video frozen on last frame |
| Missing | Red blink | File not found |

#### Right-Click Menu

**Idle pad:**

| Item | Action |
|:---|:---------|
| Details... | Open pad details dialog |
| Copy | Copy all pad settings |
| Paste | Paste copied settings |
| Delete | Reset pad settings |

**Playing pad, or MOV pad frozen on last frame:**

| Item | Action |
|:---|:---------|
| Fade Out | Fade out and stop (for paused/frozen MOV: fades video only, audio stays silent) |
| Cut Out | Stop immediately |
| Pause/Resume | Pause or resume (SE not available). When selected on a frozen pad, clears the freeze and returns to idle (tap the pad to replay) |

<div style="page-break-before: always;"></div>

## 5. Playback Operations

### 5.1 Keyboard Operation

Pad key layout: the 4×4 block of keys on the left side of the keyboard matches pads 1–16 on screen.

![Pad keys](pic/pc_keys_pad.png){width=80%}

### 5.2 Tap While Playing

The **Tap While Playing** setting in pad details controls what happens when you press a playing pad again:

| Setting | MOV, PIC (video), BGM |
|:---|:--------------------|
| Fade Out (default) | Fade out and stop |
| Cut Out | Stop immediately |
| Pause/Resume | Pause → press again to resume |

**SE Category:** Tap while playing cannot be set. Tapping an SE pad while it's playing always restarts from the beginning.

**Playing a different pad in the same category:** The previous pad is stopped immediately and the new pad begins.

**MOV and BGM never play at the same time.** Starting BGM while MOV is playing stops the MOV (sound and picture), and starting MOV while BGM is playing stops the BGM. If you start BGM or MOV while a MOV is fading out, the fade-out ends immediately and the new pad starts.

**PIC can be used at the same time as BGM.** Only one picture can be shown, so between PIC and MOV, whichever you start later replaces the other (the previous picture does not come back).

### 5.3 Seeking with the Progress Bar

During playback, **click the progress bar** at the bottom of the pad to jump to that position. Audio and video seek simultaneously.

You can also **drag or scroll the time display** (bottom-left) to seek.

### 5.4 Interlock

Rapid re-triggering of the same pad (within 100 ms by default) is ignored. This duration can be changed in Settings.

<div style="page-break-before: always;"></div>

## 6. Global Operations

### 6.1 ALL CUT (Red button / `ESC`)

Stops all pads instantly. The border flashes yellow and video is also stopped. MOV "Freeze Last Frame" state is also cleared.

### 6.2 ALL FADE (Blue button / `Space`)

Fades out all playing pads. Also works when a MOV pad is in "Freeze Last Frame" state — the video fades out while audio remains silent.

### 6.3 PAUSE (Green button / `Enter`)

Pauses the playing MOV, PIC (video), and BGM pads (SE is not affected). Since MOV and BGM never play together, this affects at most "one MOV or BGM pad" and "one PIC video pad".

- While paused: the PAUSE button border turns yellow; each paused pad shows a slow yellow blink
- Press again to resume all pads (button border returns to green)
- If all paused pads stop playing naturally, PAUSE state is automatically cleared

### 6.4 LOCK (Dark-red button / `9`)

Toggles the operation lock. Border turns yellow when ON.

**Actions restricted when LOCK is ON:**

- Category change, loop setting change, D&D pad swap, D&D file assignment
- Right-click menu on idle pads (right-click is still available on playing or frozen pads)
- Bank D&D swap and right-click menu
- FULL SCR and DISPLAY changes

The Mixer (faders, MU, memory buttons) remains fully operational when LOCK is ON.

### 6.5 FULL SCR (Dark-green button / `0`)

Toggles the video window between full-screen and windowed mode. Grays out for 1 second after use to prevent rapid toggling. Disabled when LOCK is ON.

### 6.6 DISPLAY (Dark-green button / `-`)

Shows or hides the video window. Grays out for 1 second after use. Disabled when LOCK is ON.

- You can trigger video/image pads even when DISPLAY is **OFF** (audio plays normally). Turning DISPLAY ON will immediately show the video.

<div style="page-break-before: always;"></div>

## 7. Banks

### 7.1 Bank Layout

8 banks (A–H), each with 16 pads. Bank key layout (same 2 columns × 4 rows as the bank buttons on screen; H is the comma key):

![Bank keys](pic/pc_keys_bank.png){width=80%}

The currently selected bank is highlighted with a **yellow border**.

### 7.2 Switching Banks

- **No pads playing:** Pressing a bank key switches immediately
- **Pads are playing (including MOV frozen on last frame):** Switch is blocked; "Cannot switch banks while playing" appears in the info area

### 7.3 Rearranging Banks (Drag & Drop Swap)

Click and drag a bank button to swap its entire contents with another bank. Disabled while any pad is playing. Disabled when LOCK is ON.

### 7.4 Bank Details Dialog

Right-click a bank button and select **Details...**

![Bank Details](pic/バンク詳細設定.png)

| Item | Description |
|:---|:---------|
| Display Name | Name shown on the bank button |
| Background Color | Button background color (choose from 8 colors) |

### 7.5 Bank Right-Click Menu

| Item | Action |
|:---|:---------|
| Details... | Open bank details dialog |
| Copy | Copy bank settings and all 16 pad settings |
| Paste | Paste bank settings and all 16 pad settings |
| Delete | Reset bank settings and all pads (with confirmation) |

<div style="page-break-before: always;"></div>

## 8. Mixer

4 vertical faders for per-category control.

| Fader | Category | Label Color |
|:---|:---------|:------|
| TALK | Vocal-range cut for BGM/video (see 8.4) | Blue (knob, button) |
| MOV/BGM | Video, still image & BGM | MOV purple, BGM blue |
| SE | SE | Green |
| MASTER | Overall | Gray |

Final output volume = Pad volume × Category fader (MOV/BGM or SE) × MASTER fader

### 8.1 Fader Operations

| Action | Result |
|:---|:---------|
| Drag | Change fader value (0–127) |
| Mouse wheel | Change by 1 step |
| `Shift` + wheel | Change by 10 steps |

Scale: `0` = silent, `100` = ±0 dB (standard), `127` = maximum (~+2.1 dB)

### 8.2 Memory Buttons (M1–M3)

Each fader has 3 memory buttons (M1–M3).

| Action | Result |
|:---|:---------|
| Click (empty) | Store current fader value |
| Click (stored) | Fade to stored value |
| Right-click | Fade, Instant move, Overwrite, Delete |

### 8.3 MU Button (Mute)

Press the **MU** button below each fader to mute that category (yellow border indicates mute is ON).

### 8.4 TALK (Vocal-Range Cut)

During MCs or announcements, TALK **reduces only the vocal range (approx. 600 Hz–3.7 kHz)** of BGM/video audio so speech is easier to hear. Only the part that clashes with the voice is lowered, not the overall BGM volume.

| Action | Result |
|:---|:---------|
| TALK button<br>(click, `L` key) | Turn TALK ON / OFF (yellow border while ON) |
| TALK fader | Sets how much to cut while ON (0–127; 127 ≈ -15 dB) |
| Right-click the TALK button | Select the talk button mode (below) |

| Talk Button Mode | Behavior |
|:---|:---------|
| Toggle on each press (default) | Each press of the button, `L` key, or foot switch toggles ON / OFF |
| ON while held | ON only while the button (mouse), `L` key, or foot switch is held. Returns to the previous state on release |

- Does not affect SE (MOV/BGM only)
- Changes from ON / OFF or fader moves are smoothed, so no clicks or noise
- Only the fader position is saved in the project (the ON / OFF state is not saved)
- When opening a v1.7 or earlier project, the old BGM fader value is used for MOV/BGM and TALK is set to 0

<div style="page-break-before: always;"></div>

## 9. Video Window

### 9.1 Window Operations

- Window position and size are saved automatically when the app closes, and restored on next launch
- The window automatically maintains a **16:9** aspect ratio when resized
- **Double-click** the video window to toggle full-screen / windowed mode

### 9.2 Standby Image

When no video is playing, you can display a standby image (Settings → Standby Image). If not set, the window shows a black screen.

When "Fade In" under Standby Image in Settings is ON, the standby image fades in over the "Fade In Duration" (it appears immediately right after DISPLAY is turned ON).

### 9.3 Black Screen Detection

If the DISPLAY is ON but neither video nor a standby image is visible (black screen due to an error), an orange warning appears in the info area. It clears automatically when the display recovers.

### 9.4 Known Behaviors

When dragging the window border to resize while video is playing, a brief white background may flash. This is caused by the video engine (LibVLC) D3D11 buffer update timing and is within expected behavior. Since window resizing is not typically performed during a live event, this has no practical impact.

<div style="page-break-before: always;"></div>

## 10. Smart Relocate (Auto Re-link)

When a project file is loaded and source files cannot be found (e.g., drive change or folder moved), the app **automatically searches and re-links** them.

### 10.1 Auto Search (Phase 1)

The following locations are searched in order (stops after 30 seconds or 100,000 files):

1. The same folder as the project file and all its subfolders
2. The last folder where a file was manually selected

Real-time progress is shown in the info area:

```
Searching for missing files... (2/5)  Scanning folders...
```

When complete:

```
Auto-repaired 3 missing file(s).
```

If multiple files with the same name are found, the one whose **parent folder** matches the original path is preferred.

### 10.2 Manual Resolution (Phase 2)

If files remain missing after auto-search, a dialog prompts you to **manually specify one file**. The app then uses that folder as a starting point to attempt re-linking the rest.

### 10.3 Missing File Display

Pads that could not be re-linked are shown with a **red blinking border** and a **[Missing]** badge; playback is disabled.

<div style="page-break-before: always;"></div>

## 11. Settings Dialog (`Ctrl+E`)

![Settings](pic/設定（全体）.png)

| Item | Description | Default |
|:---|:---------|:---|
| Language | Switch display language (日本語 / English). Takes effect after restart | Japanese |
| Fade In Duration | Fade-in time for pads and the standby image (shared) | 1.0 sec |
| Fade Out Duration | Fade duration for pad audio/video, the "At End Position" fade-out, fader moves, and ALL FADE (shared) | 2.0 sec |
| Standby Image | Background image for the video window (drag & drop to set; `×` to clear) | None (black) |
| Fade In | Whether the standby image fades in | ON |
| PA Separate Mode | ON routes BGM+MOV → Left channel, SE → Right channel | OFF |
| MIDI Input Device | Select a MIDI controller (see section 13 for details) | None |
| MIDI Input Mode | Pad, Keyboard, Keyboard (Simple) (see 13.2) | Pad |
| Octave Offset | Shifts received notes by octaves in keyboard modes (-2 to +2) | 0 |
| Rapid Fire Prevention | Ignore interval for repeated presses on the same pad | 100 ms |
| Preload Limit | Maximum file length to preload (restart required after change) | 10 sec |

**Note:** If you change the Language or Preload Limit and press OK, a restart confirmation appears. Press `Y` to restart the app immediately.

<div style="page-break-before: always;"></div>

## 12. Keyboard Shortcuts

### Pad Keys

| Key | Pad Number |
|:---|:---------|
| `1` `2` `3` `4` | 1–4 |
| `Q` `W` `E` `R` | 5–8 |
| `A` `S` `D` `F` | 9–12 |
| `Z` `X` `C` `V` | 13–16 |

### Bank Keys

| Key | Bank |
|:---|:---------|
| `7` / `8` | A / E |
| `U` / `I` | B / F |
| `J` / `K` | C / G |
| `M` / `,` | D / H |

### Action Keys

| Key | Action |
|:---|:---|
| `ESC` | ALL CUT (stop all pads instantly) |
| `Space` | ALL FADE (fade out all pads) |
| `Enter` | PAUSE ALL (pause/resume MOV, PIC (video), BGM) |
| `9` | Toggle LOCK |
| `0` | Toggle FULL SCR |
| `-` | Toggle DISPLAY |
| `L` | TALK (follows the talk button mode) |
| `Y` | Confirm (YES) |
| `N` | Cancel (NO) |

### Menu Shortcuts

| Key | Action |
|:---|:---|
| `Ctrl+N` | New Project |
| `Ctrl+O` | Open Project |
| `Ctrl+S` | Save |
| `Ctrl+Z` | Undo |
| `Ctrl+Y` | Redo |
| `Ctrl+E` | Open Settings dialog |

<div style="page-break-before: always;"></div>

## 13. MIDI Control

By connecting a MIDI controller (drum pad, MIDI keyboard, etc.), you can trigger pads and control the mixer hands-free from a distance. Ideal for stage-side cuing or large-controller setups.

### 13.1 Connecting and Configuring a MIDI Device

1. Connect your MIDI controller to the PC via USB
2. Open the Settings dialog with `Ctrl+E`
3. Select your device from the **MIDI Input Device** dropdown
4. Choose the **MIDI Input Mode** that matches your controller (see 13.2)

The setting is saved automatically and restored on next launch.

> **Tip:** If you disconnect and reconnect the MIDI controller, close and reopen the Settings dialog and reselect the device.

---

### 13.2 MIDI Input Mode

| Mode | Suitable Controller | Available Functions |
|:---|:---|:---------|
| Pad (default) | 16-pad (4×4) + fader controllers | All (13.3–13.5) |
| Keyboard | MIDI keyboards (25 keys, 49 keys, etc.) | All (13.5, 13.6) |
| Keyboard (Simple) | MIDI keyboards | Pads 1–16, ALL CUT, ALL FADE, PAUSE only (13.7) |

---

### 13.3 16-Pad + 4-Fader Controllers (Pad Mode)

Controllers with 16 pads (4×4) and 4 faders work exceptionally well with ikePon. By switching the **PAD BANK (A/B/C)** on the controller, you can control pad triggers, global operations, and mixer functions from a single device.

| PAD BANK | Function | Note Numbers |
|:---|:---|:---|
| **PAD BANK A** | Trigger pads 1–16 | 36–51 |
| **PAD BANK B** | Global operations & bank selection | 52–67 |
| **PAD BANK C** | Mixer memory recall, mute, TALK & ALL CUT, ALL FADE, PAUSE | 68–83 |

---

### 13.4 Note Mapping Details (Pad Mode)

#### PAD BANK A: Pad Triggers (Notes 36–51)

The 4×4 grid maps 1-to-1 to ikePon's 16 pads. The physical layout matches ikePon's screen: **top-left = pad 1, bottom-right = pad 16** (note numbers start at 36 in the bottom-left, the standard drum pad controller layout).

![PAD BANK A](pic/midi_pad_a.png){width=72%}

Hitting a pad behaves the same as pressing the corresponding keyboard key. Velocity has no effect on volume.

#### PAD BANK B: Global Operations & Bank Selection (Notes 52–67)

![PAD BANK B](pic/midi_pad_b.png){width=72%}

| Button | Action |
|:---|:---|
| ALL CUT (52) | Stop all pads instantly |
| ALL FADE (53) | Fade out all pads |
| PAUSE (54) | Pause/resume MOV, PIC (video), BGM |
| TALK (55) | Turn TALK ON / OFF |
| FULL SCR (58) | Toggle video window full-screen |
| DISPLAY (59) | Toggle video window visibility |
| BANK A–H (64–67, 60–63) | Switch bank |

LOCK cannot be operated via MIDI (it is a button you set on the PC before the show; this prevents the lock from being toggled by a mis-hit).

#### PAD BANK C: Mixer Operations (Notes 68–83)

Each column corresponds to TALK, MOV/BGM, SE, MASTER. From the top: M1, M2, M3, and MU at the bottom. Only the leftmost column is, from the top, ALL CUT, ALL FADE, PAUSE, TALK.

![PAD BANK C](pic/midi_pad_c.png){width=72%}

- **ALL CUT (80), ALL FADE (76), PAUSE (72):** Same as 52–54 in PAD BANK B, so you can stop playback without switching PAD BANK
- **TALK (68):** Turn TALK ON / OFF (same as 55)
- **MU (Mute):** Toggle mute for that channel
- **M1–M3 (Memory):** Same as the M1–M3 buttons in the mixer (store or recall a value)

---

### 13.5 CC (Control Change) for Fader Control

Use physical faders or knobs on your controller to control ikePon's mixer faders in real time (Pad and Keyboard modes; disabled in Keyboard (Simple) mode).

| CC Number | Target |
|:---|:---|
| CC 16 / CC 1 (modulation wheel) | TALK fader |
| CC 17 | MOV/BGM fader |
| CC 18 | SE fader |
| CC 19 / CC 7 (volume) | MASTER fader |
| CC 64 (foot switch / sustain pedal) | TALK button (follows the talk button mode) |

CC values (0–127) map directly to fader values (CC 100 = ±0 dB).

**Pickup mode:** Input is ignored until your physical fader reaches (or crosses) the on-screen fader position, so the volume never jumps even if the controller and the screen are out of sync. While the MIDI monitor (13.8) shows "pickup wait", move the fader toward the on-screen value.

> **Setup tip:** Assign your controller's faders 1–4 to CC 16–19 to control TALK, MOV/BGM, SE, MASTER with physical faders, as shown in the diagrams. See your controller's manual for how to change assignments.

---

### 13.6 Keyboard Mode

ikePon functions are assigned to the keys of a MIDI keyboard. White keys trigger pads 1–16, and black keys handle global operations and more.

#### 25 keys (C3–C5)

![MIDI keyboard 25 keys](pic/midi_kb25.png)

- White keys = pads 1–15. Pad 16 is A#4 (black key)
- Black keys = previous and next bank (PREV BANK, NEXT BANK), ALL CUT, ALL FADE, PAUSE, FULL SCR, DISPLAY, TALK
- Direct bank selection and mixer memory and MU are outside the 25-key range. Banks can be switched with previous and next (wraps from 8 to 1 and from 1 to 8)

#### 49 keys (C3–C7)

![MIDI keyboard 49 keys](pic/midi_kb49.png)

- In addition to the 25-key range: D5 = pad 16, E5 = TALK
- White keys F5–C7 = mixer M1, M2, M3, MU (MOV/BGM, SE, MASTER in that order)
- Black keys F#5–A#6 = banks 1–8 (A–H)

#### Octave Offset

Depending on the keyboard, the same key position may send a different octave. **Press the "Key for Pad 1" in the table below and adjust "Octave Offset" in the Settings dialog until the MIDI monitor at the right end of the menu bar shows `→ Pad 1`.**

| Keyboard Example | Key for Pad 1 | Octave Offset |
|:---|:-------|:---|
| 25 keys (C3–C5) | Leftmost key (C3) | 0 |
| 49 keys (C2–C6) | Leftmost key (C2) | +1 |
| 61 keys (C2–C7) | Second C from the left (C3)<br>* The lowest octave is not used | 0 |

> **Tip:** The keyboard's own octave buttons have the same effect, but we recommend using ikePon's "Octave Offset" so the setting can't be changed by an accidental button press during a show.

---

### 13.7 Keyboard (Simple) Mode

The key layout is the same as Keyboard mode, but **only pads 1–16 (including A#4) and ALL CUT, ALL FADE, PAUSE** respond. All other keys, as well as faders, knobs, and foot switches (CC), are ignored.

![Keyboard (Simple) 25 keys](pic/midi_kb25_simple.png)

On a 49-key keyboard, only the same keys as above (plus D5 = pad 16) respond.

Use this mode when an inexperienced operator is at the controls and you want to prevent unexpected results (bank changes, muting, full-screen video, etc.).

---

### 13.8 MIDI Monitor

The right end of the menu bar shows the incoming MIDI message and the function assigned to it (e.g. `MIDI C3 (48) → Pad 1`, `MIDI CC7 = 100 → MASTER`).

- Unassigned keys / CCs are shown as `→ Unassigned`
- When an octave offset is active, it is also shown, e.g. `MIDI C2 (36) +1oct → Pad 1`
- The display clears 5 seconds after the last message

<div style="page-break-before: always;"></div>

## 14. Update History

| Version | Date | Notes |
|:---|:------|:--------------------|
| v2.1.0 | 2026-12-21 | Added per-pad Fade In (picture, sound, and still images).<br>Toggle it with the < badge at the top right of a pad or in the pad details.<br>Added "Fade Out" to "At End Position" (fades out counting back from the End Position and finishes exactly at the End Position).<br>Renamed "After Playback" to "At End Position".<br>For MOV and PIC video, the Start Position and End Position can now be the same, showing that frame as a still image.<br>Added Fade In Duration to Settings (shared by pads and the standby image); the standby image fade-in can now be turned ON/OFF.<br>Restored the standby image fade-in (it now also fades in after a video fade-out).<br>The Tap While Playing icon now shows a letter (C, F, P) in the colored circle.<br>Fixed: for video without an audio track, the yellow playing border did not appear and ALL CUT, ALL FADE did not work (such video is now set to PIC automatically when registered).<br>Video set to the PIC category now plays picture only, without sound, and can be used at the same time as BGM (still images moved to the PIC category).<br>MOV and BGM no longer play at the same time.<br>When you cycle through categories, the "At End Position" and "Tap While Playing" settings for each category are restored.<br>Drag and wheel for Start Position, End Position, and Loop Start Position in pad details now move in 1-second steps (10 seconds with Shift).<br>The pad contents no longer shrink when the pad border becomes thicker during playback.<br>Fixed: still-image fade-out did not work correctly.<br>Fixed: ALL CUT and ALL FADE did not work while a video loop was restarting, etc.<br>Added TALK (lowers the vocal range of BGM/video so MCs are easier to hear; works with the `L` key and foot switch; talk button mode selectable).<br>Mixer is now TALK, MOV/BGM, SE, MASTER (MOVIE and BGM merged into MOV/BGM).<br>Added "Keyboard" and "Keyboard (Simple)" MIDI input modes, plus Octave Offset.<br>Added support for MIDI CC 1, 7, 64; faders now use pickup mode.<br>Fixed: moving a fader via MIDI CC did not change the volume.<br>Assigned TALK to MIDI notes 55, 68 in Pad mode.<br>Added a MIDI monitor at the right end of the menu bar.<br>Added "Recent Files" to the File menu.<br>ALL FADE, PAUSE button text size now matches the other buttons.<br>Audio is now processed at the output device's native sample rate, removing real-time resampling.<br>Assigned ALL CUT, ALL FADE, PAUSE to MIDI notes 80, 76, 72 in Pad mode and moved FULL SCR, DISPLAY to 58, 59 (LOCK is no longer available via MIDI).<br>Exiting the app (× button, File → Exit) now shows an exit confirmation (Y / N) in the information area.<br>If there are unsaved changes it is shown in the warning color, and you can save with Ctrl+S during the confirmation.<br>The mouse cursor on a pad now differs by area (hand for starting playback, left-right arrow for the progress bar, up-down arrow for volume and time, arrow for badges).<br>Improved audio output stability. |
| v1.7.0 | 2026-07-24 | Video window now automatically maintains 16:9 aspect ratio when resized.<br>Changed default rapid-fire prevention time from 500 ms to 100 ms.<br>Removed WASAPI Latency setting from the Settings dialog (now auto-configured internally).<br>Improved MOV "Freeze Last Frame" operation: Fade Out and Cut Out in the right-click menu now work correctly; Pause/Resume is now available to clear the freeze state; ALL CUT reliably clears the freeze state.<br>Improved video/audio restoration when DISPLAY is turned back ON.<br>General stability improvements. |
| v1.6.0 | 2026-07-14 | Fundamentally fixed letterbox/pillarbox white flash (VideoView always-on approach).<br>Fixed: white flash when DISPLAY is turned ON while video is playing.<br>Improved loop playback and audio sync stability.<br>Fixed: audio now plays immediately when a video pad is triggered while DISPLAY is OFF.<br>Cut Out actions are now exempt from interlock (rapid-fire prevention).<br>DISPLAY always starts in OFF state (previous state no longer carried over).<br>App-quit confirmation moved from popup dialog to info area.<br>Added double-launch prevention.<br>Fixed: Bank Details dialog crash.<br>Fixed: video continuing to play when DISPLAY or FULL SCR is operated during a fade-out.<br>Fixed: video failing to stop when DISPLAY is turned ON before a fade-out completes.<br>ALL FADE and PAUSE active state is now immediately cancelled when a pad is tapped.<br>DISPLAY button gray-out time reduced to 1 second. |
| v1.3.0 | 2026-07-11 | Initial release. |
