<div style="page-break-after: always; text-align: center; padding-top: 55mm;">
<p style="font-size: 26pt; font-weight: bold; color: #1a1a2e; margin: 0 0 24px;">ikePon</p>
<p style="font-size: 13pt; color: #333; margin: 0 0 16px;">ユーザーマニュアル / User Manual</p>
<p style="font-size: 11pt; color: #888; margin: 0 0 32px;">v2.9.0</p>
<p style="font-size: 10pt; color: #555; margin: 0;">日本語マニュアルは次のページから始まります。</p>
<p style="font-size: 10pt; color: #555; margin: 0;">English manual starts on the second half of this document.</p>
</div>

# ikePon v2.9 ユーザーマニュアル

---

## 1. アプリケーション概要

**ikePon** は、イベント・ステージ現場向けのポン出しアプリです。

- 最大 8 バンク × 16 パッド（計 128 ファイル）の登録に対応
- 動画・静止画の表示に対応（動画を音無しで流し、BGM と同時に使うことも可能）
- パッド個別に音量・ループ・フェードイン・フェードアウトを設定可能
- 再生し終わったら同じバンクの同じカテゴリの次のパッドへ進む「次を再生」（BGM の流しっぱなし、静止画のスライドショーなど）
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

![メイン画面](pic/メイン画面.png){width=80%}

画面は大きく **6 つのエリア** に分かれています。画面の縦横比は 16:9 です。

| エリア | 場所 | 内容 |
|:---|:---|:---------|
| メニューバー | 最上部 | ファイル操作・編集・Language と、LOCK, FULL SCR, DISPLAY の 3 ボタン（6.4〜6.6 参照）。右端に MIDI モニターとマウスを乗せた場所の説明（13.8 参照） |
| グローバルエリア | 左上 | インフォメーション表示（右下に Y, N ボタン）と ALL CUT, ALL FADE, PAUSE の 3 ボタン |
| BANK | 右上 | バンク A〜H の切り替えボタン（横 4 × 縦 2） |
| KEYPAD | 左下 | 4×4 パッドボタン（1 バンクあたり 16 個） |
| WAVE | 右中 | 最後に再生・右クリック・設定変更した BGM, MOV, SE の波形（5.5 参照） |
| MIXER | 右下 | TALK, MOV/BGM, SE, MASTER の 4 本フェーダーと出力メーター（OUT）（8 参照） |

**インフォメーションの Y, N ボタン：** Y/N の確認が表示されているときだけ押せます（Y は赤、N は青）。`Y` `N` キーと同じ動作です。押した方の枠が一瞬黄色く光ります。

**説明の表示：** ボタン・バッジ・フェーダーなどにマウスを乗せると、メニューバーの右端に説明が白で表示されます。パッドとバンクの上では「KEYPAD 1」「BANK B」のように番号が表示されます（MIDI モニターと同じ書き方なので、MIDI で押したのがどれか確かめられます）。MIDI を受信したときは、5 秒間 MIDI の表示（青）が優先されます。

**ウィンドウの最大化：** 最大化（□ ボタン、タイトルバーのダブルクリック）または `F11` で、モニター全体（タスクバーも隠れます）に表示します。画面の縦横比はそのままで、余った部分は黒になります。
元に戻すには `F11` を押すか、メニューバーの「全画面を解除 (F11)」を選びます。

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
| 素材ごとまとめて保存 | ファイル → 素材ごとまとめて保存... | — |
| 元に戻す | 編集 → 元に戻す | `Ctrl+Z` |
| やり直し | 編集 → やり直し | `Ctrl+Y` |
| 全体設定を開く | 編集 → 全体設定... | `Ctrl+E` |
| 表示言語の切り替え | Language → 日本語, English | — |
| 終了 | ファイル → 終了 | `Ctrl+Q` |

**素材ごとまとめて保存：** USB メモリなどで別の PC へ持っていくときに使います。名前を入れると、その名前のフォルダに `名前.ikp` と `Media` フォルダを作り、全バンクのパッドで使っているファイルを `Media` にコピーします。

- コピーの前に、素材の本数・コピーする量・見つからないファイルが確認として表示されます。保存先の空きが足りないときは止まります
- 違うファイルで名前が重なるときは、`ジングル (2).mp3` のように名前を変えてコピーします
- 同じ場所へもう一度保存すると、前回と同じファイルはコピーを飛ばします
- 見つからないファイルはコピーせず、元の場所のまま保存します
- 保存したあとも、今開いているプロジェクトのままです（コピー先のプロジェクトには切り替わりません）

**ファイルの場所の保存：** `.ikp` と同じフォルダより下にあるファイルは、`.ikp` から見た場所（`Media\ジングル.mp3` など）で保存します。フォルダごと別のドライブや PC へ移しても、そのまま開けます。

**最近使ったファイル：** 最近開いた・保存したプロジェクトを最大 10 件、新しい順に表示します。存在しないファイルを選ぶと、一覧から削除されます。

**Language：** 表示言語（日本語, English）を選びます。日本語が読めない人も見つけられるよう、メニューの見出しは常に「Language」です。選ぶと再起動の確認が表示され、`Y` で再起動して切り替わります。

**元に戻す：** 新規プロジェクト・プロジェクトを開く より前の状態まで戻るときは、インフォメーション欄に確認が表示されます。`Y` で戻す（タイトルのファイル名も前のプロジェクトのものに戻ります）、`N` でキャンセルです。

**アプリの終了：** ウィンドウの × ボタン、ファイル → 終了、または `Ctrl+Q` で、インフォメーション欄に終了の確認が警告色で表示されます。`Y` で終了、`N` でキャンセルです。
未保存の変更があるときは「保存せずに終了しますか？」と表示されます。確認中に `Ctrl+S` で保存すると、通常の確認に切り替わります。

**ヒント：** `.ikp` ファイルをメインウィンドウにドラッグ＆ドロップして開くことができます。また、拡張子ikpを関連付けすることにより、`.ikp` ファイルのダブルクリックで ikePon が起動してプロジェクトを直接読み込めます。

<div style="page-break-before: always;"></div>

## 4. パッドの設定と登録

### 4.1 ファイルの登録

音声・動画・静止画ファイルを **パッドにドラッグ＆ドロップ** するか、パッドを **右クリック → 詳細設定...** でファイルを選択します。

**フォルダのドラッグ＆ドロップ：** フォルダをパッドにドロップすると、フォルダ内のファイルを名前順に、**空いているパッド** へ自動で入れます。

- ドロップしたパッドから右へ、段を越えて空いているパッドを探します（16 番の次は 1 番）
- サブフォルダ・対応していないファイルは無視します。空きがなくなったらそこまでです（入りきらなかった数を表示）
- バンクボタンにドロップすると、そのバンクの 1 番から入れ、バンク名をフォルダ名に変えます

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
- 何も入っていないパッドのカテゴリは BGM です。何も入っていないパッドも PIC にでき、PIC のパッドに動画を入れると PIC のまま入ります（音声ファイルを入れると BGM）

### 4.2 パッド詳細設定ダイアログ

パッドを **右クリック → 詳細設定...** で開きます。

![パッド詳細設定](pic/パッド詳細設定.png)

| 項目 | 説明 |
|:---|:----------|
| ファイル名（フルパス） | 登録されているファイルのパス。別ファイルへの変更は D&D で可。`×` でクリア |
| カテゴリ | `MOV`, `BGM`, `SE`, `PIC` から選択（PIC は静止画・動画・ファイルが空のときのみ。静止画は PIC 固定）。カテゴリを切り替えて戻すと、「再生終了位置での挙動」「再生中タップで一時停止」の選択も元に戻ります |
| 表示名 | パッド上に表示する名前（空欄ならファイル名） |
| パッド背景色 | 8 色から選択（初期値：ダークグレー） |
| 音量 | このパッドのみの音量（100% = 標準、0〜500%）。PIC は音が出ないため設定不可 |
| 再生開始位置 | 途中から再生する場合の開始タイムスタンプ。通常時は `0.00.00`  |
| 再生終了位置 | 途中で終了する場合のタイムスタンプ（空欄 = ファイル末尾）。MOV, PIC の動画は再生開始位置と同じ値にもでき、そのフレームで止めた静止画として表示します（4.3 参照）。静止画では表示時間になります（空欄なら出しっぱなし） |
| ループ再生開始位置 | ループ時の折り返し先（空欄 = 先頭から） |
| フェードイン | チェックすると、再生開始時に映像・音声をフェードインします。時間は全体設定の「フェードイン時間」で一括指定 |
| フェードアウト | チェックすると、終わるとき（再生終了位置で終わるとき、タップで止めるとき）にフェードアウトします。時間は全体設定の「フェードアウト時間」で一括指定（4.3 参照） |
| 再生終了位置での挙動 | `そのまま終了`, `最終フレームで停止`（MOV, PIC の動画のみ）, `ループ`（SE・静止画以外）, `次のBGMを再生`（カテゴリにより `次のMOVを再生`, `次のPICを再生`。SE・表示時間が空欄の静止画以外。7.6 参照） |
| 再生中タップで一時停止 | チェックすると、再生中のタップで一時停止・再開します。チェックしないと停止します（5.2 参照）。SE・静止画は選択不可 |

再生開始位置・再生終了位置・ループ再生開始位置は、マウスのドラッグ・ホイールで **1 秒単位**（`Shift` を押しながらで **10 秒単位**）で調整できます。

「そのまま終了」でフェードアウトにチェックしたとき、フェードアウトが再生開始位置（フェードイン ON のときはフェードインの終わり）と重なる場合は、フェードアウト・フェードインは ON にできません（警告が表示されます）。

### 4.3「再生終了位置での挙動」の動作

| 設定 | フェードアウト OFF | フェードアウト ON |
|:---|:---------|:---------|
| そのまま終了 | 再生終了後、スタンバイ画像に戻る（BGM は無音になる） | 再生終了位置（空欄ならファイル末尾）からフェードアウト時間だけ手前でフェードアウトを始め、再生終了位置でちょうど消える（映像・音声とも） |
| 最終フレームで停止 | 最終フレームで静止して映像を表示し続ける（MOV, PIC の動画のみ）。パッドは黄色点滅状態になる | 同左（終わりではフェードしない）。タップで止めるときにフェードアウト |
| ループ | ループ再生開始位置（または先頭）に戻って繰り返す（SE・静止画以外で有効） | 同左（折り返しではフェードしない）。タップで止めるときにフェードアウト |
| 次を再生 | 同じバンクの同じカテゴリの次のパッドを出す（7.6 参照） | 「そのまま終了」と同じようにフェードアウトしてから次へ |

