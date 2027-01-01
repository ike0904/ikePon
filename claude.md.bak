・C:\Users\ike09\.claude\claude.md 初回起動時と更新あり時は必ず読むこと。


・このclaude.md内の作業記録は、mdファイルの一番後ろにつけること。
作業記録は、上に行くほど新しく、下に行くほど古くすること。（目視しやすさを重視）
また、作業記録は、バージョンの中間値インクリメントもしくは左値インクリメントで消去すること。これは全プロジェクト共通なので、共通claude.mdにメモすること。

---


---

## 作業記録 (v3.4.3 / 2027-01-01)

### 小窓のちらつき、確認用の 1 バンクの ikp ※プロンプト直接指示

- 「パッドの小窓、ちらちらしてた」→ 小窓を 30fps で録画して調べた。10 秒のくり返しの巻き戻しは動画の頭（黒からのフェードイン）に戻るだけで問題なし。回転情報入りの動画（VLC で流す）に 2 回目に乗せると、頭からの再生をくり返してちらつくのを再現。Open の VLC の所で向き（_videoRot）を覚え直しておらず、SameVideo が毎回「別の動画」になって、UI タイマー（33 ms）のたびに Seek していた → 覚えるように。直ったことを同じ録画で確認
- 「アニメ GIF は 1 コマ目だけ出る、でよい」→ 変更なし
- 「読み込みに毎回時間がかかっているので、1 バンクだけのチェック用 ikp」→ tmp/check/check.ikp（abc.ikp の BANK B だけを BANK A に。パッド 4 = ロゴ動画（Media Foundation で開ける MOV）、Q = 回転情報入り 10bit、R = 10bit（どちらも Media Foundation で開けない。tmp/check に置いた）。ほかのバンクは空）。読み込みは約 10 秒

## 作業記録 (v3.4.2 / 2027-01-01)

### 中身の小窓で開けない動画は VLC で ※プロンプト直接指示

- 「小窓で再生できない動画があるってことだよね。ここにも VLC を使うことは出来ないのか」→ 案 A（Media Foundation で開けないときだけ VLC）と B（小窓もすべて VLC）を説明し「A にしよう」。「Media Foundation で開けない主なファイルと、プラグイン追加で開く方法は」→ HEVC（iPhone など。Store の HEVC ビデオ拡張機能）、AV1・VP9・MPEG-2（無料の拡張機能）、10bit・4:2:2 の H.264、ProRes・DNxHD・FLV（拡張機能なし）と回答。使う人の PC ごとに入れる必要があるので、VLC に任せる A を勧めた。「静止画も同様の扱い？」→ 動画から撮る静止画は同じく VLC で撮る、画像ファイルは DISPLAY と同じ WIC なので変えない
- VlcFramePlayer（新規）: VLC の映像を RV32 で 1 コマずつ受け取り（SetVideoFormatCallbacks / SetVideoCallbacks。幅 640 まで縮める）、UI スレッドで最新の 1 枚だけ WriteableBitmap に描く。窓を使わないので Popup の中に置ける。音なし。最後まで来たあとの位置変更は開き直す。1 コマだけ撮る Grab も
- PreviewPane: MediaFailed で VLC に切り替え（開けなかったファイルは覚えて、次からはじめから VLC）。10 秒のくり返し・試聴（フェード・ループ・終了後）も VLC で。VLC は動画に入っている回転に自分で従うので、パッドの回転だけを足す
- StillFrameCache: Media Foundation で撮れなければ VLC で撮る（VlcProvider。MovieController.ReadyLibVLC）
- 確認（Debug・無音）: 10bit の H.264（Media Foundation で開けない）と回転情報入り（90°）の動画を作り、マウスを乗せた小窓に VLC で出た（回転の向きは DISPLAY と同じ）、10 秒のくり返し、パッド詳細設定の横の小窓・試聴（開始から）。インフォメーションのプレビューも VLC で撮れた
- 「GIF は出せる？」「アニメーション GIF は？」→ 今は PIC として出せるが 1 コマ目で止まる（静止画として読んでいる）。VLC は GIF のアニメーションが苦手なので、入れるなら WPF 側でコマを切り替える形になると回答（作業はまだ）
- 確認のため settings.json の PadHoverPreview・出力ドライバ・ウィンドウの大きさを一時的に変え、戻した

