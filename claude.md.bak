・C:\Users\ike09\.claude\claude.md 初回起動時と更新あり時は必ず読むこと。


・このclaude.md内の作業記録は、mdファイルの一番後ろにつけること。
作業記録は、上に行くほど新しく、下に行くほど古くすること。（目視しやすさを重視）
また、作業記録は、バージョンの中間値インクリメントもしくは左値インクリメントで消去すること。これは全プロジェクト共通なので、共通claude.mdにメモすること。

---


---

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