**静止画の表示時間：** 静止画パッドでは「再生終了位置」が表示時間になります。
時間になると消えます（フェードアウト ON なら、その時間でちょうど消えるようにフェードアウト）。
空欄なら、止めるまで出しっぱなしです。

MOV, PIC の動画で再生開始位置と再生終了位置を同じにすると、そのフレームで止めた静止画として表示できます。
この場合「再生終了位置での挙動」は「最終フレームで停止」に固定されます。
0:00.00 は指定できないため、先頭のフレームは 0:00.01 などを指定してください。

### 4.4 パッドの並べ替え・カット・コピー・ペースト

**ドラッグ＆ドロップ：** 待機中のパッドをクリックしたままドラッグして別のパッドへドロップすると、メニューが出ます。

| メニュー項目 | 動作 |
|:---|:---------|
| 挿入 | ドロップ先へ移し、ドロップ先から右のパッドを 1 つずつ右へずらす（段を越え、16 番の次は 1 番。空いているパッドで止まる） |
| 入れ替え | ドロップ先のパッドと入れ替える |
| 上書き | ドロップ先へ移す（ドロップ先の設定は消え、元の場所は空になる） |
| キャンセル | 何もしない |

動いたパッドは、元の位置から滑るように移動して表示されます。再生中のパッドは挿入・上書きで動かせません。

**カット・コピー・ペースト：** パッドの右クリックメニュー、またはマウスを乗せて `Ctrl+X`（カット）, `Ctrl+C`（コピー）, `Ctrl+V`（ペースト）で操作します。

- ペーストは「挿入」「入れ替え」「上書き」から選びます（右クリックでは「ペースト」にマウスを乗せると右に出ます。`Ctrl+V` ではマウスの位置にキャンセル付きで出ます）
- 挿入は空いたところへコピーした内容を入れ、入れ替えはコピー元のパッドと入れ替えます（別のバンクでも可）
- カットはペーストしたときに移動します（それまで元のパッドはそのまま）
- `Del` でマウスを乗せたパッドを削除します

どれも `Ctrl+Z` で元に戻せます。LOCK ON 時は無効です。

**名前の変更：** パッドの右クリックメニューの「名前を変更」、またはマウスを乗せて `Ctrl+R` で、表示名の上に入力欄が出ます。`Enter` かほかの場所のクリックで確定、`Esc` で取り消しです。空欄にするとファイル名の表示に戻ります。ファイルが入っていないパッドは変更できません。バンクボタンも同じ操作で名前を変えられます。`Ctrl+Z` で元に戻せます。LOCK ON 時は無効です。

### 4.5 パッドボタンの見方

![パッドボタンの見方](pic/pad_anatomy.png){width=100%}

左上の **カテゴリバッジ** はパッドのカテゴリを示します（待機中にクリックするとカテゴリが切り替わります）：

| バッジ | カテゴリ |
|:---|:---------|
| MOV | MOVIE（動画） |
| PIC | PICTURE（静止画、または音無しの動画） |
| BGM | BGM（音楽・環境音など） |
| SE | SE（効果音：常に最初からふたたび再生） |

バッジの文字色は MOV が紫、PIC が濃い赤、BGM が青、SE が緑です。

バッジのタップでの切り替え順は、動画と何も入っていないパッドが MOV → PIC → BGM → SE → MOV、音声ファイルが MOV → BGM → SE → MOV です（静止画は PIC のまま変わりません）。カテゴリごとに「再生終了位置での挙動」「再生中タップで一時停止」の設定を覚えていて、一周して戻ると元の設定に戻ります（アプリ起動中のみ）。

カテゴリバッジの右の **‖ バッジ** は「再生中タップで一時停止」の ON/OFF を示します（緑 = ON、薄いグレー = OFF。SE カテゴリ時は非表示）。
ON なら再生中のタップで一時停止・再開、OFF なら停止します（5.2 参照）。

右上の **＜ バッジ** はフェードイン、**＞ バッジ** はフェードアウトの ON/OFF を示します（明るい = ON、薄い = OFF）。

その右の **再生終了位置での挙動バッジ** は、再生終了位置での動作を示します（クリックで循環変更）：

| アイコン | 再生終了位置での挙動 |
|:---|:---------|
| ■（グレー四角） | そのまま終了（デフォルト） |
| ⇥（右矢印と縦線） | 最終フレームで停止（MOV, PIC の動画のみ有効） |
| ↻（ループ矢印） | ループ再生（SE・静止画以外で有効） |
| ➾（二重の右矢印） | 次の同じカテゴリを再生（SE・表示時間が空欄の静止画以外で有効。7.6 参照） |

選び替えられないとき（SE、表示時間が空欄の静止画）は ■ が暗く表示されます。

‖, ＜, ＞ と再生終了位置での挙動のバッジは、クリックで切り替えます。LOCK OFF なら再生中も切り替えられます（カテゴリは待機中のみ）。

- ＜ は次に出すときから効きます
- ‖, ＞, 再生終了位置での挙動は今の再生にも効きます。終わりの間際に ＞ を ON にした場合は、残りの時間でフェードアウトして再生終了位置でちょうど消えます
- 再生中に ➾ にすると、今の再生が終わったら次のパッドへ進みます。➾ からほかにすると、次へは進みません

右下の **キーバッジ** は対応する PC キーです。クリックすると背景色が次の色に、`Shift`+クリックで前の色に切り替わります（8 色。`Ctrl+Z` で元に戻せます。LOCK ON 時は無効）。

#### マウスオーバーの表示

押せる場所にマウスを乗せると、うっすら白い枠が付きます（カテゴリ, ‖, ＜, ＞, 再生終了位置での挙動, キーのバッジ, 音量, 時間表示）。押せないとき（LOCK ON 中など）は付きません。
マウスを乗せている間、メニューバーの右端に「フェードイン：OFF」「背景色：緑（3/8）」のように今の設定が白で表示されます。それ以外の場所では「KEYPAD 1」のようにパッドの番号が表示されます。

#### マウスカーソルの形

パッド上では、マウスカーソルの形でクリックしたときの動作が分かります。

| カーソル | 場所 | クリックしたときの動作 |
|:---|:-----|:-------|
| 手 | パッド中央（ファイル名のエリア） | 再生開始（再生中は「再生中タップ」の動作） |
| 左右矢印 | 下端のプログレスバー | その位置から再生（5.3 参照） |
| 上下矢印 | 音量表示、左下の現在時間 | 上下ドラッグ・ホイールで変更 |
| 矢印 | 上部のバッジ、余白、キー表示 | バッジは設定の切り替え。それ以外は何も起きない |

パッドにマウスを乗せて `↑` `↓` で音量、`←` `→` で再生位置も変えられます（12 章参照）。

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
| 名前を変更（`Ctrl+R`） | 表示名をその場で変更（4.4 参照） |
| カット（`Ctrl+X`） | パッドをカット（ペーストすると移動。4.4 参照） |
| コピー（`Ctrl+C`） | パッドの全設定をコピー |
| ペースト（`Ctrl+V`） | 右に出る「挿入」「入れ替え」「上書き」から選んで貼り付け（4.4 参照） |
| 削除（`Del`） | パッドの設定を初期化 |
| キャンセル | 何もせずに閉じる |

**再生中のパッド、および MOV の「最終フレームで停止」中のパッド：**

| メニュー項目 | 動作 |
|:---|:---------|
| フェードアウト | フェードアウトして停止（MOV 一時停止中・最終フレーム停止中は映像のみフェード） |
| カットアウト | 即座に停止 |
| 一時停止／再開 | 一時停止・再開（SE カテゴリは無効）。最終フレーム停止中に選択するとフリーズを解除してアイドルに戻します（再生はパッドをタップ） |
| キャンセル | 何もせずに閉じる |

右クリックメニューを開いている間に `ESC` を押すと、メニューを閉じるだけです（ALL CUT にはなりません。もう一度押すと ALL CUT）。

<div style="page-break-before: always;"></div>

## 5. 再生操作

### 5.1 キーボードでの操作

パッドキーのレイアウトは以下のとおりです。キーボード左側の 4×4 のキーが、画面のパッド 1〜16 と同じ並びで対応します。

![パッドキー](pic/pc_keys_pad.png){width=80%}

### 5.2 再生中タップの動作

再生中のパッドを再度押したときの動作は、**‖（再生中タップで一時停止）** と **＞（フェードアウト）** で決まります。

| ‖ | ＞ | MOV, PIC, BGM |
|:---|:---|:--------------------|
| OFF（デフォルト） | ON | フェードアウトして停止 |
| OFF（デフォルト） | OFF | 即座に停止 |
| ON | — | 一時停止 → 再押しで再開（静止画は選択不可） |

**SE カテゴリ：** 再生中に再度タップすると常に最初からふたたび再生されます。SE を止めるときは、右クリックのフェードアウト・カットアウト、または ALL FADE, ALL CUT を使います。

**同カテゴリの別パッドを再生した場合：** 旧パッドを即座に停止して新パッドを再生します。旧パッドのフェードアウトが ON でも、フェードアウトは待たずに即座に切り替えます（次のパッドを出すことを優先）。

**MOV と BGM は同時に鳴らしません。** MOV の再生中に BGM を出すと MOV（音声・映像）を停止し、BGM の再生中に MOV を出すと BGM を停止します。MOV のフェードアウト中に BGM や MOV を出した場合は、フェードアウトを打ち切って新しいパッドを再生します。

**PIC は BGM と同時に出せます。** 映像は 1 つしか出せないため、PIC と MOV は後から出した方に切り替わります（前の映像には戻りません）。

<div style="page-break-before: always;"></div>

**再生中に次のパッドを出したときの切り替え方：**

| 今出ているもの → 新しいパッド | 切り替え方 |
|:------|:---------|
| BGM（フェードアウト ON）→ BGM（フェードイン ON） | クロスフェード（前の BGM をフェードイン時間でフェードアウトしながら、新しい BGM をフェードイン） |
| BGM → BGM（上記以外） | 前の BGM を即座に止めて、新しい BGM を出す |
| MOV → BGM, BGM → MOV, 映像（MOV, PIC）→ 映像 | 前のパッドを即座に止めて、新しいパッドを出す |
| PIC → BGM, BGM → PIC | 切り替えなし（同時に出せる） |

- 新しいパッドのフェードインが ON なら、新しいパッドはフェードインで始まります

### 5.3 プログレスバーによるシーク

再生中にパッド下部の **プログレスバー** をクリックすると、クリックした位置に即ジャンプします。音声と映像は同時にシークされます。