## 作業記録 (v3.4.1 / 2027-01-01)

### 使用中の動画（ストアの 2 枚目）、PIC のあと MOV が押せない不具合の修正 ※プロンプト直接指示

- 「使っている最中の動画を取ってほしい。使用中静止画の動画バージョン。サムネ 2 枚目にしたい」「ディスプレイ２は現在真っ黒。自由に使って」→ 上のモニター（0,-1080）に前回の静止画と同じ配置（メイン画面を左下、DISPLAY を右上 652×398）で、Debug（無音）・前回の abc.ikp の写し（use_ja / use_en）を開き、ffmpeg の gdigrab で録画。操作は scratchpad の rec.ps1（マウスを滑らかに動かし keybd_event でキー）: R（MOV のロゴ動画）→ X（SE）→ E に乗せて中身の小窓 → E（タイトル画面の PIC）→ Space（ALL FADE）
- docs/store/screenshot_inuse_ja.gif / _en.gif（1280 幅・15fps・18 秒・約 4.7 MB）、元の動画 inuse_ja.mp4 / _en.mp4
- 撮影中に不具合を発見: PIC を出したあと ALL FADE で消すと、MOV のパッドが「バッファリング中」でずっと押せない（ESC でも戻らない）。MovieWindow.PlayVideo の静止画の所で IsBuffering を false に戻していなかった（PrepareForPlay で true にしたまま。ShowStandby を通れば戻るので、静止画の表示中に ALL CUT したときなどは気付かなかった）→ 戻すように。確認（Debug・無音）: E → Space → R で MOV が再生された
- R（ikepon_logo_demo.mp4）に乗せた中身の小窓が黒い件: このファイルは Windows の Media Foundation で開けない（0xC00D11B1。ikePon の外の MediaPlayer でも同じ、ほかの H.264 は開けた）。ikePon の不具合ではないので、録画では R に乗せない順番にした
- 最初の録画は dist が Release（publish で上書きされていた）のまま撮っていて無音モードが効かず、音が出ていた可能性がある

## 作業記録 (v3.4.0 / 2027-01-01)

### v3.4.0 リリース ※プロンプト直接指示

- 「OK V3.4.0 でリリースして」→ 公開版のため、v3.3.1〜v3.3.7 の作業記録を消去（内容は git 履歴・仕様書のバージョン履歴に残っている）
- マニュアル: 表紙・題名を v3.4。2 章の「ウィンドウの最大化」を「ウィンドウのサイズ」（自由な形・最小 960×540・Shift で縦横比を保つ・□ は普通の最大化・全画面は F11・初期サイズに戻す Ctrl+0）の箇条書きに、「画面の縦横比は 16:9 です」を削除、メニューバーの説明に「表示」。3 章のメニュー表に表示メニューの 3 項目、終了の確認中にもう一度 × で終了。9.1 に DISPLAY を初期サイズに戻す。12 章のメニューショートカットに Ctrl+0。更新履歴に v3.4.0 の行（日英）
- Ctrl のキー図（pc_keys_ctrl.png / _en）に `0` 初期サイズを追加（gen_manual_figs.py）
- メイン画面の写真を撮り直し（日英。タイトルが v3.4.0・表示メニュー入り）: Debug（無音）で scratchpad の abc.ikp の写しを開き、Ctrl+0 で初期サイズにしてパッド 1 を鳴らして ESC。settings.json は一時的に Language・スタンバイ画像・プレビュー・出力ドライバ・全画面モードを変え、撮影後にバックアップから戻した
- 仕様書のバージョン履歴に v3.4.0、ストアの紹介文（BOOTH・itch.io）を ikePon340.zip に・更新履歴に v3.4.0
- **Release publish**: `dotnet publish src/ikePon/ikePon.csproj -c Release -o release/ikePon340`（ikeSlideShow はコミット済みの a5bcab1）。gen_pdf.py で PDF を作ってリリースフォルダに入れ、`release/ikePon340.zip` を作成