また、パッド左下の **時間表示** をドラッグ・ホイール操作することでもシークできます。

### 5.4 インターロック

同一パッドへの連打（デフォルト 100 ms 以内）は無視されます（設定で変更可）。

<div style="page-break-before: always;"></div>

### 5.5 波形（WAVE）

最後に再生した・右クリックした・設定を変えた **BGM, MOV, SE のパッド** の波形を表示します（PIC のパッドでは切り替わりません。起動直後・プロジェクトを開いた直後は空です）。見出しにはカテゴリと表示名、表示していないバンクのパッドなら「[A]」などのバンク名が付きます。

- **SE が鳴り終わったとき：** その SE の前に表示していた BGM, MOV がまだ鳴っていれば、そちらの波形に戻ります
- **波形の高さ：** パッドの音量に合わせて変わります。100% を超えて音が割れる部分はオレンジで表示されます

- **再生中：** 再生位置に白い線、右上に「残り」の時間が表示されます。線が右端まで来ると、次の画面へ送ります
- **シーク：** 再生中に波形をクリックすると、その位置へ移動します

| 操作 | 動作 |
|:---|:---------|
| ホイール | 拡大・縮小（マウスの位置を中心に） |
| 上下ドラッグ | 拡大・縮小 |
| 左右ドラッグ | スクロール |
| マウスを乗せて `↑` `↓` | 拡大・縮小（`Shift` で大きく） |
| マウスを乗せて `←` `→` | スクロール（`Shift` で大きく） |
| ◀ ▶ ボタン（見出しの右端） | 半画面ずつスクロール |
| −, ＋ ボタン（見出しの右端） | 縮小・拡大 |

**開始位置・終了位置・ループ再生開始位置：** 波形の上に線で表示されます。

| 線 | 意味 |
|:---|:---------|
| 黄色の線（上に ◤） | 再生開始位置 |
| 黄色の線（上に ◥） | 再生終了位置 |
| 赤い線（下に ↪） | ループ再生開始位置（「再生終了位置での挙動」がループのときだけ） |

- 一度も再生されない部分は暗く表示されます（ループ再生開始位置が開始位置より前のときは、その間を半分の暗さで表示）
- **右クリック** で、その位置を開始位置・終了位置・ループ再生開始位置にできます
- **線をドラッグ** して動かすこともできます
- 変更は次に再生するときから効きます（パッド詳細設定と同じ）。`Ctrl+Z` で元に戻せます。LOCK ON 時は変更できません

<div style="page-break-before: always;"></div>

## 6. グローバル操作

### 6.1 ALL CUT（赤ボタン / `ESC`）

全パッドを即座に一括停止します。ボーダーが黄色にフラッシュし、動画も同時に停止します。MOV の「最終フレームで停止」状態も解除されます。

右クリックメニュー・メニューバーを開いている間の `ESC` は、メニューを閉じるだけです。もう一度押すと ALL CUT になります。

### 6.2 ALL FADE（青ボタン / `Space`）

再生中の全パッドをフェードアウトで停止します。MOV の「最終フレームで停止」状態のパッドがある場合も有効で、映像をフェードアウトします（音声は無音のまま）。

### 6.3 PAUSE（緑ボタン / `Enter`）

再生中の MOV, PIC（動画）, BGM のパッドを一時停止します（SE は対象外）。MOV と BGM は同時に鳴らないため、対象は最大で「MOV または BGM の 1 つ」と「PIC の動画 1 つ」です。

- 一時停止中：PAUSEボタンのボーダーが黄色になり、一時停止中の各パッドがじんわり点滅
- もう一度押すと全パッドを再開（PAUSEボタンのボーダーが緑に戻る）
- 一時停止中に該当パッドの再生が終了した場合、PAUSE 状態は自動解除されます

LOCK, FULL SCR, DISPLAY は、メニューバーの行（Language の右）にあります。

### 6.4 LOCK（暗赤ボタン / `8` キー）

操作ロックをトグルします。ON 時はボーダーが黄色、背景が明るい赤に変わります。

**LOCK ON 時に制限される操作：**

- パッドのカテゴリ変更・D&D・ファイルやフォルダの D&D 割り当て
- パッドの ‖, ＜, ＞, 再生終了位置での挙動のバッジの切り替え・パッドの音量（時間表示は操作できます）
- パッド・バンクの背景色（キーバッジのクリック）・名前の変更
- 波形の開始位置・終了位置・ループ再生開始位置の変更
- アイドル状態のパッドの右クリックメニュー（再生中・最終フレーム停止中は右クリック可）
- カット・コピー・ペースト・削除（`Ctrl+X`, `Ctrl+C`, `Ctrl+V`, `Del`）
- バンクの D&D・右クリックメニュー
- FULL SCR・DISPLAY の変更

ミキサー部（フェーダー・MU・メモリ）は LOCK ON 中も操作できます。

### 6.5 FULL SCR（暗緑ボタン / `9` キー）

動画ウィンドウの全画面/ウィンドウモードをトグルします。操作後 1 秒間グレーアウトし、連打を防止します。LOCK ON 時は無効です。

### 6.6 DISPLAY（暗緑ボタン / `0` キー）

動画ウィンドウを表示・非表示でトグルします。操作後 1 秒間グレーアウトし、連打を防止します。LOCK ON 時は無効です。

- DISPLAY が **OFF** の状態でも動画・静止画パッドをトリガーできます（音声は通常通り再生）。DISPLAY を ON にすると映像が即座に表示されます

<div style="page-break-before: always;"></div>

## 7. バンク（BANK）の使い方

### 7.1 バンクの構成

8 つのバンク（A〜H）がそれぞれ 16 個のパッドを持ちます。バンクキーのレイアウトは以下のとおりです（画面のバンクボタンと同じ 横 4 × 縦 2 の並び。H は `;` キー）。

![バンクキー](pic/pc_keys_bank.png){width=80%}

現在選択中のバンクは **黄色のボーダー** でハイライトされます。

| バンクボタンの枠 | 意味 |
|:---|:---------|
| 黄色の太枠 | 表示中のバンク |
| 薄い黄色 | 表示していないバンクで再生中（一時停止中・フェードアウト中・静止画表示中・最終フレーム停止中も含む） |

バンクボタンの右のキーバッジをクリックすると、パッドと同じく背景色が切り替わります（`Shift`+クリックで逆順）。名前は右クリックの「名前を変更」か `Ctrl+R` で、その場で変えられます（4.4 参照）。

### 7.2 バンクの切り替え

バンクキー（またはバンクボタン）でいつでも切り替えられます。再生中でも再生は止まらず、パッドの表示だけが切り替わります。

- MOV と BGM を同時に鳴らさない・映像は 1 つ、のルールはバンクをまたいで働きます（例：Bank A の BGM の再生中に Bank B の BGM を出すと、A の BGM が止まる）
- ALL CUT, ALL FADE, PAUSE はすべてのバンクの再生中のパッドが対象です
- プロジェクトを開くと、表示中のバンクを先に読み込みます。読み終わればすぐ操作でき、残りのバンクは裏で読み込みます。読み込み中のバンクを表示すると、パッドがグレー表示になります

### 7.3 バンクの並べ替え・カット・コピー・ペースト

バンクボタンをドラッグして別のバンクボタンへドロップすると、パッドと同じく「挿入」「入れ替え」「上書き」「キャンセル」のメニューが出ます（4.4 参照）。挿入は A → B → … → H → A の順にずらし、空のバンク（パッドが全部空）で止まります。

カット・コピー・ペースト・削除も、パッドと同じく右クリックメニュー、またはバンクボタンにマウスを乗せて `Ctrl+X`, `Ctrl+C`, `Ctrl+V`, `Del` で操作できます（削除は確認あり）。

フォルダをバンクボタンにドロップすると、ファイルを自動で配置してバンク名をフォルダ名に変えます（4.1 参照）。

再生中は、バンクの挿入・入れ替え・上書きはできません。LOCK ON 時は無効です。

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
| 名前を変更（`Ctrl+R`） | バンク名をその場で変更 |
| カット（`Ctrl+X`） | バンクをカット（ペーストすると移動） |
| コピー（`Ctrl+C`） | バンク詳細設定およびバンク内 16 パッドの全設定をコピー |
| ペースト（`Ctrl+V`） | 右に出る「挿入」「入れ替え」「上書き」から選んで貼り付け |
| 削除（`Del`） | バンク詳細設定およびバンク内の全パッドを初期化（確認あり） |
| キャンセル | 何もせずに閉じる |

<div style="page-break-before: always;"></div>

### 7.6 次を再生

「再生終了位置での挙動」を **次を再生**（➾。パッド詳細設定では「次のBGMを再生」「次のMOVを再生」「次のPICを再生」）にすると、そのパッドが再生終了位置まで再生したら、**同じバンクの同じカテゴリの次のパッド** を出します。BGM の流しっぱなしや、静止画のスライドショーに使えます。
特別なモードはなく、パッドを普通にタップして始めます（キーボード・MIDI も同じ）。

- **順番：** 左→右、一段下がってまた左→右。16 番の次は 1 番に戻ります。ほかのカテゴリのパッドとファイルのないパッドは飛ばします
- **続くかどうかは次のパッドの設定で決まります：** 次のパッドも「次を再生」ならさらに続きます。「そのまま終了」なら 1 回再生して止まり、「ループ」ならそこでループし続けます（例：1 → 2 → 3 と流して 4 でループ）
- **SE では使えません。** 静止画は表示時間（再生終了位置）があるときだけ使えます
- **映像と音は別々に進みます：** PIC と BGM は同時に進められます（別のバンクでも可）。MOV と BGM は同時に鳴らしません

**つなぎ方：**

| 今のパッド → 次のパッド | つなぎ方 |
|:------|:---------|
| BGM（フェードアウト ON）→ BGM（フェードイン ON） | クロスフェード（今の BGM のフェードアウトが始まると、次の BGM を始める） |
| BGM のそれ以外の組み合わせ | 今の BGM が終わってから次を始める |
| MOV, PIC → MOV, PIC | 今の映像が消えてから次を出す |

**途中の操作：**

| 操作 | 動作 |
|:---|:---------|
| 再生中のパッドをタップ | 再生中タップの設定どおり。停止なら次へは進まない。一時停止なら、再開して最後まで再生すれば次へ進む |
| ほかのパッドをタップ | 普通の再生と同じ（同じカテゴリなら今のパッドは止まり、新しいパッドの設定で続くかが決まる） |
| 再生中に ➾ のバッジを切り替える | ➾ にすると今の再生が終わったら次へ進む。ほかにすると次へは進まない |
| 右クリックのフェードアウト・カットアウト, ALL CUT, ALL FADE | 次へは進まない |

バンクを切り替えても続きます。

<div style="page-break-before: always;"></div>

## 8. ミキサー（MIXER）の使い方

4 本の縦フェーダーで各カテゴリの音量などを調整します。右端は出力メーター（OUT）です（8.5 参照）。フェーダー・ボタンにマウスを乗せると、メニューバーの右端に説明が表示されます。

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
| ON/OFF ボタン<br>（クリック、`M` キー） | TALK の ON / OFF（ON 中はボタンの枠が黄色） |
| TALK フェーダー | ON 中にどれだけ下げるかを設定（0〜127。127 で約 -15 dB） |
| 切替, 押す間 ボタン | トークボタンモードを選択（下表。選んでいる方の枠が黄色） |

| トークボタンモード | 動作 |
|:---|:---------|
| 切替（初期値） | ボタン・`M` キー・フットスイッチを押すたびに ON / OFF が切り替わる |
| 押す間 | ボタン（マウス）・`M` キー・フットスイッチのどれかを押している間だけ ON。離すと元の状態に戻る |

- SE には効きません（MOV/BGM のみ）
- ON / OFF やフェーダー操作による変化はなめらかに行われるため、ノイズは出ません
- プロジェクトにはフェーダー位置のみ保存されます（ON / OFF 状態は保存されません）
- v1.7 以前のプロジェクトを開くと、旧 BGM フェーダーの値が MOV/BGM に使われ、TALK は 0 になります

### 8.5 OUT（出力メーター）

最終出力（MASTER・ミュート・TALK を通したあと）の L, R の音量を表示します（-48〜0 dB）。

- 一番大きかった所に細い線が 1.5 秒残ります
- 0 dB に届くと上端に赤い印が点きます（音割れの目安）。メーターをクリックすると消えます
- PA セパレートモードのときは、下の表示が「BGM」「SE」になります（L = BGM, MOV、R = SE）

<div style="page-break-before: always;"></div>

## 9. 動画ウィンドウ

### 9.1 ウィンドウ操作

- ウィンドウの位置・サイズはアプリ終了時に自動保存され、次回起動時に復元されます
- 映像が映る部分（上のタイトルバーを除く）は、常に **16:9** です。ウィンドウのサイズを変えても 16:9 を保ちます
- 最大化・全画面にしたとき、モニターが 16:9 でない場合は、16:9 の範囲を真ん中に表示し、周りは黒になります
- 映像の上で **右クリック** すると、映る部分が 1280×720 のサイズに戻ります（最小は 320×180）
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
| フェードイン時間 | パッドのフェードイン、スタンバイ画像のフェードインの秒数（共通） | 1.0 秒 |
| フェードアウト時間 | パッドのフェードアウト（再生終了位置・タップで止めるとき）、フェーダーのフェード移動、ALL FADE のフェード秒数（共通） | 2.0 秒 |
| スタンバイ画像 | 動画ウィンドウの背景画像（D&D で設定、`×` でクリア） | なし（黒画面） |
| フェードイン | スタンバイ画像をフェードインで表示するか | ON |
| PAセパレートモード | ON にすると BGM+MOV → L チャンネル、SE → R チャンネルで出力 | OFF |
| MIDI 入力デバイス | MIDIコントローラーを選択（詳細は「13. MIDIコントロール機能」を参照） | なし（無効） |
| MIDI入力モード | パッド, キーボード, キーボード（シンプル）（13.2 参照） | パッド |
| オクターブ補正 | キーボード系モードで受信ノートをオクターブ単位でずらす（-2〜+2） | 0 |
| 連打防止時間 | 同一パッドの連打を無視する時間 | 100 ms |
| プリロード上限 | プリロードする最大ファイル長（変更後は再起動が必要） | 10 秒 |

**注意：** プリロード上限を変更して OK を押すと、再起動確認が表示されます。`Y` で即座にアプリを再起動します。表示言語はメニューの Language で切り替えます（3 参照）。

<div style="page-break-before: always;"></div>

## 12. キーボードショートカット一覧

### キーボード全体の配置

![キーボード全体](pic/pc_keys_all.png){width=100%}

`Ctrl` を押しながら：

![キーボード全体（Ctrl を押しながら）](pic/pc_keys_ctrl.png){width=100%}

- `↑` `↓` `←` `→` は `Shift` を押しながらで 10 倍です
- `Y` `N` は確認が表示されているときだけ効きます
- 図は日本語配列です。英語配列でも同じ位置のキー（`;` を含む）で操作できます

<div style="page-break-before: always;"></div>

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
| `U` `I` `O` `P` | A〜D |
| `J` `K` `L` `;` | E〜H |

### アクションキー

| キー | 動作 |
|:---|:---|
| `ESC` | ALL CUT（全パッドを即座に停止）。メニュー表示中はメニューを閉じるだけ |
| `Space` | ALL FADE（全パッドをフェードアウト） |
| `Enter` | PAUSE ALL（MOV, PIC（動画）, BGM を一時停止・再開） |
| `8` | LOCK トグル |
| `9` | FULL SCR トグル |
| `0` | DISPLAY トグル |
| `M` | TALK（トークボタンモードに従う） |
| `F11` | メイン画面の全画面トグル（2 章参照） |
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
| `Ctrl+Q` | 終了 |

### 編集ショートカット（マウスを乗せたパッド・バンク）

| キー | 動作 |
|:---|:---|
| `Ctrl+X` | カット（ペーストすると移動） |
| `Ctrl+C` | コピー |
| `Ctrl+V` | ペースト（「挿入」「入れ替え」「上書き」「キャンセル」のメニュー） |
| `Del` | 削除（バンクは確認あり） |
| `Ctrl+R` | 名前を変更 |

### マウスを乗せたパッドの操作

| キー | 動作 |
|:--|:----------|
| `↑` / `↓` | 音量を 1% 上げる・下げる（`Shift` を押しながらで 10%） |
| `←` / `→` | 再生位置を 1 秒戻す・進める（`Shift` を押しながらで 10 秒。再生中・一時停止中のみ） |

- 押し続けると続けて変わります
- 波形にマウスを乗せているときは、波形の拡大・縮小（`↑` `↓`）とスクロール（`←` `→`）になります（5.5 参照）
- LOCK ON 中は音量は変えられません
- パッドにマウスが乗っていないときに押すと、インフォメーション欄に警告が表示されます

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
| BANK A〜H（64〜67, 60〜63） | バンクを切り替え |

56〜59 は割り当てなしです。LOCK, FULL SCR, DISPLAY は MIDI からは操作できません（本番前に PC で設定するボタンのため。押し間違いで切り替わる事故を防ぎます）。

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
- 黒鍵 = バンク前・次（PREV BANK, NEXT BANK）、ALL CUT, ALL FADE, PAUSE、TALK
- バンクの直接指定、ミキサーのメモリ・MU は 25 鍵の範囲外です。バンクは前・次で切り替え可能です（8 の次は 1、1 の前は 8）

#### 49 鍵（C3〜C7）

![MIDIキーボード 49鍵](pic/midi_kb49.png)

- 25 鍵の範囲に加えて、D5 = パッド 16、E5 = TALK
- F5〜C7 の白鍵 = ミキサーの M1, M2, M3, MU（MOV/BGM, SE, MASTER の順）
- F#5〜A#6 の黒鍵 = バンク 1〜8（A〜H）

#### オクターブ補正

鍵盤によって、同じ位置の鍵でも送られる音の高さ（オクターブ）が違います。**下の表の「パッド 1 にする鍵」を押して、メニューバー右端の MIDI モニターに `→ KEYPAD 1` と表示されるように**、設定ダイアログの「オクターブ補正」を合わせてください。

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

不慣れなオペレーターが操作する場合など、思わぬ操作（バンクが変わる、ミュートされる など）を避けたいときに使ってください。

---

### 13.8 MIDI モニター

メニューバーの右端に、受信した MIDI 信号と、それに割り当てられた機能を表示します（例：`MIDI C3 (48) → KEYPAD 1`、`MIDI CC7 = 100 → MASTER`）。

- 割り当てのない鍵盤・CC は `→ 割り当てなし` と表示されます
- オクターブ補正中は `MIDI C2 (36) +1oct → KEYPAD 1` のように補正値も表示されます
- 最後の受信から 5 秒で消えます
- MIDI の表示は青、マウスを乗せた場所の説明（2 参照）は白で表示されます。MIDI を受信してから 5 秒間は MIDI の表示が優先されます

<div style="page-break-before: always;"></div>

## 14. 更新履歴

| バージョン | 日付 | 内容 |
|:---|:------|:--------------------|
| v2.9.0 | 2026-12-30 | 動画ウィンドウの映像が映る部分（タイトルバーを除く）を、常に 16:9 にするよう変更（これまではタイトルバーを含めたウィンドウ全体が 16:9 だった）。<br>最大化・全画面でモニターが 16:9 でない場合は、16:9 の範囲を真ん中に表示するよう変更。<br>動画ウィンドウのサイズを映る部分で扱うよう変更（初期サイズは 1280×720、最小は 320×180）。<br>DISPLAY を表示したまま終了すると、動画ウィンドウの位置・サイズが保存されない不具合を修正。 |
| v2.7.0 | 2026-12-29 | 「素材ごとまとめて保存」を追加（フォルダに .ikp と Media フォルダを作り、使っているファイルをコピー）。<br>`.ikp` と同じフォルダより下にあるファイルは、`.ikp` から見た場所で保存するよう変更（フォルダごと別のドライブ・PC へ移しても開ける）。<br>SE のパッドも波形に表示するよう変更（SE が鳴り終わったら、まだ鳴っている BGM, MOV の波形に戻る）。<br>波形の高さをパッドの音量に合わせ、音が割れる部分をオレンジで表示。<br>その他軽微な修正（波形の ◀ ▶ −, ＋ ボタンを見出しの右端へ移し波形を横に広く、余白・高さの調整など）。 |
| v2.6.0 | 2026-12-29 | 画面を 16:9 にして配置を変更（LOCK, FULL SCR, DISPLAY はメニューバーの行へ、バンクは横 4 × 縦 2）。<br>波形（WAVE）を追加（再生位置・残り時間の表示、クリックでシーク、拡大・縮小・スクロール）。<br>波形の上で再生開始位置・再生終了位置・ループ再生開始位置を表示し、右クリック・ドラッグで変えられるよう変更。<br>出力メーター（OUT）を追加。<br>キーの割り当てを変更（バンク `U` `I` `O` `P` / `J` `K` `L` `;`、LOCK `8`、FULL SCR `9`、DISPLAY `0`、TALK `M`）。<br>マウスを乗せたパッドの音量を `↑` `↓`、再生位置を `←` `→` で変えられるよう変更。<br>パッド・バンクの名前をその場で変えられるよう変更（`Ctrl+R`、右クリックの「名前を変更」）。<br>キーバッジのクリックで背景色を切り替えられるよう変更（`Shift`+クリックで逆順）。<br>TALK にトークボタンモードの「切替」「押す間」ボタンを追加。<br>インフォメーション欄に Y, N ボタンを追加（確認があるときだけ押せる）。<br>右クリックメニューに「キャンセル」を追加し、メニュー表示中の `ESC` はメニューを閉じるだけに変更。<br>MIDI の FULL SCR, DISPLAY（ノート 58, 59、キーボードモードの C#4, D#4）を廃止。<br>その他軽微な修正（メイン画面の最大化でモニター全体に表示、マウスを乗せた場所の説明、前のプロジェクトへ戻すときの確認、`Ctrl+Q` で終了、音量を直接入力したあとの元に戻すの不具合修正など）。 |
| v2.4.0 | 2026-12-26 | 「再生終了位置での挙動」に「次を再生」（➾）を追加（同じバンクの同じカテゴリの次のパッドへ進む）。<br>パッド・バンクの D&D で「挿入」「入れ替え」「上書き」を選べるよう変更。<br>パッド・バンクのカット・コピー・ペースト・削除に対応（右クリック, `Ctrl+X`, `Ctrl+C`, `Ctrl+V`, `Del`）。<br>フォルダをパッド・バンクにドロップすると、空いているパッドへ自動で配置。<br>再生中でもバンクを切り替えられるよう変更（再生は止まらない）。<br>フェードアウトを独立した設定（＞ バッジ）に、再生中タップを「停止」「一時停止」（‖ バッジ）に変更。<br>再生中に次のパッドを出したとき、即座に切り替えるよう変更（BGM のフェードアウト ON → フェードイン ON はクロスフェード）。<br>静止画の「再生終了位置」を表示時間として使えるよう変更。<br>LOCK OFF なら再生中もバッジを切り替えられるよう変更（LOCK ON 中はパッドの音量も変更不可）。<br>パッドの小ボタンにマウスを乗せると、メニューバー右端に説明を表示。<br>メニューに Language を追加。<br>音声出力でブザーのような音が鳴り続けることがある不具合を修正。<br>その他軽微な修正（読み込みの高速化、アイコン・色・マウスオーバー表示の調整、ダイアログのチェックボックス化など）。 |
| v2.1.0 | 2026-12-21 | パッドごとのフェードイン（＜ バッジ）を追加。<br>動画を PIC にすると音無しで映像だけを流せ、BGM と同時に使えるよう変更（静止画も PIC）。<br>MOV と BGM を同時に鳴らさないよう変更。<br>MOV, PIC の動画で再生開始位置と再生終了位置を同じにして、そのフレームを静止画として表示できるよう変更。<br>スタンバイ画像のフェードインを ON/OFF できるよう変更（時間は全体設定のフェードイン時間）。<br>TALK 機能を追加（BGM・動画の声の帯域を下げて、MC を聞き取りやすくする）。<br>ミキサーを TALK, MOV/BGM, SE, MASTER の 4 本に変更。<br>MIDI にキーボードモード, オクターブ補正, CC 1, 7, 64（ピックアップ方式）, MIDI モニターを追加し、パッドモードのノート割り当てを変更。<br>ファイルメニューに「最近使ったファイル」を追加。<br>アプリ終了の確認を Y/N で表示し、未保存のときは警告色で表示するよう変更。<br>音声出力の安定性を向上。<br>その他軽微な修正・不具合の修正。 |
| v1.7.0 | 2026-07-24 | 動画ウィンドウのサイズを変えたとき、16:9 を自動で保つよう変更。<br>連打防止時間の初期値を 500 ms から 100 ms に変更。<br>MOV の「最終フレームで停止」中に、右クリックのフェードアウト・カットアウト・一時停止／再開と ALL CUT が効くよう改善。<br>その他軽微な修正・安定性の向上。 |
| v1.6.0 | 2026-07-14 | 動画ウィンドウが白くちらつく不具合を修正（黒帯部分、DISPLAY ON 時）。<br>二重起動の防止を追加。<br>DISPLAY は毎回 OFF で起動するよう変更。<br>ALL FADE・PAUSE 中にパッドをタップすると、すぐに解除するよう変更。<br>その他軽微な修正・不具合の修正（ループ再生・音声同期の安定化など）。 |
| v1.3.0 | 2026-07-11 | 初版リリース。 |

<div style="page-break-before: always;"></div>

<!-- EN_START -->

# ikePon v2.9 User Manual

---

## 1. Application Overview

**ikePon** is a sound/video cue player designed for events and stage productions.

- Supports up to 8 banks × 16 pads (128 files total)
- Supports video and still-image display (video can also be played without sound alongside BGM)
- Per-pad volume, loop, fade-in, and fade-out settings
- "Play Next": when a pad finishes, the next pad of the same category in the bank starts (continuous BGM, still-image slideshows, etc.)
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

![Main Screen](pic/メイン画面.png){width=64%}

The screen is divided into **6 areas**. The aspect ratio is 16:9.

| Area | Location | Content |
|:---|:---|:---------|
| Menu Bar | Top | File, Edit, Language menus and the LOCK, FULL SCR, DISPLAY buttons (see 6.4–6.6). MIDI monitor and descriptions of what the mouse is over at the right end (see 13.8) |
| Global Area | Upper left | Information display (Y, N buttons at the bottom right) + ALL CUT, ALL FADE, PAUSE buttons |
| BANK | Upper right | Bank A–H selection buttons (4 across × 2 rows) |
| KEYPAD | Lower left | 4×4 pad buttons (16 pads per bank) |
| WAVE | Middle right | Waveform of the BGM, MOV or SE pad last played, right-clicked or changed (see 5.5) |
| MIXER | Lower right | TALK, MOV/BGM, SE, MASTER faders and the output meter (OUT) (see 8) |

**Y, N buttons in the information area:** Available only while a Y/N confirmation is shown (Y is red, N is blue). They work the same as the `Y` `N` keys. The border of the button you pressed flashes yellow.

**Descriptions:** When the mouse is over a button, badge, fader, etc., a description is shown in white at the right end of the menu bar. Over pads and banks, the number is shown, e.g. "KEYPAD 1", "BANK B" (written the same way as the MIDI monitor, so you can check which one a MIDI message triggered). When a MIDI message arrives, the MIDI display (blue) takes priority for 5 seconds.

**Maximizing the window:** Maximizing (the □ button or double-clicking the title bar) or pressing `F11` shows the app on the whole monitor (the taskbar is hidden too). The aspect ratio stays the same, and the extra area is black.
To go back, press `F11` or choose "Exit full screen (F11)" in the menu bar.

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
| Save with Media | File → Save with Media... | — |
| Undo | Edit → Undo | `Ctrl+Z` |
| Redo | Edit → Redo | `Ctrl+Y` |
| Open Settings | Edit → Settings... | `Ctrl+E` |
| Display language | Language → 日本語, English | — |
| Exit | File → Exit | `Ctrl+Q` |

**Save with Media:** Use this to take a project to another PC, for example on a USB stick. Enter a name, and a folder with that name is created containing `name.ikp` and a `Media` folder; all files used by the pads in every bank are copied into `Media`.

- Before copying, a confirmation shows the number of files, the amount to copy and any files that were not found. It stops if there is not enough free space
- If different files have the same name, they are copied with names such as `Jingle (2).mp3`
- When you save to the same place again, files that are unchanged since the last time are skipped
- Files that were not found are not copied and keep their original paths
- After saving, the current project stays open (it does not switch to the copy)

**How file locations are saved:** Files in the same folder as the `.ikp` or below it are saved relative to the `.ikp` (such as `Media\Jingle.mp3`). You can move the whole folder to another drive or PC and open it as is.

**Recent Files:** Shows up to 10 recently opened or saved projects, newest first. Selecting a file that no longer exists removes it from the list.

**Language:** Selects the display language (日本語, English). So that people who cannot read Japanese can find it, the menu heading is always "Language". After selecting, a restart confirmation appears; press `Y` to restart and switch.

**Undo:** When undoing would go back past New Project or opening a project, a confirmation appears in the information area. Press `Y` to go back (the file name in the title also returns to the previous project) or `N` to cancel.

**Exiting the app:** Clicking the window's × button, File → Exit, or `Ctrl+Q` shows an exit confirmation in the warning color in the information area. Press `Y` to exit or `N` to cancel.
If there are unsaved changes, "Exit without saving?" is shown. Pressing `Ctrl+S` during the confirmation saves the project and switches to the normal confirmation.

**Tip:** You can open `.ikp` files by dragging them onto the main window. You can also associate the `.ikp` extension with ikePon so that double-clicking an `.ikp` file launches the app and loads the project directly.

<div style="page-break-before: always;"></div>

## 4. Pad Settings and Registration

### 4.1 Registering Files

**Drag and drop** an audio, video, or still-image file onto a pad, or right-click a pad and select **Details...** to choose a file.

**Dropping a folder:** Drop a folder onto a pad to place its files, in name order, into the **empty pads** automatically.

- Empty pads are searched from the pad you dropped on, to the right and across rows (pad 16 is followed by pad 1)
- Subfolders and unsupported files are ignored. It stops when there are no more empty pads (the number of files left out is shown)
- Drop a folder onto a bank button to fill that bank from pad 1 and rename the bank to the folder name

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
- Empty pads are BGM. An empty pad can also be set to PIC; a video put into a PIC pad stays PIC (an audio file makes it BGM)

### 4.2 Pad Details Dialog

Open by right-clicking a pad and selecting **Details...**

![Pad Details](pic/パッド詳細設定.png)

| Item | Description |
|:---|:----------|
| File Path | Path of the registered file. Drag & drop to change; `×` to clear |
| Category | Select `MOV`, `BGM`, `SE`, or `PIC` (PIC is for still images, video, and empty pads only; still images are always PIC). If you switch the category and then switch back, the "At End Position" and "Pause on Tap" selections are restored |
| Display Name | Name shown on the pad (blank = filename) |
| Pad Color | Choose from 8 colors (default: dark gray) |
| Volume | Per-pad volume (100% = standard, 0–500%). Not available for PIC, which has no sound |
| Start Position | Timestamp to start playback mid-file (normally `0:00:00`) |
| End Position | Timestamp to stop playback (blank = end of file). For MOV and PIC video, it can be the same as the Start Position to show that frame as a still image (see 4.3). For still images, it is the display time (blank = shown until stopped) |
| Loop Start Position | Loop return point (blank = from beginning) |
| Fade In | When checked, fades in the picture and sound when playback starts. The duration is set by "Fade In Duration" in Settings |
| Fade Out | When checked, fades out when the pad ends (at the End Position, or when stopped by a tap). The duration is set by "Fade Out Duration" in Settings (see 4.3) |
| At End Position | `Stop`, `Freeze Last Frame` (MOV and PIC video only), `Loop` (not for SE or still images), `Play Next BGM` (`Play Next MOV`, `Play Next PIC` by category; not for SE or still images with a blank display time; see 7.6) |
| Pause on Tap | When checked, tapping a playing pad pauses/resumes it. When unchecked, the tap stops it (see 5.2). Not available for SE or still images |

Start Position, End Position, and Loop Start Position can be adjusted by mouse drag or wheel in **1-second steps** (**10-second steps** while holding `Shift`).

With "Stop" and Fade Out checked, if the fade-out would overlap the Start Position (or the end of the fade-in when Fade In is ON), Fade Out and Fade In cannot be turned ON (a warning is shown).

### 4.3 At End Position Behavior

| Setting | Fade Out OFF | Fade Out ON |
|:---|:---------|:---------|
| Stop | Returns to standby image after playback ends | Starts fading out one fade-out duration before the End Position (or the end of the file if blank) and finishes exactly at the End Position (both picture and sound) |
| Freeze Last Frame | Freezes and holds the last video frame (MOV and PIC video only). The pad shows yellow blinking | Same (no fade at the end). Fades out when stopped by a tap |
| Loop | Loops from the loop start position (or beginning) (not for SE or still images) | Same (no fade at the loop point). Fades out when stopped by a tap |
| Play Next | Starts the next pad of the same category in the bank (see 7.6) | Fades out as with "Stop", then moves on |

**Still-image display time:** For a still-image pad, the End Position is the display time.
The image disappears when the time is up (with Fade Out ON, it fades out so that it is gone exactly at that time).
If blank, the image stays until you stop it.

For MOV and PIC video, setting the Start Position and End Position to the same value shows that frame as a still image.
In this case, "At End Position" is fixed to "Freeze Last Frame".
0:00.00 cannot be used, so specify 0:00.01 or similar for the first frame.

### 4.4 Rearranging Pads, Cut, Copy and Paste

**Drag and drop:** Drag an idle pad and drop it onto another pad to show a menu.

| Item | Action |
|:---|:---------|
| Insert | Moves the pad to the drop target and shifts the pads from there one to the right (across rows; pad 16 is followed by pad 1; stops at an empty pad) |
| Swap | Swaps with the drop target |
| Overwrite | Moves the pad to the drop target (the target's settings are lost and the original place becomes empty) |
| Cancel | Does nothing |

Moved pads slide from their old position. Playing pads cannot be moved by Insert or Overwrite.

**Cut, Copy and Paste:** Use the pad right-click menu, or point the mouse at a pad and press `Ctrl+X` (Cut), `Ctrl+C` (Copy), `Ctrl+V` (Paste).

- Paste lets you choose Insert, Swap or Overwrite (in the right-click menu they appear to the right of "Paste"; with `Ctrl+V` they appear at the mouse position with Cancel)
- Insert puts the copied pad into the place made empty; Swap swaps with the pad you copied (even in another bank)
- Cut moves the pad when you paste (until then the original pad stays)
- `Del` deletes the pad under the mouse

All of these can be undone with `Ctrl+Z`. Disabled when LOCK is ON.

**Renaming:** Choose "Rename" in the pad right-click menu, or point the mouse at a pad and press `Ctrl+R`, to show an input box over the display name. Press `Enter` or click elsewhere to confirm, or `Esc` to cancel. Leaving it blank shows the file name again. Pads without a file cannot be renamed. Bank buttons can be renamed the same way. Can be undone with `Ctrl+Z`. Disabled when LOCK is ON.

### 4.5 Understanding the Pad Button

![Pad button](pic/pad_anatomy.png){width=100%}

The **category badge** (top-left) indicates the pad category (click it on an idle pad to change the category):

| Badge | Category |
|:---|:---------|
| MOV | MOVIE (video) |
| PIC | PICTURE (still image, or video without sound) |
| BGM | BGM (music, ambient sound, etc.) |
| SE | SE (sound effect: always plays from the beginning) |

Badge text colors: MOV purple, PIC dark red, BGM blue, SE green.

Tapping the badge cycles MOV → PIC → BGM → SE → MOV for video and empty pads, and MOV → BGM → SE → MOV for audio files (still images stay PIC). The "At End Position" and "Pause on Tap" settings are remembered per category and restored when you cycle back (while the app is running).

The **‖ badge** next to the category badge shows whether "Pause on Tap" is ON (green) or OFF (dim gray). Hidden for SE.
When ON, tapping a playing pad pauses/resumes it; when OFF, the tap stops it (see 5.2).

The **< badge** (top-right) shows Fade In and the **> badge** shows Fade Out (bright = ON, dim = OFF).

The **At End Position badge** to its right shows what happens at the End Position (click to cycle):

| Icon | At End Position |
|:---|:---------|
| ■ (gray square) | Stop (default) |
| ⇥ (arrow and bar) | Freeze Last Frame (MOV and PIC video only) |
| ↻ (loop arrow) | Loop (not for SE or still images) |
| ➾ (double right arrow) | Play Next of the same category (not for SE or still images with a blank display time; see 7.6) |

When there is nothing else to choose (SE, still images with a blank display time), ■ is shown dim.

Click the ‖, <, > and At End Position badges to toggle them. With LOCK OFF, they can be changed during playback too (the category only while idle).

- < takes effect from the next time the pad is started
- ‖, > and At End Position also affect the current playback. If you turn > ON just before the end, the pad fades out over the remaining time and is gone exactly at the End Position
- Setting ➾ during playback moves on to the next pad when the current playback ends. Changing ➾ to something else stops it from moving on

The **key badge** (bottom-right) is the matching PC key. Click it to change the background color to the next color, or `Shift`+click for the previous color (8 colors; can be undone with `Ctrl+Z`; disabled when LOCK is ON).

#### Mouse-Over Display

When the mouse is over something you can click, a faint white frame appears (category, ‖, <, >, At End Position and key badges, volume, time display). It does not appear when it cannot be used (e.g. while LOCK is ON).
While the mouse is over it, the current setting is shown in white at the right end of the menu bar, e.g. "Fade in: OFF", "Background color: Green (3/8)". Elsewhere on the pad, the pad number is shown, e.g. "KEYPAD 1".

#### Mouse Cursor Shapes

On a pad, the shape of the mouse cursor shows what a click will do.

| Cursor | Area | Click action |
|:---|:-----|:-------|
| Hand | Center of the pad (file name area) | Start playback ("Tap While Playing" action during playback) |
| Left-right arrow | Progress bar at the bottom | Play from that position (see 5.3) |
| Up-down arrow | Volume display, current time at the bottom left | Change by dragging up/down or with the wheel |
| Arrow | Top badges, margins, key label | Badges toggle settings; elsewhere nothing happens |

You can also point the mouse at a pad and press `↑` `↓` to change its volume, or `←` `→` to change the playback position (see 12).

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
| Rename (`Ctrl+R`) | Change the display name in place (see 4.4) |
| Cut (`Ctrl+X`) | Cut the pad (it moves when you paste; see 4.4) |
| Copy (`Ctrl+C`) | Copy all pad settings |
| Paste (`Ctrl+V`) | Choose Insert, Swap or Overwrite from the submenu (see 4.4) |
| Delete (`Del`) | Reset pad settings |
| Cancel | Close without doing anything |

**Playing pad, or MOV pad frozen on last frame:**

| Item | Action |
|:---|:---------|
| Fade Out | Fade out and stop (for paused/frozen MOV: fades video only, audio stays silent) |
| Cut Out | Stop immediately |
| Pause/Resume | Pause or resume (SE not available). When selected on a frozen pad, clears the freeze and returns to idle (tap the pad to replay) |
| Cancel | Close without doing anything |

Pressing `ESC` while a right-click menu is open only closes the menu (it does not ALL CUT; press it again to ALL CUT).

<div style="page-break-before: always;"></div>

## 5. Playback Operations

### 5.1 Keyboard Operation

Pad key layout: the 4×4 block of keys on the left side of the keyboard matches pads 1–16 on screen.

![Pad keys](pic/pc_keys_pad.png){width=80%}

### 5.2 Tap While Playing

What happens when you press a playing pad again is decided by **‖ (Pause on Tap)** and **> (Fade Out)**:

| ‖ | > | MOV, PIC, BGM |
|:---|:---|:--------------------|
| OFF (default) | ON | Fade out and stop |
| OFF (default) | OFF | Stop immediately |
| ON | — | Pause → press again to resume (not for still images) |

**SE Category:** Tapping an SE pad while it's playing always restarts from the beginning. To stop an SE, use Fade Out or Cut Out in the right-click menu, or ALL FADE, ALL CUT.

**Playing a different pad in the same category:** The previous pad is stopped immediately and the new pad begins. Even if the previous pad has Fade Out ON, it does not wait for the fade-out (starting the next pad comes first).

**MOV and BGM never play at the same time.** Starting BGM while MOV is playing stops the MOV (sound and picture), and starting MOV while BGM is playing stops the BGM. If you start BGM or MOV while a MOV is fading out, the fade-out ends immediately and the new pad starts.

**PIC can be used at the same time as BGM.** Only one picture can be shown, so between PIC and MOV, whichever you start later replaces the other (the previous picture does not come back).

<div style="page-break-before: always;"></div>

**How it switches when you start the next pad during playback:**

| Now showing → New pad | How it switches |
|:------|:---------|
| BGM (Fade Out ON) → BGM (Fade In ON) | Crossfade (the previous BGM fades out over the fade-in duration while the new BGM fades in) |
| BGM → BGM (other cases) | The previous BGM stops immediately and the new BGM starts |
| MOV → BGM, BGM → MOV, picture (MOV, PIC) → picture | The previous pad stops immediately and the new pad starts |
| PIC → BGM, BGM → PIC | No switch (both can be used together) |

- If the new pad has Fade In ON, it starts with a fade-in

### 5.3 Seeking with the Progress Bar

During playback, **click the progress bar** at the bottom of the pad to jump to that position. Audio and video seek simultaneously.

You can also **drag or scroll the time display** (bottom-left) to seek.

### 5.4 Interlock

Rapid re-triggering of the same pad (within 100 ms by default) is ignored. This duration can be changed in Settings.

<div style="page-break-before: always;"></div>

### 5.5 Waveform (WAVE)

Shows the waveform of the **BGM, MOV or SE pad** you last played, right-clicked or changed the settings of (PIC pads do not change it; it is empty right after launch and after opening a project). The heading shows the category and display name, plus the bank such as "[A]" if the pad is in a bank that is not shown.

- **When an SE finishes:** If the BGM or MOV shown before that SE is still playing, the waveform switches back to it
- **Waveform height:** Follows the pad volume. Parts that clip above 100% are shown in orange

- **While playing:** A white line shows the playback position, and the time "Left" is shown at the top right. When the line reaches the right edge, the view moves on to the next screen
- **Seeking:** Click the waveform during playback to move to that position

| Action | Result |
|:---|:---------|
| Wheel | Zoom in / out (centered on the mouse) |
| Drag up / down | Zoom in / out |
| Drag left / right | Scroll |
| `↑` `↓` with the mouse over it | Zoom in / out (more with `Shift`) |
| `←` `→` with the mouse over it | Scroll (more with `Shift`) |
| ◀ ▶ buttons (right end of the heading) | Scroll by half a screen |
| −, + buttons (right end of the heading) | Zoom out / in |

**Start, End and Loop Start positions:** Shown as lines on the waveform.

| Line | Meaning |
|:---|:---------|
| Yellow line (◤ at the top) | Start Position |
| Yellow line (◥ at the top) | End Position |
| Red line (↪ at the bottom) | Loop Start Position (only when "At End Position" is Loop) |

- Parts that are never played are shown dark (when the Loop Start Position is before the Start Position, the part between them is half dark)
- **Right-click** to set that position as the Start, End or Loop Start Position
- You can also **drag a line** to move it
- Changes take effect from the next playback (same as the pad details). Can be undone with `Ctrl+Z`. Cannot be changed when LOCK is ON

<div style="page-break-before: always;"></div>

## 6. Global Operations

### 6.1 ALL CUT (Red button / `ESC`)

Stops all pads instantly. The border flashes yellow and video is also stopped. MOV "Freeze Last Frame" state is also cleared.

While a right-click menu or the menu bar is open, `ESC` only closes the menu. Press it again to ALL CUT.

### 6.2 ALL FADE (Blue button / `Space`)

Fades out all playing pads. Also works when a MOV pad is in "Freeze Last Frame" state — the video fades out while audio remains silent.

### 6.3 PAUSE (Green button / `Enter`)

Pauses the playing MOV, PIC (video), and BGM pads (SE is not affected). Since MOV and BGM never play together, this affects at most "one MOV or BGM pad" and "one PIC video pad".

- While paused: the PAUSE button border turns yellow; each paused pad shows a slow yellow blink
- Press again to resume all pads (button border returns to green)
- If all paused pads stop playing naturally, PAUSE state is automatically cleared

LOCK, FULL SCR and DISPLAY are in the menu bar row (to the right of Language).

### 6.4 LOCK (Dark-red button / `8`)

Toggles the operation lock. When ON, the border turns yellow and the background bright red.

**Actions restricted when LOCK is ON:**

- Category change, pad D&D, D&D assignment of files and folders
- Toggling the ‖, <, > and At End Position badges, and pad volume (the time display can still be used)
- Pad and bank background color (key badge click) and renaming
- Changing the Start, End and Loop Start positions on the waveform
- Right-click menu on idle pads (right-click is available on playing or frozen pads)
- Cut, Copy, Paste and Delete (`Ctrl+X`, `Ctrl+C`, `Ctrl+V`, `Del`)
- Bank D&D and right-click menu
- FULL SCR and DISPLAY changes

The Mixer (faders, MU, memory buttons) remains fully operational when LOCK is ON.

### 6.5 FULL SCR (Dark-green button / `9`)

Toggles the video window between full-screen and windowed mode. Grays out for 1 second after use to prevent rapid toggling. Disabled when LOCK is ON.

### 6.6 DISPLAY (Dark-green button / `0`)

Shows or hides the video window. Grays out for 1 second after use. Disabled when LOCK is ON.

- You can trigger video/image pads even when DISPLAY is **OFF** (audio plays normally). Turning DISPLAY ON will immediately show the video.

<div style="page-break-before: always;"></div>

## 7. Banks

### 7.1 Bank Layout

8 banks (A–H), each with 16 pads. Bank key layout (same 4 across × 2 rows as the bank buttons on screen; H is the `;` key):

![Bank keys](pic/pc_keys_bank.png){width=80%}

The currently selected bank is highlighted with a **yellow border**.

| Bank button border | Meaning |
|:---|:---------|
| Thick yellow | Bank being shown |
| Pale yellow | Something is playing in a bank that is not shown (including paused, fading out, still image shown, frozen on last frame) |

Click the key badge at the right of a bank button to change its background color, as for pads (`Shift`+click for reverse order). Rename it in place with "Rename" in the right-click menu or `Ctrl+R` (see 4.4).

### 7.2 Switching Banks

You can switch banks at any time with the bank keys (or bank buttons). Playback does not stop; only the pads shown change.

- The rules "MOV and BGM never play together" and "only one picture" apply across banks (e.g. starting BGM in Bank B while BGM in Bank A is playing stops the BGM in Bank A)
- ALL CUT, ALL FADE, PAUSE apply to playing pads in all banks
- When a project is opened, the bank being shown is loaded first. You can operate it as soon as it is loaded; the other banks load in the background. Pads of a bank that is still loading are shown in gray

### 7.3 Rearranging Banks, Cut, Copy and Paste

Drag a bank button and drop it onto another bank button to show the same Insert, Swap, Overwrite, Cancel menu as for pads (see 4.4). Insert shifts banks in the order A → B → … → H → A and stops at an empty bank (all pads empty).

Cut, Copy, Paste and Delete work as for pads, from the right-click menu or by pointing the mouse at a bank button and pressing `Ctrl+X`, `Ctrl+C`, `Ctrl+V`, `Del` (Delete asks for confirmation).

Drop a folder onto a bank button to place its files automatically and rename the bank to the folder name (see 4.1).

Banks cannot be inserted, swapped or overwritten while playing. Disabled when LOCK is ON.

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
| Rename (`Ctrl+R`) | Change the bank name in place |
| Cut (`Ctrl+X`) | Cut the bank (it moves when you paste) |
| Copy (`Ctrl+C`) | Copy bank settings and all 16 pad settings |
| Paste (`Ctrl+V`) | Choose Insert, Swap or Overwrite from the submenu |
| Delete (`Del`) | Reset bank settings and all pads (with confirmation) |
| Cancel | Close without doing anything |

<div style="page-break-before: always;"></div>

### 7.6 Play Next

Set "At End Position" to **Play Next** (➾; "Play Next BGM", "Play Next MOV", "Play Next PIC" in the pad details) and, when the pad reaches its End Position, **the next pad of the same category in the bank** starts. Useful for continuous BGM or still-image slideshows.
There is no special mode: just tap the pad as usual (keyboard and MIDI work too).

- **Order:** Left to right, then down one row, left to right again. Pad 16 is followed by pad 1. Pads of other categories and pads without a file are skipped
- **The next pad's setting decides whether it continues:** If the next pad is also "Play Next", it goes on. "Stop" plays it once and stops; "Loop" keeps looping there (e.g. play 1 → 2 → 3 and loop at 4)
- **Not available for SE.** Still images can use it only when they have a display time (End Position)
- **Picture and sound go on separately:** PIC and BGM can go on at the same time (even in different banks). MOV and BGM never play together

**How pads are joined:**

| Current pad → Next pad | Joining |
|:------|:---------|
| BGM (Fade Out ON) → BGM (Fade In ON) | Crossfade (the next BGM starts when the current BGM starts fading out) |
| Other BGM combinations | The next BGM starts after the current one ends |
| MOV, PIC → MOV, PIC | The next one is shown after the current picture is gone |

**Operations on the way:**

| Operation | Behavior |
|:---|:---------|
| Tap the playing pad | As set by Tap While Playing. A stop does not move on; after a pause, it moves on when the pad plays to the end |
| Tap another pad | Same as normal playback (a pad of the same category stops the current one, and the new pad's setting decides whether it continues) |
| Change the ➾ badge during playback | Setting ➾ moves on when the current playback ends; anything else does not |
| Right-click Fade Out / Cut Out, ALL CUT, ALL FADE | Does not move on |

It continues even if you switch banks.

<div style="page-break-before: always;"></div>

## 8. Mixer

4 vertical faders for per-category control. The right end is the output meter (OUT; see 8.5). Point the mouse at a fader or button to see its description at the right end of the menu bar.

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
| ON/OFF button<br>(click, `M` key) | Turn TALK ON / OFF (yellow border while ON) |
| TALK fader | Sets how much to cut while ON (0–127; 127 ≈ -15 dB) |
| Tgl, Hold buttons | Select the talk button mode (below; the selected one has a yellow border) |

| Talk Button Mode | Behavior |
|:---|:---------|
| Tgl (default) | Each press of the button, `M` key, or foot switch toggles ON / OFF |
| Hold | ON only while the button (mouse), `M` key, or foot switch is held. Returns to the previous state on release |

- Does not affect SE (MOV/BGM only)
- Changes from ON / OFF or fader moves are smoothed, so no clicks or noise
- Only the fader position is saved in the project (the ON / OFF state is not saved)
- When opening a v1.7 or earlier project, the old BGM fader value is used for MOV/BGM and TALK is set to 0

### 8.5 OUT (Output Meter)

Shows the L and R level of the final output (after MASTER, mute and TALK), from -48 to 0 dB.

- A thin line stays at the highest point for 1.5 seconds
- When the level reaches 0 dB, a red mark lights at the top (a sign of clipping). Click the meter to clear it
- In PA Separate mode, the labels at the bottom are "BGM" and "SE" (L = BGM, MOV; R = SE)

<div style="page-break-before: always;"></div>

## 9. Video Window

### 9.1 Window Operations

- Window position and size are saved automatically when the app closes, and restored on next launch
- The picture area (excluding the title bar at the top) is always **16:9**, and stays 16:9 when you resize the window
- When maximized or in full screen, if the monitor is not 16:9, the 16:9 area is shown in the center with black around it
- **Right-click** the picture to return the picture area to 1280×720 (the minimum is 320×180)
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
| Fade In Duration | Fade-in time for pads and the standby image (shared) | 1.0 sec |
| Fade Out Duration | Fade duration for pad fade-outs (at the End Position and when stopped by a tap), fader moves, and ALL FADE (shared) | 2.0 sec |
| Standby Image | Background image for the video window (drag & drop to set; `×` to clear) | None (black) |
| Fade In | Whether the standby image fades in | ON |
| PA Separate Mode | ON routes BGM+MOV → Left channel, SE → Right channel | OFF |
| MIDI Input Device | Select a MIDI controller (see section 13 for details) | None |
| MIDI Input Mode | Pad, Keyboard, Keyboard (Simple) (see 13.2) | Pad |
| Octave Offset | Shifts received notes by octaves in keyboard modes (-2 to +2) | 0 |
| Rapid Fire Prevention | Ignore interval for repeated presses on the same pad | 100 ms |
| Preload Limit | Maximum file length to preload (restart required after change) | 10 sec |

**Note:** If you change the Preload Limit and press OK, a restart confirmation appears. Press `Y` to restart the app immediately. The display language is switched from the Language menu (see 3).

<div style="page-break-before: always;"></div>

## 12. Keyboard Shortcuts

### Whole Keyboard

![Whole keyboard](pic/pc_keys_all.png){width=100%}

While holding `Ctrl`:

![Whole keyboard (holding Ctrl)](pic/pc_keys_ctrl.png){width=100%}

- `↑` `↓` `←` `→` change 10 times as much while holding `Shift`
- `Y` `N` work only while a confirmation is shown
- The figure shows a Japanese layout. On an English (US) layout, use the keys in the same positions (including `;`)

<div style="page-break-before: always;"></div>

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
| `U` `I` `O` `P` | A–D |
| `J` `K` `L` `;` | E–H |

### Action Keys

| Key | Action |
|:---|:---|
| `ESC` | ALL CUT (stop all pads instantly). While a menu is open, only closes the menu |
| `Space` | ALL FADE (fade out all pads) |
| `Enter` | PAUSE ALL (pause/resume MOV, PIC (video), BGM) |
| `8` | Toggle LOCK |
| `9` | Toggle FULL SCR |
| `0` | Toggle DISPLAY |
| `M` | TALK (follows the talk button mode) |
| `F11` | Toggle full screen for the main window (see 2) |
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
| `Ctrl+Q` | Exit |

### Edit Shortcuts (pad or bank under the mouse)

| Key | Action |
|:---|:---|
| `Ctrl+X` | Cut (moves when you paste) |
| `Ctrl+C` | Copy |
| `Ctrl+V` | Paste (Insert, Swap, Overwrite, Cancel menu) |
| `Del` | Delete (banks ask for confirmation) |
| `Ctrl+R` | Rename |

### Pad Under the Mouse

| Key | Action |
|:--|:----------|
| `↑` / `↓` | Raise / lower the volume by 1% (10% while holding `Shift`) |
| `←` / `→` | Move the playback position back / forward by 1 second (10 seconds while holding `Shift`; only while playing or paused) |

- Holding a key keeps changing the value
- With the mouse over the waveform, these keys zoom (`↑` `↓`) and scroll (`←` `→`) the waveform instead (see 5.5)
- With LOCK ON, the volume cannot be changed
- If no pad is under the mouse, a warning appears in the information area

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
| BANK A–H (64–67, 60–63) | Switch bank |

56–59 are unassigned. LOCK, FULL SCR and DISPLAY cannot be operated via MIDI (they are buttons you set on the PC before the show; this prevents them from being toggled by a mis-hit).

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
- Black keys = previous and next bank (PREV BANK, NEXT BANK), ALL CUT, ALL FADE, PAUSE, TALK
- Direct bank selection and mixer memory and MU are outside the 25-key range. Banks can be switched with previous and next (wraps from 8 to 1 and from 1 to 8)

#### 49 keys (C3–C7)

![MIDI keyboard 49 keys](pic/midi_kb49.png)

- In addition to the 25-key range: D5 = pad 16, E5 = TALK
- White keys F5–C7 = mixer M1, M2, M3, MU (MOV/BGM, SE, MASTER in that order)
- Black keys F#5–A#6 = banks 1–8 (A–H)

#### Octave Offset

Depending on the keyboard, the same key position may send a different octave. **Press the "Key for Pad 1" in the table below and adjust "Octave Offset" in the Settings dialog until the MIDI monitor at the right end of the menu bar shows `→ KEYPAD 1`.**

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

Use this mode when an inexperienced operator is at the controls and you want to prevent unexpected results (bank changes, muting, etc.).

---

### 13.8 MIDI Monitor

The right end of the menu bar shows the incoming MIDI message and the function assigned to it (e.g. `MIDI C3 (48) → KEYPAD 1`, `MIDI CC7 = 100 → MASTER`).

- Unassigned keys / CCs are shown as `→ Unassigned`
- When an octave offset is active, it is also shown, e.g. `MIDI C2 (36) +1oct → KEYPAD 1`
- The display clears 5 seconds after the last message
- MIDI messages are shown in blue and descriptions of what the mouse is over (see 2) in white. MIDI takes priority for 5 seconds after a message arrives

<div style="page-break-before: always;"></div>

## 14. Update History

| Version | Date | Notes |
|:---|:------|:--------------------|
| v2.9.0 | 2026-12-30 | The picture area of the video window (excluding the title bar) is now always 16:9 (previously the whole window including the title bar was 16:9).<br>When maximized or in full screen, if the monitor is not 16:9, the 16:9 area is now shown in the center.<br>The video window size is now based on the picture area (default 1280×720, minimum 320×180).<br>Fixed the video window position and size not being saved when exiting with DISPLAY on. |
| v2.7.0 | 2026-12-29 | Added "Save with Media" (creates a folder with the .ikp and a Media folder and copies the files in use).<br>Files in the same folder as the `.ikp` or below it are now saved relative to the `.ikp` (the folder can be moved to another drive or PC).<br>SE pads are now shown in the waveform too (when the SE finishes, it switches back to a BGM or MOV that is still playing).<br>The waveform height now follows the pad volume, and clipping parts are shown in orange.<br>Other minor fixes (the waveform ◀ ▶ −, + buttons moved to the right end of the heading to widen the waveform, margin and height adjustments, etc.). |
| v2.6.0 | 2026-12-29 | The screen is now 16:9 with a new layout (LOCK, FULL SCR, DISPLAY moved to the menu bar row; banks are 4 across × 2 rows).<br>Added the waveform (WAVE): playback position, time left, click to seek, zoom and scroll.<br>The Start, End and Loop Start positions are shown on the waveform and can be changed by right-clicking or dragging.<br>Added the output meter (OUT).<br>Changed the key assignments (banks `U` `I` `O` `P` / `J` `K` `L` `;`, LOCK `8`, FULL SCR `9`, DISPLAY `0`, TALK `M`).<br>Point the mouse at a pad and use `↑` `↓` to change its volume or `←` `→` to change the playback position.<br>Pads and banks can be renamed in place (`Ctrl+R`, "Rename" in the right-click menu).<br>Clicking a key badge changes the background color (`Shift`+click for reverse order).<br>Added the "Tgl" and "Hold" talk button mode buttons to TALK.<br>Added Y, N buttons to the information area (available only when asked).<br>Added "Cancel" to the right-click menus; `ESC` while a menu is open only closes the menu.<br>Removed MIDI FULL SCR and DISPLAY (notes 58, 59; C#4, D#4 in Keyboard mode).<br>Other minor fixes (maximizing the main window shows it on the whole monitor, descriptions of what the mouse is over, confirmation when undoing back to the previous project, `Ctrl+Q` to exit, fixed Undo after typing a volume directly, etc.). |
| v2.4.0 | 2026-12-26 | Added "Play Next" (➾) to "At End Position" (moves on to the next pad of the same category in the bank).<br>Pad and bank D&D now let you choose Insert, Swap or Overwrite.<br>Added Cut, Copy, Paste and Delete for pads and banks (right-click, `Ctrl+X`, `Ctrl+C`, `Ctrl+V`, `Del`).<br>Dropping a folder onto a pad or bank places its files into the empty pads automatically.<br>Banks can now be switched during playback (playback does not stop).<br>Fade Out is now a separate setting (> badge), and Tap While Playing is now "stop" or "pause" (‖ badge).<br>Starting the next pad during playback now switches immediately (BGM with Fade Out ON → BGM with Fade In ON crossfades).<br>The End Position of a still image can now be used as its display time.<br>With LOCK OFF, badges can be changed during playback (with LOCK ON, pad volume cannot be changed either).<br>Pointing the mouse at a small pad button shows its description at the right end of the menu bar.<br>Added the Language menu.<br>Fixed: a buzzing sound could continue in audio output.<br>Other minor fixes (faster loading, adjusted icons, colors and mouse-over display, check boxes in dialogs, etc.). |
| v2.1.0 | 2026-12-21 | Added per-pad Fade In (< badge).<br>Video set to PIC now plays picture only, without sound, and can be used together with BGM (still images are PIC too).<br>MOV and BGM no longer play at the same time.<br>For MOV and PIC video, the Start Position and End Position can be the same, showing that frame as a still image.<br>The standby image fade-in can now be turned ON/OFF (duration is the Fade In Duration in Settings).<br>Added TALK (lowers the vocal range of BGM/video so MCs are easier to hear).<br>Mixer is now TALK, MOV/BGM, SE, MASTER.<br>Added MIDI Keyboard modes, Octave Offset, CC 1, 7, 64 (pickup mode) and the MIDI monitor, and changed the Pad mode note assignments.<br>Added "Recent Files" to the File menu.<br>Exiting the app now asks Y/N, shown in the warning color when there are unsaved changes.<br>Improved audio output stability.<br>Other minor fixes and bug fixes. |
| v1.7.0 | 2026-07-24 | The video window now keeps 16:9 automatically when resized.<br>Changed the default rapid-fire prevention time from 500 ms to 100 ms.<br>While a MOV is frozen on the last frame, right-click Fade Out, Cut Out, Pause/Resume and ALL CUT now work.<br>Other minor fixes and stability improvements. |
| v1.6.0 | 2026-07-14 | Fixed: the video window flashed white (letterbox areas, when DISPLAY is turned ON).<br>Added double-launch prevention.<br>DISPLAY now always starts OFF.<br>Tapping a pad during ALL FADE or PAUSE now cancels it immediately.<br>Other minor fixes and bug fixes (more stable loop playback and audio sync, etc.). |
| v1.3.0 | 2026-07-11 | Initial release. |
